"""After Hour Neon-style music generator (the original overnight build, restored from commit 536e022 and made
tempo-independent). Run from the repo root:
    uv run --with numpy --with scipy --with soundfile python tools/audio/make_audio_neon.py [--track trance] [--bpm 140]
(everything: uv run --with numpy --with scipy --with soundfile python tools/audio/make_music_all.py)

Writes Assets/_Project/Audio/Music/Neon/<track>_<bpm>.ogg (+ .json sidecar). Tracks, each at 130/140/150/160 BPM:
  hardhouse  hard house in F, swung hats, donk stabs, cowbell, horn stabs in the drop   (original 130)
  trance     A-minor trance: supersaw chords, arp pluck, supersaw lead in the drop      (original 140)
  acid       Eb-minor acid techno with a squelching 303 line                            (original 150)
CLUB_PARTS arrangement unchanged: 68 bars = 272 beats, seamless loop. Rendered with numpy, deterministic seeds
(the seed of each track is the one of its original BPM, so the native tempo reproduces the overnight loop)."""
import argparse
import json
import os
import sys
import numpy as np
from scipy.signal import fftconvolve

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dsp import SR, mtof, filt, sweep_filt, drive, saw, osc, crush, fade_edges  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Audio", "Music", "Neon")

# CLUB_PARTS (reference L817): kind, name, bars, alt
PARTS = [
    ("normal", "Groove", 16, False),
    ("breakdown", "Bridge", 8, False),
    ("buildup", "Build-up", 8, False),
    ("drop", "Drop", 16, False),
    ("normal", "Bridge", 8, True),
    ("buildup", "Build-up", 4, False),
    ("drop", "Drop", 8, True),
]
TOTAL_BARS = sum(p[2] for p in PARTS)  # 68


def parse303(s):
    out = []
    for t in s.split():
        if t == "-":
            out.append(None)
            continue
        d = "".join(c for c in t if c.isdigit())
        fl = t[len(d):]
        out.append((int(d), "a" in fl, "s" in fl))
    return out


ACID = [parse303(p) for p in [
    "12a 12 24s 12 12 12a 15 12 12a 12 24 12 19s 12 12a 10",
    "12a - 12 - 24as - 12 - 15a - 12 - 22s - 19 -",
    "12a 12 12 24as 12 12a 12 15 12a 12 24s 22 12a 12 19s 17",
    "12 24 12 24a 12 22s 12 24 12 27a 12 24 12 19as 12 17",
]]
ACID_PART_PAT = [0, 1, 0, 2, 3, 3, 2]

STYLES = {
    "hardhouse": dict(name="hardhouse", kick="house", swing=0.14, root_midi=29, chords=[0, 0, -2, 3]),
    "trance": dict(name="trance", kick="house", swing=0.0, root_midi=33, chords=[0, -4, 3, -2]),
    "acid": dict(name="acid", kick="techno", swing=0.0, root_midi=27, chords=[0, 0, 0, 0]),
}


class Track:
    def __init__(self, bpm, style, seed):
        self.bpm = bpm
        self.style = style
        self.st = STYLES[style]
        self.rng = np.random.default_rng(seed)
        self.STEP = 60.0 / bpm / 4
        self.BAR = self.STEP * 16
        self.N = int(round(TOTAL_BARS * self.BAR * SR))
        self.TAIL = int(3.0 * SR)
        L = self.N + self.TAIL
        z = lambda: np.zeros(L)
        self.drums, self.bass, self.music, self.pad, self.fx = z(), z(), z(), z(), z()
        self.kicks = []  # (time, strength) for the sidechain
        # section lookup per bar
        self.secs = []
        b = 0
        for kind, name, bars, alt in PARTS:
            self.secs.append(dict(kind=kind, name=name, bars=bars, alt=alt, start=b))
            b += bars

    # -------------------------------------------------- helpers
    def add(self, bus, x, t):
        i = int(round(t * SR))
        if i < 0 or i >= len(bus):
            return
        e = min(i + len(x), len(bus))
        bus[i:e] += x[:e - i]

    def noise(self, n):
        return self.rng.uniform(-1, 1, n)

    def step_time(self, bar, step):
        t = (bar * 16 + step) * self.STEP
        if self.st["swing"] and step % 2 == 1:
            t += self.STEP * self.st["swing"]
        return t

    def sec_of(self, bar):
        for s in self.secs:
            if s["start"] <= bar < s["start"] + s["bars"]:
                return s, bar - s["start"]

    # -------------------------------------------------- drum voices
    def kick(self, t, lvl=1.0, style=None):
        style = style or self.st["kick"]
        p = dict(house=(180, 48, 0.07, 1.1, 0.0), techno=(260, 54, 0.09, 1.3, 1.5), schranz=(340, 58, 0.1, 1.6, 6.0))[style]
        f0, f1, tau, g, clip = p
        n = int(0.5 * SR)
        tt = np.arange(n) / SR
        fr = f1 + (f0 - f1) * np.exp(-tt / 0.018) + (f1 - 42) * 0
        fr = np.where(tt > 0.09, f1 + (42 - f1) * np.minimum((tt - 0.09) / 0.3, 1.0), fr)
        ph = np.cumsum(fr) / SR
        x = np.sin(2 * np.pi * ph) * np.exp(-tt / tau) * g * lvl
        x += self.noise(n) * np.exp(-tt / 0.004) * 0.25 * lvl
        x = x * (0.5 + 0.5 * np.minimum(tt / 0.0015, 1))
        if clip:
            x = drive(x * 0.9, clip) * 1.0
        self.add(self.drums, x, t)

    def clap(self, t, lvl=1.0):
        n = int(0.28 * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for off in (0.0, 0.011, 0.022):
            m = tt >= off
            x[m] += self.noise(m.sum()) * np.exp(-(tt[m] - off) / 0.006) * 0.8
        tail = self.noise(n) * np.exp(-tt / 0.07) * (tt > 0.03) * 0.5
        x = filt(x + tail, "bandpass", 1500, 1.1) * 1.6 * lvl
        self.add(self.drums, x, t)
        self.add(self.fx, x * 0.35, t)

    def hat(self, t, open_=False, lvl=1.0):
        d = 0.11 if open_ else 0.03
        n = int((d + 0.05) * SR)
        tt = np.arange(n) / SR
        x = filt(self.noise(n), "highpass", 7000) * np.exp(-tt / (d * 0.45)) * (0.32 if open_ else 0.28) * lvl
        self.add(self.drums, x, t)

    def ride(self, t, lvl=1.0):
        n = int(0.3 * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for f in (3100, 4700, 6300, 8100):
            x += np.sign(np.sin(2 * np.pi * f * tt)) * 0.1
        x = filt(x + self.noise(n) * 0.2, "highpass", 5000) * np.exp(-tt / 0.07) * 0.5 * lvl
        self.add(self.drums, x, t)

    def snare(self, t, lvl=1.0, pitch=1.0):
        n = int(0.2 * SR)
        tt = np.arange(n) / SR
        body = np.sin(2 * np.pi * 190 * pitch * tt) * np.exp(-tt / 0.03) * 0.5
        x = filt(self.noise(n), "highpass", 1800 * pitch) * np.exp(-tt / 0.045) * 0.7 + body
        self.add(self.drums, x * lvl, t)

    def crash(self, t, lvl=1.0):
        n = int(2.2 * SR)
        tt = np.arange(n) / SR
        x = filt(self.noise(n), "highpass", 5500) * np.exp(-tt / 0.6) * 0.5 * lvl
        self.add(self.fx, x, t)

    def riser(self, t0, dur):
        n = int(dur * SR)
        tt = np.arange(n) / SR
        fc = 300 * (9000 / 300) ** (tt / dur)
        x = sweep_filt(self.noise(n), "bandpass", fc, None, 2.5)
        x *= (tt / dur) ** 1.5 * 0.9
        self.add(self.fx, x, t0)

    def cowbell(self, t, lvl=1.0):
        n = int(0.18 * SR)
        tt = np.arange(n) / SR
        x = (np.sign(np.sin(2 * np.pi * 560 * tt)) + np.sign(np.sin(2 * np.pi * 845 * tt))) * 0.5
        x = filt(x, "bandpass", 700, 2.5) * np.exp(-tt / 0.05) * 0.55 * lvl
        self.add(self.music, x, t)

    def metal(self, t, f, lvl=1.0):
        n = int(0.25 * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for r in (1.0, 1.51, 2.09, 2.76):
            x += np.sign(np.sin(2 * np.pi * f * r * tt))
        x = filt(x * 0.15, "bandpass", f * 2, 4) * np.exp(-tt / 0.06) * 1.5 * lvl
        self.add(self.drums, x, t)

    def perc_crush(self, t, lvl):
        n = int(0.06 * SR)
        tt = np.arange(n) / SR
        x = crush(self.noise(n), 4) * np.exp(-tt / 0.018)
        x = filt(x, "highpass", 2500) * 0.5 * lvl
        self.add(self.drums, x, t)

    # -------------------------------------------------- bass / lead voices
    def acid(self, t, dur, midi, accent, slide, prev_midi, bar_k, base, env, q, vol=1.0, bus=None, k=14):
        n = int((dur + 0.06) * SR)
        tt = np.arange(n) / SR
        f = mtof(midi) * np.ones(n)
        if slide and prev_midi is not None:
            f = mtof(midi) * (mtof(prev_midi) / mtof(midi)) ** np.exp(-tt / 0.035)
        ph = np.cumsum(f) / SR
        x = saw(ph) * 0.8 + np.sign(np.sin(2 * np.pi * np.cumsum(f * 0.5) / SR)) * 0.25
        amp = np.where(tt < dur, 1.0, np.exp(-(tt - dur) / 0.01))
        amp *= np.minimum(tt / 0.002, 1.0)
        e = env * (1.5 if accent else 1.0)
        fc = base + e * np.exp(-tt / (0.2 if accent else 0.12))
        y = sweep_filt(x * amp, "lowpass", fc, None, q, chunk=64)
        y = drive(y * (1.8 if accent else 1.2), k * 0.35) * (1.25 if accent else 1.0) * vol
        self.add(bus if bus is not None else self.bass, y, t)

    def sub(self, t, dur, f, vol=0.8, bus=None):
        n = int((dur + 0.05) * SR)
        tt = np.arange(n) / SR
        x = np.sin(2 * np.pi * f * tt) * np.minimum(tt / 0.004, 1) * np.where(tt < dur, 1, np.exp(-(tt - dur) / 0.02)) * vol
        self.add(bus if bus is not None else self.bass, x, t)

    def supersaw(self, t, dur, midis, vol=0.3, lp=3800, voices=5, att=0.004, rel=0.05, detune=0.012):
        n = int((dur + rel + 0.05) * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for m in midis:
            f = mtof(m)
            for v in range(voices):
                d = (v - (voices - 1) / 2) / max((voices - 1) / 2, 1) * detune
                x += saw(f * (1 + d) * tt + self.rng.random())
        x *= vol / (voices * 1.6)
        env = np.minimum(tt / att, 1.0) * np.where(tt < dur, 1.0, np.exp(-(tt - dur) / rel))
        x = filt(x * env, "lowpass", lp, 0.9)
        self.add(self.music, x, t)

    def pluck(self, t, midi, dur=0.18, vol=0.22):
        n = int((dur + 0.05) * SR)
        tt = np.arange(n) / SR
        x = (saw(mtof(midi) * tt) + np.sign(np.sin(2 * np.pi * mtof(midi) * 1.004 * tt))) * 0.5
        fc = 600 + 3500 * np.exp(-tt / 0.05)
        x = sweep_filt(x, "lowpass", fc, None, 3.0, chunk=64) * np.exp(-tt / (dur * 0.5)) * vol
        self.add(self.music, x, t)

    def pad_note(self, t, dur, midis, vol=0.14, lp=1800):
        n = int(dur * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for m in midis:
            f = mtof(m)
            for dt in (-0.006, 0.0, 0.006):
                x += saw(f * (1 + dt) * tt + self.rng.random())
        env = np.minimum(tt / (dur * 0.35), 1) * np.minimum((dur - tt) / (dur * 0.3), 1)
        x = filt(x * env * vol / (len(midis) * 2), "lowpass", lp, 0.8)
        self.add(self.pad, x, t)

    def bell(self, t, midi, vol=0.1):
        n = int(0.9 * SR)
        tt = np.arange(n) / SR
        f = mtof(midi)
        x = (np.sin(2 * np.pi * f * tt) + 0.4 * np.sin(2 * np.pi * f * 2.76 * tt) * np.exp(-tt / 0.2)) * np.exp(-tt / 0.35) * vol
        self.add(self.music, x, t)

    def screech(self, t, dur, f0, f1, vol=0.25):
        n = int(dur * SR)
        tt = np.arange(n) / SR
        fr = f0 * (f1 / f0) ** (tt / dur)
        x = saw(np.cumsum(fr) / SR)
        x = sweep_filt(x, "bandpass", fr * 1.5, None, 6.0, chunk=64)
        x = drive(x * 3, 3) * vol * np.minimum(tt / 0.01, 1) * np.minimum((dur - tt) / 0.05, 1)
        self.add(self.music, x, t)

    # -------------------------------------------------- arrangement
    def build(self):
        st, STEP, BAR = self.st, self.STEP, self.BAR
        root = st["root_midi"]
        for si, sec in enumerate(self.secs):
            kind, alt = sec["kind"], sec["alt"]
            for bi in range(sec["bars"]):
                bar = sec["start"] + bi
                prog = (bi + 0.5) / sec["bars"]
                bars_left = sec["bars"] - bi
                chord = st["chords"][bar % 4]
                if kind == "buildup" and bi == 0:
                    self.riser(bar * BAR, sec["bars"] * BAR - 4 * STEP)
                if kind == "drop" and bi == 0:
                    self.crash(bar * BAR)
                for step in range(16):
                    t = self.step_time(bar, step)
                    self.step(sec, si, bar, bi, step, t, prog, bars_left, chord, root)
                if kind == "breakdown" or (kind == "normal" and alt and self.style in ("trance", "acid")):
                    pass
                if kind == "breakdown" and bi % 2 == 0:
                    self.breakdown_bar(bar, bi, chord)

    def step(self, sec, si, bar, bi, step, t, prog, bars_left, chord, root):
        kind, alt, sty = sec["kind"], sec["alt"], self.style
        STEP = self.STEP
        last_bar = bi == sec["bars"] - 1
        drop = kind == "drop"
        if kind == "buildup":
            if last_bar and step >= 12:
                return  # silence before the drop
            p = (bi * 16 + step) / (sec["bars"] * 16)
            lvl = 0.2 + 0.8 * min(1.0, p * 1.3)
            if p < 0.25:
                kk = step % 8 == 0
            elif p < 0.5:
                kk = step % 4 == 0
            elif p < 0.7:
                kk = step % 2 == 0
            else:
                kk = True
            if kk:
                self.kick(t, lvl)
                self.kicks.append((t, 0.5))
                if p >= 0.85:
                    self.kick(t + STEP / 2, lvl * 0.8)
            iv = 4 if bars_left > sec["bars"] / 2 else (2 if bars_left > 2 else 1)
            if step % iv == 0:
                self.snare(t, 0.1 + p * 0.4, 1 + p * 1.6)
            if sty == "acid" and step % 2 == 0:
                self.acid_step(sec, bar, bi, step, t, p, "buildup")
            if sty in ("hardhouse", "trance") and step % 4 == 2:
                self.bass_note(bar, step, t, root, chord, kind)
            return

        if kind == "breakdown":
            if step % 4 == 2:
                self.hat(t, lvl=0.5)
            if step == 0 and bi == sec["bars"] - 1 and False:
                pass
            if sty == "acid" and step % 2 == 0 and ACID[1][step]:
                self.acid_step(sec, bar, bi, step, t, prog * 0.5, "breakdown")
            return

        # ---- groove / drop / bridge(normal alt)
        play_kick = step % 4 == 0
        if play_kick:
            self.kick(t, 1.0)
            if sty == "trance":
                self.kick(t, 0.5, "techno")
            self.kicks.append((t, 1.0))
        if step in (4, 12):
            self.clap(t, 1.0 if drop else 0.8)
        if step % 4 == 2:
            self.hat(t, open_=True, lvl=1.0 if drop else 0.8)
        elif step % 2 == 1 or (step % 4 != 0):
            self.hat(t, lvl=0.6 if not drop else 0.8)
        if drop and step % 2 == 0 and True:
            self.ride(t, 0.6)
        if bar % 4 == 3 and step == 14:
            n = int(0.1 * SR)
            tt = np.arange(n) / SR
            self.add(self.drums, filt(self.noise(n), "highpass", 7000) * np.exp(-tt / 0.04) * 0.5, t)
        # style layers
        if sty == "hardhouse":
            self.hardhouse_step(sec, bar, step, t, chord, root, drop, alt)
        elif sty == "trance":
            self.trance_step(sec, bar, bi, step, t, chord, root, drop, alt)
        elif sty == "acid":
            self.acid_step(sec, bar, bi, step, t, 0.5, kind)
            if step % 4 == 2:
                self.sub(t, STEP * 1.5, mtof(root), 0.35)
        else:
            self.schranz_step(sec, bar, bi, step, t, drop, alt)

    # ---- style helpers
    def bass_note(self, bar, step, t, root, chord, kind):
        n = int(self.STEP * 1.4 * SR)
        f = mtof(root + 12 + chord)
        tt = np.arange(n) / SR
        x = saw(f * tt) * np.exp(-tt / 0.12) * np.minimum(tt / 0.003, 1)
        x = sweep_filt(x, "lowpass", 600 + 900 * np.exp(-tt / 0.08), None, 2.0, chunk=64)
        self.add(self.bass, x * 0.9, t)
        self.sub(t, self.STEP * 1.2, mtof(root + chord), 0.5)

    def rumble(self, t):
        n = int(self.STEP * 3.2 * SR)
        tt = np.arange(n) / SR
        f = 55 * (46 / 55) ** np.minimum(tt / (self.STEP * 3), 1)
        x = saw(np.cumsum(f) / SR) * np.minimum(tt / (self.STEP * 0.6), 1) * np.where(tt < self.STEP * 1.6, 1, np.exp(-(tt - self.STEP * 1.6) / 0.05))
        x = drive(filt(x, "lowpass", 160, 1.0) * 2.5, 6) * 0.7
        self.add(self.bass, x, t)

    def hardhouse_step(self, sec, bar, step, t, chord, root, drop, alt):
        STEP = self.STEP
        if step % 4 == 2:
            self.bass_note(bar, step, t, root, chord, sec["kind"])
        DONK = [(2, 12), (6, 12), (7, 19), (10, 12), (14, 15), (15, 12)]
        DONKA = [(2, 12), (3, 24), (6, 12), (10, 19), (11, 12), (14, 24)]
        for s, semi in (DONKA if alt else DONK):
            if s == step and (drop or sec["kind"] == "normal"):
                f = mtof(root + 12 + semi + chord)
                n = int(0.16 * SR)
                tt = np.arange(n) / SR
                fr = f * (1 + 0.5 * np.exp(-tt / 0.012))
                x = (np.sin(2 * np.pi * np.cumsum(fr) / SR) + 0.3 * saw(np.cumsum(fr) / SR)) * np.exp(-tt / 0.045) * 0.5
                self.add(self.music, filt(x, "lowpass", 3500), t)
        if step in (3, 11):
            self.cowbell(t, 0.6 if drop else 0.35)
        if drop:
            HI, HB, HU, HD = [12, 16, 19], [10, 14, 17], [14, 17, 21], [15, 19, 22]
            HORN = [HI, HU, HI, HD, HI, HU, HB, HI] if alt else [HI, HI, HB, HI, HI, HU, HI, HB]
            if step % 2 == 0:
                ch = HORN[step // 2]
                self.supersaw(t, STEP * 1.4, [root + 24 + chord + c for c in ch], vol=0.45, lp=2800, voices=3, att=0.01, rel=0.08, detune=0.008)

    def trance_step(self, sec, bar, bi, step, t, chord, root, drop, alt):
        STEP = self.STEP
        CH = [[0, 3, 7], [-4, 0, 3], [3, 7, 10], [-2, 2, 5]][bar % 4]
        if step % 4 == 2:
            self.sub(t, STEP * 3.0, mtof(root + (CH[0] if CH[0] > -3 else CH[0] + 12 - 12)), 0.55)
            self.bass_note(bar, step, t, root, chord, sec["kind"])
        if step % 4 == 2:
            self.supersaw(t, STEP * 1.6, [57 + c for c in CH], vol=0.5, lp=4200)
        ARP = [0, 1, 2, 1, 0, 2, 1, 2, 0, 1, 2, 1, 2, 1, 0, 1]
        if sec["kind"] == "normal" or drop:
            if drop or step % 2 == 0:
                self.pluck(t, 69 + CH[ARP[step]] + (12 if bar % 2 else 0), vol=0.18)
        if drop:
            LEAD = [[(0, 12, 6), (6, 12, 2), (8, 15, 8)], [(0, 15, 6), (6, 15, 2), (8, 12, 8)],
                    [(0, 19, 6), (6, 19, 2), (8, 22, 8)], [(0, 17, 6), (6, 17, 2), (8, 14, 8)]][bar % 4]
            for s, semi, ln in LEAD:
                if s == step:
                    self.supersaw(t, STEP * ln, [57 + semi + 12 * (1 if alt else 0)], vol=0.6, lp=5000, voices=7, att=0.01, rel=0.08, detune=0.02)

    def acid_step(self, sec, bar, bi, step, t, prog, kind):
        STEP = self.STEP
        pi = ACID_PART_PAT[min(self.secs.index(sec), 6)]
        n = ACID[pi][step]
        if n is None:
            return
        semi, acc, sl = n
        root = self.st["root_midi"]
        if kind == "drop" and bar % 4 == 3 and step >= 8:
            semi += 12
        sweep = 0.5 - 0.5 * np.cos((bar % 16) / 16 * 2 * np.pi)
        if kind == "drop":
            base, env, q = 700 + sweep * 1800, 6000, 21
        elif kind == "buildup":
            base, env, q = 200 + prog ** 2 * 4200, 3000, 14
        elif kind == "breakdown":
            base, env, q = 240 + sweep * 600, 1500, 12
        else:
            base, env, q = 180 + sweep * 1400, 3000, 18
        prev = None
        if sl:
            pn = ACID[pi][(step - 1) % 16]
            prev = root + (pn[0] if pn else semi)
        dur = STEP * (1.6 if sl else 0.85)
        self.acid(t, dur, root + semi, acc, sl, prev, bar, base, env, q, vol=0.55, bus=self.music)

    def schranz_step(self, sec, bar, bi, step, t, drop, alt):
        STEP = self.STEP
        LOOP = [1, .45, .7, .55, .95, .4, .75, .6, 1, .45, .65, .55, .9, .5, .8, .7]
        self.perc_crush(t, LOOP[step] * (1.0 if drop else 0.7))
        if step % 4 == 2:
            self.rumble(t)
        if step in (6, 14):
            self.metal(t, 560 if step == 6 else 470, 0.7)
        if step == 0 and drop and bar % 2 == 0:
            self.screech(t, STEP * 7, 700, 2400 if bar % 4 == 0 else 1400, 0.3)
        if drop and step % 4 == 0:
            self.sub(t, STEP * 0.8, 55 * (1.5 if (bar % 4 == 3 and step >= 8) else 1), 0.0)
        if step in (2, 10) and (drop or alt):
            self.acid(t, STEP * 0.8, 45 + (12 if step == 10 else 0) + (3 if alt else 0), step == 10, False, None, bar, 500, 3500, 12, vol=0.35, bus=self.music, k=18)

    def breakdown_bar(self, bar, bi, chord):
        BAR = self.BAR
        t = bar * BAR
        root = self.st["root_midi"]
        mins = [0, 3, 7, 10]
        prog = [[0, 3, 7, 10], [-4, 0, 3, 7], [3, 7, 10, 14], [-2, 2, 5, 9]][(bar // 2) % 4]
        self.pad_note(t, BAR * 2.1, [root + 24 + c for c in prog], vol=0.9, lp=1400 + 200 * bi)
        for i in range(8):
            if self.rng.random() < 0.8:
                self.bell(t + i * self.STEP * 4 * 0.5 * 1.0, root + 36 + prog[i % 4] + (12 if i % 3 == 0 else 0), vol=0.08)

    # -------------------------------------------------- mix
    def mix(self):
        N, TAIL = self.N, self.TAIL
        L = N + TAIL
        # sidechain duck envelope applied to bass / music / pad
        duck = np.ones(L)
        tau = self.STEP * 0.9
        ln = int(tau * 6 * SR)
        xs = np.arange(ln) / SR
        shape = 1 - 0.65 * np.exp(-xs / tau)
        for t, s in self.kicks:
            i = int(t * SR)
            if i >= L:
                continue
            e = min(i + ln, L)
            sh = 1 - (1 - shape[:e - i]) * s
            duck[i:e] = np.minimum(duck[i:e], sh)
        # reverb (circular) for pad + a bit of music
        irn = int(1.6 * SR)
        ir = self.noise(irn) * np.exp(-np.arange(irn) / (0.45 * SR))
        ir = filt(ir, "lowpass", 5000)
        # fold tails to make the loop seamless
        def fold(x):
            y = x[:N].copy()
            ex = x[N:N + TAIL]
            y[:len(ex)] += ex[:N] if len(ex) > N else ex
            return y
        # per-bus level matching (bus RMS measured over the main drop so every style sits the same in the mix)
        d0, d1 = int(self.BAR * SR * 34), int(self.BAR * SR * 44)
        rms = lambda b: np.sqrt((b[d0:d1] ** 2).mean()) + 1e-9
        self.drums = self.drums * (0.30 / rms(self.drums))
        self.music = self.music * (0.13 / rms(self.music * duck))
        self.bass = self.bass * min(1.3, 0.17 / rms(self.bass * duck)) if rms(self.bass) > 1e-6 else self.bass
        self.pad = self.pad * 0.5
        wetsrc = (self.pad + self.music * 0.3 + self.fx * 0.2)[:N]
        wet = fftconvolve(wetsrc, ir * 0.04)
        drums = fold(self.drums)
        bass = fold(self.bass * duck)
        music = fold(self.music * duck)
        pad = fold(self.pad * (0.5 + 0.5 * duck))
        fx = fold(self.fx)
        wet_f = wet[:N].copy()
        tl = wet[N:]
        wet_f[:len(tl)] += tl
        # circular dotted-8th delay on the music bus (3 steps, feedback 0.38) ping-ponged L/R
        dl = int(3 * self.STEP * SR)
        musw = filt(music, "highpass", 300)
        echoL = np.zeros(N)
        echoR = np.zeros(N)
        for k in range(1, 6):
            tgt = echoL if k % 2 == 0 else echoR
            tgt += np.roll(musw, dl * k) * (0.38 ** k) * 1.2
        # stereo assembly
        haas = int(0.011 * SR)
        wide = lambda x, a: (x, np.roll(x, haas) * a)
        mL, mR = wide(music, 0.9)
        pL, pR = wide(pad, 0.8)
        L_ = drums + bass + mL + pL + fx + wet_f * 0.9 + echoL + echoR * 0.4
        R_ = drums + bass + mR + np.roll(pR, 0) + fx * 0.9 + wet_f * 0.9 + echoR + echoL * 0.4
        # silence window before each drop (last beat of every build-up) - applied to the whole master
        gate = np.ones(N)
        r = int(0.006 * SR)
        for sec in self.secs:
            if sec["kind"] == "buildup":
                s0 = int(((sec["start"] + sec["bars"]) * 16 - 4) * self.STEP * SR)
                s1 = int((sec["start"] + sec["bars"]) * 16 * self.STEP * SR)
                gate[s0:s1] = 0
                gate[s0 - r:s0] = np.linspace(1, 0, r)
        L_ *= gate
        R_ *= gate
        # master: dull-dark club lowpass then soft clip, normalise
        stereo = np.stack([L_, R_], axis=1)
        stereo = np.stack([filt(stereo[:, 0], "lowpass", 9000, 0.6), filt(stereo[:, 1], "lowpass", 9000, 0.6)], axis=1)
        stereo = np.tanh(stereo * 0.9) / 0.9
        stereo = stereo / np.max(np.abs(stereo)) * 0.89
        return stereo

    def sidecar(self):
        beats = TOTAL_BARS * 4
        secs = []
        for s in self.secs:
            secs.append(dict(startBeat=s["start"] * 4, lengthBeats=s["bars"] * 4, kind=s["kind"], name=s["name"]))
        return dict(bpm=self.bpm, style=self.st["name"], beatsPerBar=4, totalBeats=beats,
                    loopSeconds=self.N / SR, sampleRate=SR, sections=secs)


THEME = "neon"
TRACKS = ["hardhouse", "trance", "acid"]
BASE_BPM = {"hardhouse": 130, "trance": 140, "acid": 150}   # original tempo = seed of the overnight loop
BPMS = [130, 140, 150, 160]


def make_music(track, bpm, outdir=None):
    """Render one Neon loop to <outdir>/<track>_<bpm>.ogg + .json."""
    from musicio import write_loop
    tr = Track(bpm, track, seed=1000 + BASE_BPM[track] + (0 if bpm == BASE_BPM[track] else bpm))
    tr.build()
    st = tr.mix()
    sc = tr.sidecar()
    sc["track"], sc["theme"] = track, THEME
    write_loop(outdir or OUT, f"{track}_{bpm}", st, sc)
    print(f"neon/{track}_{bpm}: {tr.N / SR:.1f}s, peak {np.max(np.abs(st)):.2f}, rms {np.sqrt((st ** 2).mean()):.3f}", flush=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--track", default="")
    ap.add_argument("--bpm", type=int, default=0)
    a = ap.parse_args()
    for t in ([a.track] if a.track else TRACKS):
        for b in ([a.bpm] if a.bpm else BPMS):
            make_music(t, b)

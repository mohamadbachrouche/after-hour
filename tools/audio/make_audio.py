"""After Hour audio generator. Run from the repo root:
    uv run --with numpy --with scipy --with soundfile python tools/audio/make_audio.py [--sfx-only|--music-only] [--track deep] [--bpm 140]
(everything incl. the Neon set: uv run --with numpy --with scipy --with soundfile python tools/audio/make_music_all.py)

Writes Assets/_Project/Audio/Music/Bunker/<track>_<bpm>.ogg (+ .json sidecar; tracks warehouse/deep/industrial at
130/140/150/160 BPM = 12 loops) and Assets/_Project/Audio/Sfx/<id>.wav.
The game is set in a Berlin techno club, so all four music presets are dark warehouse techno
(CLUB_PARTS arrangement kept: 68 bars, 272 beats, seamless loop):
  130 deep / hypnotic   round kick, reverberant rumble bass between the kicks, dubby minor chord stab with
                        tempo-synced delay, shuffled 16th hats, sparse metallic perc loop
  140 peak-time warehouse (default)  hard distorted kick + rolling rumble, 16th hats with accents, open hat
                        on every off-beat, gated-reverb clap on 2 and 4, industrial metal hits, one/two-note
                        detuned-saw riff through a slowly opening resonant low-pass, noise risers + snare rolls,
                        kick-less filtered breakdown with reverse cymbal / impact into the drop
  150 acid techno       the 140 drum section with a squelching 303 line (resonant filter envelope, accents,
                        slides, distortion) on top
  160 hard / industrial distorted kick + rumble, bitcrushed percussion loops, metallic screeches, no melody
Everything is rendered with numpy/scipy: no samples, deterministic seed. Kick and low end are mono and dominant,
the master is soft-clipped and look-ahead limited (true peak <= -1 dBFS) at roughly -9 LUFS."""
import argparse
import json
import os
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import oaconvolve, resample_poly
from scipy.ndimage import maximum_filter1d, uniform_filter1d

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dsp import SR, mtof, filt, sweep_filt, drive, saw, crush, lufs_approx  # noqa: E402
import make_sfx  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Audio")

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

# per-preset recipe. kick: f0, f1 (Hz), pitch tau, amp tau, drive, length; hats: swing; duck depths
STYLES = {
    "deep": dict(name="deep", root=33, swing=0.13, kick=(130, 50, 0.030, 0.16, 1.6, 0.55), rumble=1.25, rtau=0.42,
              hat=0.7, clap=0.55, oh=0.6, stab=True, riff=False, acid=False, perc="sparse", crushperc=False),
    "warehouse": dict(name="warehouse", root=31, swing=0.0, kick=(260, 50, 0.022, 0.10, 2.6, 0.42), rumble=1.0, rtau=0.34,
              hat=1.0, clap=1.0, oh=1.0, stab=False, riff=True, acid=False, perc="metal", crushperc=False),
    "acid": dict(name="acid", root=27, swing=0.0, kick=(250, 48, 0.022, 0.10, 2.6, 0.40), rumble=0.9, rtau=0.30,
              hat=0.9, clap=0.9, oh=0.9, stab=False, riff=False, acid=True, perc="metal", crushperc=False),
    "industrial": dict(name="industrial", root=33, swing=0.0, kick=(320, 52, 0.020, 0.12, 5.0, 0.40), rumble=1.1, rtau=0.28,
              hat=0.7, clap=0.9, oh=0.8, stab=False, riff=False, acid=False, perc="crush", crushperc=True),
}


def pan_gains(p):
    a = (p + 1.0) * np.pi / 4
    return float(np.cos(a)), float(np.sin(a))


class Track:
    def __init__(self, bpm, style, seed):
        self.bpm = bpm
        self.style = style
        self.st = STYLES[style]
        self.rng = np.random.default_rng(seed)
        self.STEP = 60.0 / bpm / 4
        self.BAR = self.STEP * 16
        self.N = int(round(TOTAL_BARS * self.BAR * SR))
        self.TAIL = int(3.5 * SR)
        L = self.L = self.N + self.TAIL
        f32 = lambda: np.zeros(L, dtype=np.float32)
        s32 = lambda: np.zeros((2, L), dtype=np.float32)
        self.kickbus, self.trig = f32(), f32()          # mono: kick, kick body for the rumble reverb
        self.hats, self.perc, self.clapb, self.fx = s32(), s32(), s32(), s32()
        self.clapsend = f32()
        self.kicks = []                                  # (time, strength) sidechain triggers
        self.riff_ev, self.acid_ev, self.stab_ev, self.pad_ev, self.screech_ev = [], [], [], [], []
        self.cut_pts = []                                # (bar_start_time, kind) for filter automation
        self.secs = []
        b = 0
        for kind, name, bars, alt in PARTS:
            self.secs.append(dict(kind=kind, name=name, bars=bars, alt=alt, start=b))
            b += bars
        self.cache = {}

    # -------------------------------------------------- helpers
    def noise(self, n):
        return self.rng.uniform(-1, 1, n)

    def put(self, bus, x, t, g=1.0, pan=0.0):
        i = int(round(t * SR))
        if i < 0 or i >= self.L:
            return
        e = min(i + len(x), self.L)
        seg = x[:e - i]
        if bus.ndim == 1:
            bus[i:e] += seg * g
        else:
            gl, gr = pan_gains(pan)
            bus[0, i:e] += seg * g * gl * 1.414
            bus[1, i:e] += seg * g * gr * 1.414

    def step_time(self, bar, step):
        t = (bar * 16 + step) * self.STEP
        if self.st["swing"] and step % 2 == 1:
            t += self.STEP * self.st["swing"]
        return t

    # -------------------------------------------------- one-shot voices (rendered once, cached)
    def kick_sample(self):
        if "kick" in self.cache:
            return self.cache["kick"]
        f0, f1, ptau, atau, drv, ln = self.st["kick"]
        n = int(ln * SR)
        tt = np.arange(n) / SR
        fr = f1 + (f0 - f1) * np.exp(-tt / ptau)
        ph = np.cumsum(fr) / SR
        body = np.sin(2 * np.pi * ph) * np.exp(-tt / atau)
        body *= 1 - np.exp(-tt / 0.0007)
        click = filt(self.noise(n), "highpass", 2500) * np.exp(-tt / 0.003) * 0.35
        ramp = 1 - np.exp(-tt / 0.0004)
        x = drive((body + click) * 1.0, drv) if drv > 1.2 else body + click
        if self.style == "deep":
            x = drive(body * 1.2, 1.4) + click * 0.5
        x *= ramp
        x *= np.minimum((ln - tt) / 0.05, 1.0)
        x /= np.max(np.abs(x))
        self.cache["kick"] = x
        return x

    def hat_sample(self, open_, var):
        key = ("hat", open_, var)
        if key in self.cache:
            return self.cache[key]
        d = 0.16 if open_ else 0.035
        n = int((d * 3.0 + 0.02) * SR)
        tt = np.arange(n) / SR
        met = np.zeros(n)
        for f in (2480, 3350, 4570, 5810, 7230, 9100):
            met += np.sign(np.sin(2 * np.pi * f * (1 + 0.01 * var) * tt))
        x = filt(self.noise(n) * 0.6 + met * 0.15, "highpass", 6500 + 400 * var)
        x = x * np.exp(-tt / (d * (0.55 if open_ else 0.45)))
        x *= np.minimum(tt / 0.0006, 1.0)
        x *= 0.5 if open_ else 0.55
        self.cache[key] = x
        return x

    def clap_sample(self):
        if "clap" in self.cache:
            return self.cache["clap"]
        n = int(0.5 * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for off in (0.0, 0.010, 0.021):
            m = tt >= off
            x[m] += self.noise(int(m.sum())) * np.exp(-(tt[m] - off) / 0.006)
        x += self.noise(n) * np.exp(-tt / 0.05) * (tt > 0.03) * 0.5
        x = filt(x, "bandpass", 1500, 1.0) * 1.6
        # gated reverb: dense decaying noise, hard gate at 0.16 s
        ir = filt(self.noise(int(0.25 * SR)), "highpass", 500) * np.exp(-np.arange(int(0.25 * SR)) / (0.07 * SR))
        rev = oaconvolve(x, ir)[:n] * 0.04
        gate = np.where(tt < 0.15, 1.0, np.maximum(1 - (tt - 0.15) / 0.015, 0.0))
        out = x * 0.8 + rev * gate
        self.cache["clap"] = out
        return out

    def snare_sample(self, pitch):
        key = ("snare", round(pitch, 2))
        if key in self.cache:
            return self.cache[key]
        n = int(0.2 * SR)
        tt = np.arange(n) / SR
        body = np.sin(2 * np.pi * 190 * pitch * tt) * np.exp(-tt / 0.03) * 0.5
        x = filt(self.noise(n), "highpass", 1800 * pitch) * np.exp(-tt / 0.045) * 0.7 + body
        self.cache[key] = x
        return x

    def metal_sample(self, f, ring=0.35):
        key = ("metal", f, ring)
        if key in self.cache:
            return self.cache[key]
        n = int((ring * 4 + 0.05) * SR)
        tt = np.arange(n) / SR
        x = np.zeros(n)
        for r, g in ((1.0, 1.0), (1.51, 0.8), (2.09, 0.6), (2.76, 0.5), (3.9, 0.3)):
            x += np.sin(2 * np.pi * f * r * tt) * g * np.exp(-tt / (ring / r))
        x += np.sign(np.sin(2 * np.pi * f * 1.37 * tt)) * 0.15 * np.exp(-tt / 0.03)
        x = filt(x, "bandpass", f * 2.2, 0.8) * 1.4 * np.minimum(tt / 0.0008, 1.0)
        x *= np.minimum((n / SR - tt) / 0.03, 1.0)
        self.cache[key] = x
        return x

    def crush_sample(self, var):
        key = ("crush", var)
        if key in self.cache:
            return self.cache[key]
        n = int(0.09 * SR)
        tt = np.arange(n) / SR
        x = crush(self.noise(n), 3) * np.exp(-tt / (0.012 + 0.01 * var))
        x = drive(filt(x, "highpass", 1800 + 700 * var) * 1.5, 2.0) * 0.55
        self.cache[key] = x
        return x

    def impact_sample(self):
        if "impact" in self.cache:
            return self.cache["impact"]
        n = int(2.4 * SR)
        tt = np.arange(n) / SR
        fr = 28 + 90 * np.exp(-tt / 0.12)
        sub = np.sin(2 * np.pi * np.cumsum(fr) / SR) * np.exp(-tt / 0.7)
        nz = filt(self.noise(n), "lowpass", 4000) * np.exp(-tt / 0.35) * 0.45
        ir = self.noise(int(1.4 * SR)) * np.exp(-np.arange(int(1.4 * SR)) / (0.35 * SR))
        rev = oaconvolve(filt(nz, "bandpass", 900, 0.6), ir)[:n] * 0.03
        x = sub * 0.9 + nz + rev
        self.cache["impact"] = x
        return x

    def crash_sample(self):
        if "crash" in self.cache:
            return self.cache["crash"]
        n = int(2.4 * SR)
        tt = np.arange(n) / SR
        x = filt(self.noise(n), "highpass", 5500) * np.exp(-tt / 0.6) * 0.5
        self.cache["crash"] = x
        return x

    def rev_cymbal(self, t0, dur, lvl=1.0):
        n = int(dur * SR)
        tt = np.arange(n) / SR
        x = filt(self.noise(n), "highpass", 4000)
        x *= (tt / dur) ** 2.5 * 0.55 * np.minimum((dur - tt) / 0.004, 1.0)
        self.put(self.fx, x, t0, lvl, pan=0.0)

    def riser(self, t0, dur, lvl=1.0):
        n = int(dur * SR)
        tt = np.arange(n) / SR
        fc = 250 * (8000 / 250) ** (tt / dur)
        for ch, pan in ((0, -0.5), (1, 0.5)):
            x = sweep_filt(self.noise(n), "bandpass", fc, None, 2.5, chunk=96)
            x *= (tt / dur) ** 1.6 * 0.8
            self.put(self.fx, x, t0, lvl, pan=pan)

    # -------------------------------------------------- arrangement
    def build(self):
        STEP, BAR, st = self.STEP, self.BAR, self.st
        ks = self.kick_sample()
        for sec in self.secs:
            kind, alt = sec["kind"], sec["alt"]
            nb = sec["bars"]
            for bi in range(nb):
                bar = sec["start"] + bi
                prog = (bi + 0.5) / nb
                self.cut_pts.append((bar * BAR, kind, bi, nb, alt, bar))
                t0 = bar * BAR
                if kind == "buildup" and bi == 0:
                    self.riser(t0, nb * BAR - 4 * STEP, 1.0)
                if kind == "breakdown" and bi == nb - 2:
                    self.rev_cymbal(t0 + 0.0, 2 * BAR - 0.02, 0.9)
                if kind == "breakdown":
                    self.breakdown_bar(bar, bi, nb)
                if kind == "drop" and bi == 0:
                    self.put(self.fx, self.impact_sample(), t0, 0.9)
                    self.put(self.fx, self.crash_sample(), t0, 0.7)
                if kind == "normal" and not alt and bi == 0 and bar == 0:
                    pass
                for step in range(16):
                    t = self.step_time(bar, step)
                    self.step(sec, bar, bi, step, t, prog, ks)

    def kick_hit(self, t, lvl, strength=1.0, rumble=True):
        ks = self.kick_sample()
        self.put(self.kickbus, ks, t, lvl)
        if rumble:
            n = int(0.25 * SR)
            self.put(self.trig, filt(ks[:n], "lowpass", 130, 0.7), t, lvl)
        self.kicks.append((t, strength))

    def hat_pattern(self, t, step, bar, drop, vel_mul=1.0):
        st = self.st
        HV = [0.35, 0.55, 0, 0.8, 0.45, 0.6, 0, 0.95, 0.35, 0.55, 0, 0.8, 0.45, 0.65, 0, 1.0]
        if step % 4 == 2:
            self.put(self.hats, self.hat_sample(True, step // 4 % 2), t, st["oh"] * (0.9 if drop else 0.75) * vel_mul,
                     pan=0.25 if (step // 4) % 2 else -0.25)
        else:
            v = HV[step] * (1.0 + 0.1 * (self.rng.random() - 0.5)) * (1.0 if drop else 0.8)
            self.put(self.hats, self.hat_sample(False, step % 3), t, v * st["hat"] * vel_mul,
                     pan=-0.2 + 0.4 * ((step % 3) / 2))

    def step(self, sec, bar, bi, step, t, prog, ks):
        kind, alt, bpm, st = sec["kind"], sec["alt"], self.bpm, self.st
        STEP, BAR = self.STEP, self.BAR
        nb = sec["bars"]

        if kind == "breakdown":
            if step % 4 == 2 and bi >= 2:
                self.put(self.hats, self.hat_sample(False, 1), t, 0.22 * st["hat"], pan=0.3)
            if st["perc"] != "crush" and bi % 2 == 1 and step == 6:
                self.put(self.perc, self.metal_sample(420), t, 0.18, pan=-0.4)
            if self.style == "acid" and ACID[1][step] is not None and bi >= 2:
                self.acid_note(sec, bar, step, t, "breakdown", prog)
            if st["stab"] and step in (3, 10) and bi % 2 == 0:
                self.stab_ev.append((t, bar, 0.8))
            return

        if kind == "buildup":
            last = bi == nb - 1
            if last and step >= 12:
                return                                   # silence before the drop
            p = (bi * 16 + step) / (nb * 16)
            if not last or step < 12:
                if step % 4 == 0 and not (bi >= nb - 1 and step >= 8):
                    self.kick_hit(t, 0.95 + 0.05 * p, 0.8, rumble=False)
                    # rumble bed returns late in the build
            iv = 8 if p < 0.30 else (4 if p < 0.55 else (2 if p < 0.8 else 1))
            if step % iv == 0 and p > 0.12:
                self.put(self.clapb, self.snare_sample(1.0 + p * 1.4), t, 0.15 + 0.6 * p)
            if step % 4 == 2:
                self.put(self.hats, self.hat_sample(True, 0), t, 0.35 + 0.4 * p, pan=0.2)
            if step % 2 == 1 or p > 0.5:
                self.put(self.hats, self.hat_sample(False, step % 3), t, 0.3 + 0.4 * p, pan=-0.2)
            if self.style == "acid" and step % 2 == 0:
                self.acid_note(sec, bar, step, t, "buildup", p)
            if st["riff"] and p > 0.15 and step in (3, 6, 10, 14):
                self.riff_ev.append((t, 0, False, "buildup", p))
            if st["crushperc"] and step % 2 == 0:
                self.put(self.perc, self.crush_sample(step % 3), t, 0.3 + 0.6 * p, pan=0.0)
            return

        drop = kind == "drop"
        # ---- groove / drop / alt-bridge : kick always on the quarters
        layer = bi if kind == "normal" and not alt else 99    # Groove builds up layer by layer
        if kind == "normal" and alt:
            layer = 6
        if step % 4 == 0:
            self.kick_hit(t, 1.0, 1.0, rumble=(layer >= 4))
        # open off-beat hat from bar 1, closed 16ths from bar 2
        if layer >= 1 and step % 4 == 2:
            self.hat_pattern(t, step, bar, drop)
        elif layer >= 2 and step % 4 != 2:
            self.hat_pattern(t, step, bar, drop)
        # clap on 2 and 4
        if step in (4, 12) and layer >= 8 and not (kind == "normal" and alt):
            self.put(self.clapb, self.clap_sample(), t, st["clap"] * (1.0 if drop else 0.8))
        if kind == "normal" and alt and step in (4, 12) and bi % 2 == 1:
            self.put(self.clapb, self.clap_sample(), t, st["clap"] * 0.45)
        # fill every 4th bar
        if bar % 4 == 3 and step >= 14 and layer >= 8:
            self.put(self.clapb, self.snare_sample(1.2), t, 0.35)
        # ---- percussion
        if layer >= 3 or drop:
            self.perc_step(sec, bar, bi, step, t, drop, alt)
        # ---- tonal
        if st["riff"] and (layer >= 8 or drop or alt):
            self.riff_step(sec, bar, bi, step, t, drop, alt)
        if st["acid"] and (layer >= 6 or drop or alt):
            self.acid_note(sec, bar, step, t, kind, 0.5)
        if st["stab"] and (layer >= 6 or drop):
            if step in (3, 10) or (step == 14 and bar % 4 == 3):
                self.stab_ev.append((t, bar, 1.0 if drop else 0.8))

    def perc_step(self, sec, bar, bi, step, t, drop, alt):
        st, STEP = self.st, self.STEP
        kind = st["perc"]
        if kind == "sparse":
            if step in (7, 13) and (bar % 2 == 0 or step == 13):
                self.put(self.perc, self.metal_sample(380 if step == 7 else 520, 0.4), t, 0.22 if not drop else 0.3,
                         pan=-0.5 if step == 7 else 0.5)
            if step == 11 and bar % 4 == 3:
                self.put(self.perc, self.metal_sample(760, 0.2), t, 0.2, pan=0.6)
        elif kind == "metal":
            if step in (6, 14) and (drop or bar % 2 == 1):
                self.put(self.perc, self.metal_sample(560 if step == 6 else 470, 0.3), t, 0.42 if drop else 0.3,
                         pan=-0.4 if step == 6 else 0.4)
            if step == 11 and drop and bar % 2 == 0:
                self.put(self.perc, self.metal_sample(980, 0.18), t, 0.22, pan=0.0)
            if step == 1 and drop and bar % 4 == 1:
                self.put(self.perc, self.metal_sample(310, 0.7), t, 0.3, pan=0.0)
        else:  # crush
            LOOP = [1, .4, .7, .5, .95, .35, .75, .55, 1, .4, .65, .5, .9, .45, .8, .7]
            if step % 2 == 1 or drop or step % 4 == 2:
                self.put(self.perc, self.crush_sample(step % 3), t, LOOP[step] * (0.75 if drop else 0.5),
                         pan=((step % 4) - 1.5) * 0.25)
            if step in (6, 14):
                self.put(self.perc, self.metal_sample(560 if step == 6 else 470, 0.3), t, 0.5 if drop else 0.3,
                         pan=-0.3 if step == 6 else 0.3)
            if step == 0 and drop and bar % 2 == 0:
                self.screech_ev.append((t, STEP * 7, 700, 2400 if bar % 4 == 0 else 1400))
            if drop and step in (2, 10) and bar % 2 == 1:
                self.put(self.perc, self.metal_sample(190, 0.25), t, 0.5, pan=0.0)

    def riff_step(self, sec, bar, bi, step, t, drop, alt):
        # hypnotic one/two-note riff: root with an occasional flat-second (phrygian)
        PAT = {3: 0, 6: 0, 10: 0, 11: 1, 14: 0}
        if step in PAT:
            semi = PAT[step]
            if bar % 4 == 3 and step == 14:
                semi = 1
            self.riff_ev.append((t, semi, step in (3, 11), sec["kind"], 0.5))

    def acid_note(self, sec, bar, step, t, kind, prog):
        pi = ACID_PART_PAT[min(self.secs.index(sec), 6)]
        n = ACID[pi][step]
        if n is None:
            return
        semi, acc, sl = n
        if kind == "drop" and bar % 4 == 3 and step >= 8:
            semi += 12
        prev = None
        if sl:
            pn = ACID[pi][(step - 1) % 16]
            prev = semi if pn is None else pn[0]
        self.acid_ev.append((t, semi, acc, sl, prev, kind, prog, bar))

    def breakdown_bar(self, bar, bi, nb):
        BAR = self.BAR
        if bi % 2 == 0:
            self.pad_ev.append((bar * BAR, BAR * 2.05, bi / nb))
        if self.st["perc"] != "crush" and bi in (3, 7):
            self.put(self.perc, self.metal_sample(300, 0.9), bar * BAR + 3 * self.STEP * 4, 0.25, pan=0.3)

    # -------------------------------------------------- continuous voices
    def mono_synth(self, events, kind):
        """Render riff / 303 events as one monophonic lane through a per-sample resonant low-pass."""
        L, STEP, root = self.L, self.STEP, self.st["root"]
        f = np.full(L, mtof(root), dtype=np.float64)
        amp = np.zeros(L)
        cut = np.full(L, 200.0)
        base = self.cutoff_base(kind)
        cut = base.copy()
        env_add = np.zeros(L)
        if kind == "riff":
            for (t, semi, acc, sk, p) in events:
                i0 = int(t * SR)
                dur = STEP * 0.9
                n = int(dur * SR)
                e = min(i0 + n + 600, L)
                if i0 >= L:
                    continue
                m = e - i0
                tt = np.arange(m) / SR
                f[i0:e] = mtof(root + 24 + semi)
                a = np.minimum(tt / 0.002, 1.0) * np.where(tt < dur, 1.0, np.exp(-(tt - dur) / 0.006))
                amp[i0:e] = np.maximum(amp[i0:e], a * (1.15 if acc else 1.0))
                env_add[i0:e] += (2600 if acc else 1500) * np.exp(-tt / 0.11)
            ph1 = np.cumsum(f) / SR
            ph2 = np.cumsum(f * 1.011) / SR
            x = saw(ph1) * 0.5 + saw(ph2) * 0.5
            x *= amp
            y = sweep_filt(x, "lowpass", np.clip(cut + env_add, 80, 12000), None, 5.0, chunk=64)
            y = filt(drive(y * 1.8, 2.0) * 0.8, "highpass", 110, 0.7)   # the rumble owns everything below
        else:  # acid 303
            prev_f = mtof(root + 12)
            for (t, semi, acc, sl, prev, k, p, bar) in events:
                i0 = int(t * SR)
                if i0 >= L:
                    continue
                dur = STEP * (1.6 if sl else 0.8)
                n = int(dur * SR)
                e = min(i0 + n + 800, L)
                m = e - i0
                tt = np.arange(m) / SR
                fn = mtof(root + semi)
                if sl and prev is not None:
                    fr = fn * (mtof(root + prev) / fn) ** np.exp(-tt / 0.035)
                else:
                    fr = fn * np.ones(m)
                f[i0:e] = fr
                a = np.minimum(tt / 0.002, 1.0) * np.where(tt < dur, 1.0, np.exp(-(tt - dur) / 0.01))
                amp[i0:e] = np.maximum(amp[i0:e], a * (1.35 if acc else 1.0))
                env_add[i0:e] += (6500 if acc else 3300) * np.exp(-tt / (0.22 if acc else 0.12))
            ph1 = np.cumsum(f) / SR
            x = saw(ph1) * amp
            y = sweep_filt(x, "lowpass", np.clip(cut + env_add, 80, 12000), None, 17.0, chunk=32)
            y = filt(drive(y * 2.6, 3.0) * 0.8, "highpass", 110, 0.7)
        return y

    def cutoff_base(self, kind):
        """Per-sample base cutoff automation: slowly opens over buildups, LFO in groove/drop, closed in breakdowns."""
        L, BAR = self.L, self.BAR
        arr = np.full(L, 400.0)
        for (t, k, bi, nb, alt, bar) in self.cut_pts:
            i0, i1 = int(t * SR), min(int((t + BAR) * SR), L)
            u = (np.arange(i1 - i0) / (i1 - i0) + bi) / nb
            lfo = 0.5 - 0.5 * np.cos((bar % 16) / 16 * 2 * np.pi)
            if kind == "riff":
                if k == "drop":
                    v = 900 + 1500 * lfo + 500 * u
                elif k == "buildup":
                    v = 250 * (7000 / 250) ** u
                elif k == "breakdown":
                    v = 220 + 380 * u
                else:
                    v = (350 + 900 * u * 0.5 + 250 * lfo) if not alt else 450 + 300 * lfo
                    if not alt:
                        v = 350 * (1500 / 350) ** u            # slow opening across the groove
            else:
                if k == "drop":
                    v = 700 + 1800 * lfo + 0 * u
                elif k == "buildup":
                    v = 200 + u ** 2 * 4200
                elif k == "breakdown":
                    v = 240 + 600 * lfo
                else:
                    v = 180 + 1400 * lfo
            arr[i0:i1] = v
        return arr

    def screeches(self):
        out = np.zeros(self.L, dtype=np.float32)
        for (t, dur, f0, f1) in self.screech_ev:
            n = int(dur * SR)
            tt = np.arange(n) / SR
            fr = f0 * (f1 / f0) ** (tt / dur)
            x = saw(np.cumsum(fr) / SR)
            x = sweep_filt(x, "bandpass", fr * 1.5, None, 6.0, chunk=64)
            x = drive(x * 3, 3) * 0.3 * np.minimum(tt / 0.01, 1) * np.minimum((dur - tt) / 0.05, 1)
            i = int(t * SR)
            e = min(i + n, self.L)
            out[i:e] += x[:e - i]
        return out

    def stab_lane(self):
        """Dubby minor-7th chord stabs, returned dry (stereo) - the delay is added in the mix."""
        L, root = self.L, self.st["root"]
        out = np.zeros(L, dtype=np.float32)
        cache = {}
        for (t, bar, lvl) in self.stab_ev:
            sh = -2 if bar % 4 == 3 else 0
            if sh not in cache:
                n = int(0.55 * SR)
                tt = np.arange(n) / SR
                x = np.zeros(n)
                for iv in (0, 3, 7, 10, 15):
                    f = mtof(root + 24 + sh + iv)
                    for d in (-0.007, 0.0, 0.007):
                        x += saw(f * (1 + d) * tt + self.rng.random())
                env = np.minimum(tt / 0.004, 1.0) * np.exp(-tt / 0.11)
                fc = 500 + 1700 * np.exp(-tt / 0.07)
                x = sweep_filt(x * env, "lowpass", fc, None, 2.2, chunk=64) * 0.09
                cache[sh] = x
            x = cache[sh]
            i = int(t * SR)
            e = min(i + len(x), L)
            out[i:e] += x[:e - i] * lvl
        return out

    def pad_lane(self):
        L, root = self.L, self.st["root"]
        out = np.zeros(L, dtype=np.float32)
        for (t, dur, p) in self.pad_ev:
            n = int(dur * SR)
            tt = np.arange(n) / SR
            x = np.zeros(n)
            for iv in (0, 7, 12, 19):
                f = mtof(root + 12 + iv)
                for d in (-0.009, 0.0, 0.009):
                    x += saw(f * (1 + d) * tt + self.rng.random())
            env = np.minimum(tt / (dur * 0.4), 1) * np.minimum((dur - tt) / (dur * 0.3), 1)
            fc = 250 + 350 * p + 250 * (tt / dur)
            x = sweep_filt(x * env, "lowpass", fc, None, 1.4, chunk=256) * 0.04
            i = int(t * SR)
            e = min(i + n, L)
            out[i:e] += x[:e - i]
        return out

    # -------------------------------------------------- mix
    def duck_env(self, depth, tau, strength_scale=1.0):
        L = self.L
        ln = int(tau * 6 * SR)
        xs = np.arange(ln) / SR
        shape = 1 - depth * np.exp(-xs / tau)
        duck = np.ones(L)
        for t, s in self.kicks:
            i = int(t * SR)
            if i >= L:
                continue
            e = min(i + ln, L)
            sh = 1 - (1 - shape[:e - i]) * min(1.0, s * strength_scale)
            duck[i:e] = np.minimum(duck[i:e], sh)
        return duck

    def fold(self, x):
        N = self.N
        y = x[..., :N].copy()
        tail = x[..., N:]
        k = tail.shape[-1]
        y[..., :k] += tail
        return y

    def reverb_ir(self, dur, decay, lp, seed_off=0):
        n = int(dur * SR)
        ir = filt(self.noise(n), "lowpass", lp) * np.exp(-np.arange(n) / (decay * SR))
        return ir

    def mix(self):
        N, L, STEP = self.N, self.L, self.STEP
        st = self.st
        BAR = self.BAR
        d0, d1 = int(BAR * SR * 36), int(BAR * SR * 46)
        rms = lambda b: float(np.sqrt((np.asarray(b[..., d0:d1], dtype=np.float64) ** 2).mean())) + 1e-9
        duck_fast = self.duck_env(0.55, STEP * 1.1)
        duck_rum = self.duck_env(1.0, STEP * 1.6)
        # ---- kick bus (mono, hard dominant)
        kick = self.kickbus.astype(np.float64)
        kick = drive(kick * 0.9, 1.15)
        # ---- rumble: kick body -> long reverb tail -> low-pass -> sidechain
        ir = self.reverb_ir(1.1, st["rtau"], 220)
        rum = oaconvolve(self.trig.astype(np.float64), ir)[:L]
        rum = filt(filt(rum, "lowpass", 110, 0.7), "highpass", 32, 0.7)
        rum = drive(rum / (np.abs(rum).max() + 1e-9) * 2.0, 1.6)
        # rumble envelope: silent on the kick, swells in 50 ms, then fades so the next kick stands clear
        ren = np.zeros(L)
        bl = int(60.0 / self.bpm * SR)
        xs = np.arange(bl) / SR
        shape = (1 - np.exp(-xs / 0.045)) * (0.12 + 0.88 * np.exp(-xs / (st["rtau"] * 0.8)))
        for tk, _ in self.kicks:
            i = int(tk * SR)
            if i < L:
                e = min(i + bl, L)
                ren[i:e] = shape[:e - i]
        rum = rum * ren
        # bass layer between kicks (steady low pressure keeps the floor moving)
        # ---- hats / perc / clap
        hats = self.hats.astype(np.float64)
        perc = self.perc.astype(np.float64)
        clapb = self.clapb.astype(np.float64)
        fx = self.fx.astype(np.float64)
        if st["crushperc"]:
            perc = drive(perc * 1.6, 1.8)
        # tempo-synced delay on the percussion (3 steps)
        dl = int(3 * STEP * SR)
        percd = perc.copy()
        for k in range(1, 5):
            percd += np.roll(perc[::-1], dl * k, axis=1) * (0.45 ** k) * 0.8
        # ---- tonal
        music = np.zeros((2, L))
        if st["riff"]:
            r = self.mono_synth(self.riff_ev, "riff")
            r = r * (0.7 + 0.3 * duck_fast)
            music += np.stack([r, np.roll(r, int(0.009 * SR))]) * 1.0
        if st["acid"]:
            a = self.mono_synth(self.acid_ev, "acid")
            a = a * (0.65 + 0.35 * duck_fast)
            ad = a.copy()
            for k in range(1, 4):
                ad += np.roll(a, dl * k) * (0.42 ** k)
            music += np.stack([a + ad * 0.3, np.roll(a, int(0.007 * SR)) + np.roll(ad, dl) * 0.3]) * 1.0
        if st["stab"]:
            s = self.stab_lane().astype(np.float64)
            s = s * (0.6 + 0.4 * duck_fast)
            wd = np.zeros((2, L))
            for k in range(1, 7):
                g = 0.62 ** k
                dk = filt(s, "lowpass", max(700.0, 2600 * 0.8 ** k), 0.7)
                wd[k % 2] += np.roll(dk, dl * k) * g
            music += np.stack([s * 0.9, s * 0.6]) + wd * 1.3
            rev = np.stack([oaconvolve(s + wd[0] * 0.3 + wd[1] * 0.3, self.reverb_ir(1.5, 0.5, 3500))[:L] * 0.012,
                            oaconvolve(s + wd[0] * 0.3 + wd[1] * 0.3, self.reverb_ir(1.5, 0.5, 3500))[:L] * 0.012])
            music += rev
        if self.screech_ev:
            sc = self.screeches().astype(np.float64)
            music += np.stack([sc, np.roll(sc, int(0.01 * SR))])
        pad = self.pad_lane().astype(np.float64)
        padw = np.stack([oaconvolve(pad, self.reverb_ir(2.2, 0.8, 2500))[:L] * 0.02,
                         oaconvolve(pad, self.reverb_ir(2.2, 0.8, 2500))[:L] * 0.02])
        padst = np.stack([pad, np.roll(pad, int(0.012 * SR))]) + padw

        b0, b1 = int(BAR * SR * 16), int(BAR * SR * 24)
        padst *= 0.16 / (np.sqrt((padst[:, b0:b1] ** 2).mean()) + 1e-9)
        # ---- level matching on the drop region (post duck)
        K = 0.27
        kick *= K / rms(kick)
        rum *= {"deep": 0.12, "warehouse": 0.10, "acid": 0.09, "industrial": 0.11}[self.style] / rms(rum)
        hv = {"deep": 0.095, "warehouse": 0.10, "acid": 0.095, "industrial": 0.07}[self.style]
        hats *= hv / rms(hats)
        clapb *= {"deep": 0.06, "warehouse": 0.10, "acid": 0.09, "industrial": 0.11}[self.style] / rms(clapb)
        perc_rms = rms(percd)
        percd *= ({"deep": 0.05, "warehouse": 0.06, "acid": 0.055, "industrial": 0.09}[self.style]) / perc_rms
        if rms(music) > 1e-6:
            mr = {"deep": 0.060, "warehouse": 0.080, "acid": 0.075, "industrial": 0.050}[self.style]
            tonal_in_drop = rms(music)
            music *= mr / tonal_in_drop
        fx *= 0.6 / (np.abs(fx).max() + 1e-9) if np.abs(fx).max() > 0 else 1.0

        # ---- pre-duck hats/clap/fx slightly with kick for groove
        hats *= (0.85 + 0.15 * duck_fast)
        percd *= (0.8 + 0.2 * duck_fast)
        music *= (0.85 + 0.15 * duck_fast)
        music += padst

        L2 = np.stack([kick, kick]) + np.stack([rum, rum]) + hats + percd + clapb + fx + music
        # fold the render tail onto the loop start (seamless)
        mixd = self.fold(L2)
        gate = np.ones(N)
        r = int(0.006 * SR)
        for sec in self.secs:
            if sec["kind"] == "buildup":
                s0 = int(((sec["start"] + sec["bars"]) * 16 - 4) * STEP * SR)
                s1 = int((sec["start"] + sec["bars"]) * 16 * STEP * SR)
                gate[s0:s1] = 0
                gate[s0 - r:s0] = np.linspace(1, 0, r)
        mixd = mixd * gate[None, :]
        return self.master(mixd)

    def master(self, x):
        """Circular master chain: DC/sub high-pass, mono below 150 Hz, soft clip, look-ahead limiter, loudness trim."""
        n = x.shape[1]
        out = np.empty_like(x)

        def circ(fn, sig):
            r = fn(np.concatenate([sig, sig, sig]))
            return r[n:2 * n]
        m = (x[0] + x[1]) * 0.5
        s = (x[0] - x[1]) * 0.5
        m = circ(lambda a: filt(a, "highpass", 28, 0.7), m)
        s = circ(lambda a: filt(filt(a, "highpass", 180, 0.7), "lowpass", 14000, 0.7), s)
        mid_hi = circ(lambda a: filt(a, "lowpass", 15000, 0.6), m)
        l = mid_hi + s * 1.15
        rr = mid_hi - s * 1.15
        st = np.stack([l, rr])
        ceiling = 0.89  # -1 dBFS true peak (limiter works on a 4x oversampled signal)
        drivek = 1.0

        def limit(sig, gain):
            y = np.tanh(sig * gain * 0.85) / 0.85
            up = resample_poly(y, 4, 1, axis=1)               # 4x oversampled -> true-peak limiting
            pk = np.max(np.abs(up), axis=0)
            win = int(0.0015 * SR) * 4
            env = maximum_filter1d(pk, size=2 * win + 1, mode="wrap")
            g = np.minimum(1.0, ceiling / (env + 1e-9))
            g = np.minimum(uniform_filter1d(g, size=2 * win + 1, mode="wrap"), 1.0)
            g = g.reshape(-1, 4).min(axis=1)
            return y * g[None, :]
        # trim pre-gain so the whole track lands near -9 LUFS (approx, K-weighted RMS)
        g = 1.0
        for _ in range(4):
            y = limit(st, g)
            lu = lufs_approx(y)
            g *= 10 ** ((TARGET_LUFS - lu) / 20.0)
            g = min(max(g, 0.3), 12.0)
        y = limit(st, g)
        return y.T

    def sidecar(self):
        beats = TOTAL_BARS * 4
        secs = []
        for s in self.secs:
            secs.append(dict(startBeat=s["start"] * 4, lengthBeats=s["bars"] * 4, kind=s["kind"], name=s["name"]))
        return dict(bpm=self.bpm, style=self.st["name"], beatsPerBar=4, totalBeats=beats,
                    loopSeconds=self.N / SR, sampleRate=SR, sections=secs)


TARGET_LUFS = -9.0
THEME = "bunker"
TRACKS = ["warehouse", "deep", "industrial"]
BPMS = [130, 140, 150, 160]
BASE_BPM = {"warehouse": 140, "deep": 130, "industrial": 160}   # original tempo of each track = seed of the pre-existing loop


def make_music(track, bpm, outdir=None):
    """Render one Bunker loop to <outdir>/<track>_<bpm>.ogg + .json."""
    from musicio import write_loop
    tr = Track(bpm, track, seed=1000 + BASE_BPM[track] + (0 if bpm == BASE_BPM[track] else bpm))
    tr.build()
    st = tr.mix()
    sc = tr.sidecar()
    sc["track"], sc["theme"] = track, THEME
    write_loop(outdir or os.path.join(OUT, "Music", "Bunker"), f"{track}_{bpm}", st, sc)
    print(f"bunker/{track}_{bpm}: {tr.N / SR:.1f}s, peak {np.max(np.abs(st)):.3f}, rms {np.sqrt((st ** 2).mean()):.3f}, "
          f"LUFS~{lufs_approx(st.T):.1f}", flush=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--sfx-only", action="store_true")
    ap.add_argument("--music-only", action="store_true")
    ap.add_argument("--track", default="")
    ap.add_argument("--bpm", type=int, default=0)
    a = ap.parse_args()
    if not a.music_only:
        make_sfx.main(os.path.join(OUT, "Sfx"))
    if not a.sfx_only:
        for t in ([a.track] if a.track else TRACKS):
            for b in ([a.bpm] if a.bpm else BPMS):
                make_music(t, b)

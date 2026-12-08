"""Offline port of the web game's WebAudio SFX (window.SFX in reference/After_Hour.html) to WAV files.
Same tone()/noise() recipes; a Recorder mixes them into a mono buffer which is normalised and written."""
import os
import numpy as np
from scipy.io import wavfile
from dsp import SR, osc, exp_env, sweep_filt, fade_edges

RNG = np.random.default_rng(909)


class Rec:
    def __init__(self):
        self.parts = []

    def tone(self, f, f2=None, d=0.15, a=0.003, vol=0.2, type="square", at=0.0, sweep=None,
             lp=None, lp2=None, q=1.0, vib=None, vib_amt=None):
        n = int((a + d + 0.05) * SR)
        t = np.arange(n) / SR
        f2 = f if f2 is None else f2
        sw = sweep or (a + d)
        fr = f * (max(f2, 1.0) / f) ** np.minimum(t / sw, 1.0)
        if vib:
            fr = fr + np.sin(2 * np.pi * vib * t) * (vib_amt if vib_amt else f * 0.05)
        ph = np.cumsum(fr) / SR
        x = osc(type, ph)
        if lp:
            x = sweep_filt(x, "lowpass", lp, lp2 or lp, q, sweep=a + d)
        x = x * exp_env(n, a, d, vol)
        self.parts.append((at, x))

    def noise(self, d=0.1, a=0.002, vol=0.2, type="bandpass", f=2000, f2=None, q=1.0, at=0.0, sweep=None):
        n = int((a + d + 0.05) * SR)
        x = RNG.uniform(-1, 1, n)
        x = sweep_filt(x, type, f, f2 or f, q, sweep=sweep or (a + d))
        x = x * exp_env(n, a, d, vol)
        self.parts.append((at, x))

    def render(self, peak=0.85, gain=None):
        end = max(int(at * SR) + len(x) for at, x in self.parts)
        buf = np.zeros(end)
        for at, x in self.parts:
            i = int(at * SR)
            buf[i:i + len(x)] += x
        # the web master chain has a compressor; here soft-limit then normalise to a common loudness
        buf = np.tanh(buf * 1.6) / 1.6 if gain is None else buf * gain
        m = np.max(np.abs(buf)) or 1.0
        buf = buf / m * peak
        return fade_edges(buf, 2.0)


def R():
    return float(RNG.random())


def scratch(r):
    pts = [2600, 500, 2200, 700, 3000, 400]
    n = int(0.45 * SR)
    t = np.arange(n) / SR
    fc = np.interp(t, [0] + [0.06 * (i + 1) for i in range(6)], [500] + pts)
    x = sweep_filt(RNG.uniform(-1, 1, n), "bandpass", fc, None, 4.0) * exp_env(n, 0.01, 0.38, 0.4)
    fo = np.interp(t, [0] + [0.06 * (i + 1) for i in range(6)], [150] + [p / 5 for p in pts])
    s = osc("sawtooth", np.cumsum(fo) / SR)
    s = sweep_filt(s, "lowpass", 1500, 1500) * exp_env(n, 0.01, 0.38, 0.08)
    r.parts.append((0, x + s))


def build():
    S = {}

    def mk(name, fn, **kw):
        r = Rec()
        fn(r)
        S[name] = r.render(**kw)

    mk("pistol", lambda r: (r.tone(1400, 180, d=.09, vol=.25), r.noise(type="highpass", f=3000, d=.03, vol=.25)))
    mk("katana", lambda r: (r.noise(f=500, f2=3500, q=2, a=.08, d=.06, vol=.55, sweep=.12),
                            r.noise(f=3500, f2=700, q=2, a=.005, d=.18, vol=.45, at=.12),
                            r.tone(2350, d=.2, vol=.025, type="triangle", at=.1)))

    def waveshot(r):
        r.tone(220, 110, a=.02, d=.85, vol=.15, type="sawtooth", lp=4000, lp2=250, q=6, sweep=.5)
        r.tone(224, 112, a=.02, d=.85, vol=.15, type="sawtooth", lp=4000, lp2=250, q=6, sweep=.5)
        r.tone(65, 45, a=.04, d=.9, vol=.75, type="sine", sweep=.5)
        r.noise(f=3000, f2=500, q=3, a=.01, d=.65, vol=.22)
        r.tone(1320, 660, d=.6, vol=.04, type="sine", vib=20, vib_amt=40, sweep=.4)
    mk("waveshot", waveshot)
    mk("dash", lambda r: r.noise(f=2800, f2=350, q=1.5, a=.04, d=.22, vol=.55, sweep=.24))
    mk("ultready", lambda r: (r.tone(330, d=.15, vol=.1, type="triangle", lp=1500),
                              r.tone(440, d=.3, vol=.1, type="triangle", lp=1500, at=.1)))

    def ult(r):
        r.noise(type="lowpass", f=300, f2=4000, a=.1, d=.01, vol=.3, sweep=.1)
        r.tone(110, 40, d=1, vol=.14, type="sawtooth", lp=5000, lp2=150, at=.1)
        r.tone(113.5, 41, d=1, vol=.14, type="sawtooth", lp=5000, lp2=150, at=.1)
        r.tone(70, 30, d=1, vol=.8, type="sine", at=.1)
        r.noise(f=1500, f2=250, q=6, d=.8, vol=.2, at=.1)
    mk("ult", ult)

    def shatter(r):
        r.tone(180, 80, d=.08, vol=.5, type="sine")
        r.noise(type="highpass", f=2000, d=.25, vol=.55)
        for _ in range(20):
            r.tone(2500 + R() * 6000, d=.03 + R() * .15, vol=.05, type="triangle" if R() < .5 else "sine", at=R() * .5)
        for _ in range(10):
            r.noise(f=4000 + R() * 4000, q=6, d=.02, vol=.2, at=.03 + R() * .45)
    mk("shatter", shatter)

    mk("whirl", lambda r: (r.noise(f=600, f2=4500, q=3, a=.12, d=.3, vol=.4, sweep=.2),
                           r.noise(f=4500, f2=800, q=3, a=.02, d=.2, vol=.3, at=.22),
                           r.tone(1900, d=.45, vol=.05, type="triangle", at=.1, vib=12, vib_amt=40)))
    mk("hit", lambda r: (r.tone(240, 70, d=.07, vol=.2), r.noise(type="lowpass", f=1200, d=.05, vol=.3)))
    mk("crit", lambda r: (r.tone(300, 80, d=.08, vol=.22), r.noise(type="lowpass", f=1500, d=.06, vol=.3),
                          r.tone(1760, 2200, d=.15, vol=.12, type="triangle", at=.02)))
    mk("bosshit", lambda r: (r.tone(140, 50, d=.1, vol=.25), r.noise(type="lowpass", f=900, d=.08, vol=.35),
                             r.tone(620, 400, d=.08, vol=.06, type="triangle")))
    mk("dust", lambda r: (r.noise(type="lowpass", f=4000, f2=250, a=.01, d=.6, vol=.35),
                          r.noise(type="highpass", f=6000, a=.05, d=.35, vol=.08),
                          r.tone(330, 70, d=.35, vol=.15, type="sine")))
    mk("hurt", lambda r: (r.tone(200, 60, d=.22, vol=.25, type="sawtooth", lp=1200),
                          r.noise(type="lowpass", f=2000, d=.1, vol=.3), r.tone(90, d=.15, vol=.12, at=.03)))
    mk("switch", lambda r: (r.noise(type="highpass", f=3000, d=.025, vol=.25), r.tone(1300, d=.025, vol=.08),
                            r.tone(850, d=.04, vol=.08, at=.06), r.noise(type="highpass", f=2500, d=.03, vol=.2, at=.06)))
    mk("pfand", lambda r: (r.tone(988, d=.06, vol=.1), r.tone(1319, d=.14, vol=.1, at=.06)))
    mk("buy", lambda r: (r.noise(type="highpass", f=4000, d=.06, vol=.2), r.tone(2093, d=.25, vol=.14, type="triangle", at=.05),
                         r.tone(2637, d=.35, vol=.12, type="triangle", at=.1), r.tone(1319, d=.1, vol=.06, at=.1)))

    def reroll(r):
        for i, f in enumerate([400, 520, 640, 820]):
            r.tone(f, d=.035, vol=.08, at=i * .035)
            r.noise(type="highpass", f=5000, d=.015, vol=.08, at=i * .035)
    mk("reroll", reroll)
    mk("nomoney", lambda r: (r.tone(160, d=.1, vol=.12), r.tone(115, d=.16, vol=.12, at=.12)))
    mk("throw", lambda r: r.noise(f=500, f2=1500, q=4, a=.03, d=.15, vol=.25))
    mk("wavestart", lambda r: (r.tone(440, 880, a=.05, d=.5, vol=.1, type="sawtooth", lp=2000, sweep=.5),
                               r.tone(150, 40, d=.25, vol=.6, type="sine", at=.5)))

    def waveclear(r):
        for i, f in enumerate([392, 523, 659, 784]):
            r.tone(f, d=.1, vol=.1, at=i * .09)
        for f in [523, 659, 784]:
            r.tone(f, d=.5, vol=.1, type="triangle", at=.36)
    mk("waveclear", waveclear)

    def coffin(r):
        r.tone(75, 60, a=.05, d=.9, vol=.2, type="sawtooth", lp=500, vib=9, vib_amt=12)
        r.noise(f=300, q=6, a=.1, d=.8, vol=.15)
        r.tone(90, 35, d=.35, vol=.6, type="sine", at=1)
        r.noise(type="lowpass", f=800, d=.25, vol=.3, at=1)
    mk("coffin", coffin)
    mk("disc", lambda r: (r.tone(300, 900, a=.01, d=.12, vol=.1, type="sawtooth", lp=2500, sweep=.12),
                          r.noise(f=1200, q=5, a=.05, d=.35, vol=.18)))

    def bass(r):
        r.tone(400, 60, d=.3, vol=.08, type="sawtooth", lp=1500, sweep=.3)
        r.tone(85, 30, a=.01, d=1.1, vol=1, type="sine", at=.3, sweep=1)
        r.tone(42, d=.6, vol=.15, lp=200, at=.3)
        r.noise(type="lowpass", f=600, f2=80, d=.7, vol=.35, at=.3)
    mk("bass", bass)

    r = Rec(); scratch(r); S["scratch"] = r.render()
    mk("crowd", lambda r: (r.noise(f=900, q=.8, a=.25, d=.6, vol=.25),
                           r.tone(1800, 2600, a=.02, d=.25, vol=.12, type="sine", sweep=.15),
                           r.tone(2600, 1800, d=.25, vol=.12, type="sine", at=.3, sweep=.2)))

    def phase2(r):
        r.noise(type="lowpass", f=200, f2=3000, a=.6, d=.1, vol=.3, sweep=.6)
        for f in [110, 131, 156]:
            r.tone(f, f * .5, a=.02, d=.9, vol=.08, type="sawtooth", lp=1200, at=.6)
        r.tone(70, 35, d=.6, vol=.7, type="sine", at=.6)
    mk("phase2", phase2)
    mk("flee", lambda r: (r.noise(f=1500, f2=400, q=2, a=.02, d=.25, vol=.25), r.tone(110, 40, d=.4, vol=.8, type="sine", at=.3),
                          r.noise(type="lowpass", f=1200, f2=200, d=.35, vol=.4, at=.3)))

    def petrify(r):
        for i in range(22):
            r.noise(f=800 + R() * 3000, q=3, d=.03, vol=.25, at=i * .045 + R() * .02)
        r.tone(60, 35, a=.1, d=1.2, vol=.18, type="sawtooth", lp=300)
        r.tone(90, 30, d=.6, vol=.8, type="sine", at=1.05)
        r.noise(type="lowpass", f=1500, f2=150, d=.5, vol=.35, at=1.05)
    mk("petrify", petrify)
    mk("second", lambda r: (r.tone(523, 1047, d=.4, vol=.15, type="triangle", sweep=.3),
                            r.tone(1568, d=.6, vol=.08, type="sine", at=.25, vib=6),
                            r.noise(type="highpass", f=6000, a=.1, d=.5, vol=.06)))
    mk("gameover", lambda r: (r.tone(440, 55, a=.01, d=1.4, vol=.14, lp=2000, vib=6, vib_amt=15, sweep=1.3),
                              r.tone(110, 40, d=1, vol=.4, type="sine", at=.3)))

    def win(r):
        for i, f in enumerate([523, 659, 784, 1047]):
            r.tone(f, d=.12, vol=.1, at=i * .12)
        for f in [523, 659, 784, 1047]:
            r.tone(f, d=.9, vol=.1, type="triangle", at=.5)
        r.tone(1568, d=.8, vol=.04, at=.5, vib=6)
    mk("win", win)
    mk("ui", lambda r: (r.tone(1500, d=.02, vol=.06), r.noise(type="highpass", f=6000, d=.01, vol=.08)))

    # ---- sounds the web game does not have (new for the port) ----
    mk("levelup", lambda r: ([r.tone(f, d=.12, vol=.1, type="triangle", at=i * .07) for i, f in enumerate([523, 659, 784, 1047, 1319])],
                             r.tone(1568, d=.5, vol=.06, type="sine", at=.35, vib=6)))
    mk("partner_shot", lambda r: (r.tone(900, 220, d=.07, vol=.16, type="triangle"), r.noise(type="highpass", f=4000, d=.025, vol=.15)))
    mk("partner_down", lambda r: (r.tone(500, 90, d=.35, vol=.15, type="sawtooth", lp=1500, lp2=200), r.tone(80, 40, d=.3, vol=.4, type="sine", at=.05)))
    mk("partner_respawn", lambda r: ([r.tone(f, d=.1, vol=.1, type="triangle", at=i * .06) for i, f in enumerate([392, 523, 659])],
                                     r.noise(type="highpass", f=5000, a=.1, d=.3, vol=.05, at=.1)))
    mk("elite_spawn", lambda r: (r.noise(type="lowpass", f=200, f2=2500, a=.35, d=.05, vol=.3, sweep=.35),
                                 r.tone(110, 55, d=.5, vol=.2, type="sawtooth", lp=800, at=.35),
                                 r.tone(55, 35, d=.5, vol=.7, type="sine", at=.35)))
    mk("shield_break", lambda r: (r.tone(1200, 300, d=.1, vol=.2, type="triangle"), r.noise(type="highpass", f=2500, d=.2, vol=.4),
                                  [r.tone(2500 + R() * 4000, d=.05 + R() * .08, vol=.05, type="sine", at=R() * .15) for _ in range(8)]))
    mk("split", lambda r: (r.tone(200, 500, d=.12, vol=.18, type="square", lp=1800, sweep=.1), r.tone(500, 200, d=.12, vol=.14, type="square", lp=1800, at=.08),
                           r.noise(f=1800, f2=900, q=3, d=.1, vol=.15)))
    mk("pickup_xp", lambda r: (r.tone(1319, 1760, d=.08, vol=.08, type="sine", sweep=.05), r.tone(1760, d=.1, vol=.06, type="sine", at=.05)))
    mk("chest_open", lambda r: (r.noise(f=400, f2=900, q=2, a=.05, d=.25, vol=.2), r.tone(300, 150, d=.15, vol=.15, type="sawtooth", lp=700),
                                [r.tone(f, d=.25, vol=.09, type="triangle", at=.2 + i * .07) for i, f in enumerate([784, 988, 1319])]))
    mk("ui_hover", lambda r: (r.tone(2000, d=.012, vol=.035), r.noise(type="highpass", f=7000, d=.008, vol=.04)))
    return S


def main(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    S = build()
    for name, x in S.items():
        wavfile.write(os.path.join(out_dir, name + ".wav"), SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
    print(f"SFX: wrote {len(S)} files to {out_dir}")
    return list(S)

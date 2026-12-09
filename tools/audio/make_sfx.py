"""The few Unity-only sound effects (no counterpart in the web game): partner_*, elite_spawn, shield_break, split, pickup_xp, ui_hover.
Philipp's own sounds are not made here any more: they are rendered from his Web-Audio code (tools/original/audio/render_sfx.py) into
Assets/_Project/Audio/Original/Sfx. Same tone()/noise() recipes as his SFX; a Recorder mixes them into a mono buffer that is
normalised (peak 0.85) and written; the in-game level comes from SfxMap.Gain."""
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


def build():
    S = {}

    def mk(name, fn, **kw):
        r = Rec()
        fn(r)
        S[name] = r.render(**kw)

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
    mk("ui_hover", lambda r: (r.tone(2000, d=.012, vol=.035), r.noise(type="highpass", f=7000, d=.008, vol=.04)))
    return S


    return S


def main(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    S = build()
    for name, x in S.items():
        wavfile.write(os.path.join(out_dir, name + ".wav"), SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
    print(f"SFX: wrote {len(S)} files to {out_dir}")
    return list(S)

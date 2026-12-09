"""Small numpy DSP toolkit shared by the music and SFX generators (RBJ biquads, swept filters, shapers)."""
import numpy as np
from scipy.signal import lfilter

SR = 44100


def mtof(m):
    return 440.0 * 2.0 ** ((np.asarray(m, dtype=np.float64) - 69.0) / 12.0)


def biquad_coefs(kind, f, q):
    f = float(np.clip(f, 20.0, SR * 0.45))
    q = max(float(q), 0.05)
    w0 = 2 * np.pi * f / SR
    cw, sw = np.cos(w0), np.sin(w0)
    al = sw / (2 * q)
    if kind == "lowpass":
        b = [(1 - cw) / 2, 1 - cw, (1 - cw) / 2]
    elif kind == "highpass":
        b = [(1 + cw) / 2, -(1 + cw), (1 + cw) / 2]
    else:  # bandpass (constant 0 dB peak)
        b = [al, 0.0, -al]
    a = [1 + al, -2 * cw, 1 - al]
    return np.array(b) / a[0], np.array([1.0, a[1] / a[0], a[2] / a[0]])


def filt(x, kind, f, q=0.707):
    b, a = biquad_coefs(kind, f, q)
    return lfilter(b, a, x)


def sweep_filt(x, kind, f0, f1, q=0.707, sweep=None, chunk=48):
    """Biquad whose cutoff glides exponentially f0->f1 over `sweep` seconds, then holds f1.
    f0 / f1 may also be arrays (per-sample cutoff) when f1 is None."""
    n = len(x)
    if n == 0:
        return x
    if f1 is None:
        fc = np.asarray(f0, dtype=np.float64)
    else:
        sw = max(int((sweep if sweep else n / SR) * SR), 1)
        tt = np.minimum(np.arange(n) / sw, 1.0)
        fc = f0 * (max(f1, 1.0) / f0) ** tt
    out = np.empty(n)
    zi = np.zeros(2)
    for s in range(0, n, chunk):
        e = min(s + chunk, n)
        b, a = biquad_coefs(kind, fc[s:e].mean(), q)
        out[s:e], zi = lfilter(b, a, x[s:e], zi=zi)
    return out


def drive(x, k):
    return np.tanh(x * k) / np.tanh(k)


def saw(phase):
    return 2.0 * (phase - np.floor(phase + 0.5))


def square(phase):
    return np.where((phase % 1.0) < 0.5, 1.0, -1.0)


def tri(phase):
    return 2.0 * np.abs(saw(phase)) - 1.0


def osc(kind, phase):
    if kind == "sine":
        return np.sin(2 * np.pi * phase)
    if kind == "sawtooth":
        return saw(phase)
    if kind == "triangle":
        return tri(phase)
    return square(phase)


def exp_env(n, attack, decay, vol):
    """Web-audio style: 0.0001 -> vol (exp, attack s) -> 0.0001 (exp, decay s)."""
    a = max(int(attack * SR), 1)
    d = max(int(decay * SR), 1)
    t = np.arange(n)
    env = np.zeros(n)
    m = t < a
    env[m] = 1e-4 * (vol / 1e-4) ** (t[m] / a)
    m2 = (t >= a) & (t < a + d)
    env[m2] = vol * (1e-4 / vol) ** ((t[m2] - a) / d)
    return env


def crush(x, bits):
    q = 2.0 ** (bits - 1)
    return np.round(x * q) / q


def fade_edges(x, ms=3.0):
    n = int(ms * SR / 1000)
    if len(x) > 2 * n and n > 0:
        r = np.linspace(0, 1, n)
        x[:n] *= r
        x[-n:] *= r[::-1]
    return x


def lufs_approx(y):
    """BS.1770-style K-weighted loudness (high shelf +4 dB @ 1.68 kHz, 38 Hz high-pass Q 0.5), ungated.
    y has shape (channels, samples); returns approximate LUFS."""
    A = 10 ** (4.0 / 40)
    w0 = 2 * np.pi * 1681.0 / SR
    cw, sw = np.cos(w0), np.sin(w0)
    al = sw / 2 * np.sqrt(2)
    b = np.array([A * ((A + 1) + (A - 1) * cw + 2 * np.sqrt(A) * al), -2 * A * ((A - 1) + (A + 1) * cw),
                  A * ((A + 1) + (A - 1) * cw - 2 * np.sqrt(A) * al)])
    a = np.array([(A + 1) - (A - 1) * cw + 2 * np.sqrt(A) * al, 2 * ((A - 1) - (A + 1) * cw),
                  (A + 1) - (A - 1) * cw - 2 * np.sqrt(A) * al])
    b, a = b / a[0], a / a[0]
    tot = 0.0
    for c in range(y.shape[0]):
        z = filt(lfilter(b, a, y[c]), "highpass", 38.13, 0.5)
        tot += float((z ** 2).mean())
    return -0.691 + 10 * np.log10(tot + 1e-12)

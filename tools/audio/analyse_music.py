"""Objective checks for the club music loops (we cannot listen). Run from the repo root:
    uv run --with numpy --with scipy python tools/audio/analyse_music.py [--old DIR] [bpm ...]

Per file prints: peak / RMS / approx LUFS / DC, loop-seam jump, per-section kick detection
(40-100 Hz onset on every quarter note), per-section band energy split (sub/low/mid/high) and the share of
harmonic ("tonal") energy in the 250-4000 Hz band (median-filter HPSS) which is high for melodic trance and low
for percussive techno. With --old DIR the same report is printed for the previous WAVs for comparison."""
import json
import os
import sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from dsp import lufs_approx as _lufs  # noqa: E402
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, stft, lfilter
from scipy.ndimage import median_filter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
MUS = os.path.join(ROOT, "Assets", "_Project", "Audio", "Music")
BANDS = [("sub 20-60", 20, 60), ("low 60-250", 60, 250), ("mid 250-2k", 250, 2000), ("high 2k+", 2000, 20000)]


def bp(x, lo, hi, sr):
    sos = butter(4, [lo, hi], btype="band", fs=sr, output="sos")
    return sosfilt(sos, x)


def analyse(path, bpm, sidecar):
    sr, d = wavfile.read(path)
    y = d.astype(np.float64) / 32768.0
    mono = y.mean(axis=1)
    print(f"--- {os.path.basename(path)}  sr={sr} ch={y.shape[1]} len={len(y) / sr:.2f}s")
    pk = np.abs(y).max()
    print(f"  peak {20 * np.log10(pk):.2f} dBFS  rms {20 * np.log10(np.sqrt((y ** 2).mean())):.2f} dBFS  "
          f"LUFS~{_lufs(y.T):.1f}  DC {mono.mean():+.5f}")
    wrap = np.concatenate([y[-2000:], y[:2000]], axis=0)
    stp = np.abs(np.diff(wrap, axis=0)).max(axis=1)
    seam = stp[1999]
    ctx = np.sort(np.abs(np.diff(y, axis=0)).max(axis=1))
    print(f"  loop seam step {seam:.4f}  (file 99.9th pct step {ctx[int(len(ctx) * .999)]:.4f}, max {ctx[-1]:.4f}; "
          f"seam/local-max-step {seam / (np.delete(stp, 1999).max() + 1e-9):.2f})")
    from scipy.signal import resample_poly
    tp = np.abs(resample_poly(y, 4, 1, axis=0)).max()
    print(f"  true peak (4x oversampled) {20 * np.log10(tp):.2f} dBTP")
    # low band onsets (40-100 Hz), 5 ms RMS
    low = bp(mono, 40, 100, sr)
    hop = int(0.005 * sr)
    nfr = len(low) // hop
    env = np.sqrt((low[:nfr * hop].reshape(nfr, hop) ** 2).mean(axis=1))
    beat = 60.0 / bpm
    secs = sidecar["sections"]
    # reference kick energy: median of peaks over drop beats
    peaks, pres = [], []
    nbeats = sidecar["totalBeats"]
    for b in range(nbeats):
        t = b * beat
        i = int(round(t * sr / hop))
        a, e = max(i, 0), min(i + 30, nfr)
        peaks.append(env[a:e].max())
        pre = env[max(i - 8, 0):max(i - 2, 1)]
        pres.append(pre.mean() if len(pre) else 0.0)
    peaks, pres = np.array(peaks), np.array(pres)
    drop = [s for s in secs if s["kind"] == "drop"][0]
    ref = np.median(peaks[drop["startBeat"]:drop["startBeat"] + drop["lengthBeats"]])
    print(f"  kick (40-100 Hz) per section: % of quarter notes with a low-band hit (>=40% of drop median AND >=2x the level 10-40 ms before), "
          f"mean hit level rel. to drop, median onset ratio peak/pre")
    for s in secs:
        sl = slice(s["startBeat"], s["startBeat"] + s["lengthBeats"])
        hit = (peaks[sl] >= 0.4 * ref) & (peaks[sl] >= 2.0 * pres[sl])
        ons = np.median(peaks[sl] / (pres[sl] + 1e-6))
        print(f"    {s['kind']:9s} {s['name']:9s} beats {s['startBeat']:3d}-{s['startBeat'] + s['lengthBeats']:3d}: "
              f"{100 * hit.mean():5.1f}% hits, level {peaks[sl].mean() / ref:4.2f}, onset {ons:5.1f}")
    # band energies + harmonic share per section
    f, t, Z = stft(mono, fs=sr, nperseg=2048, noverlap=1536, boundary=None, padded=False)
    S = np.abs(Z)
    print("  band energy split (% of section energy) and harmonic share of 250-4000 Hz energy:")
    mid_sel = (f >= 250) & (f <= 4000)
    for s in secs:
        t0, t1 = s["startBeat"] * beat, (s["startBeat"] + s["lengthBeats"]) * beat
        sel = (t >= t0) & (t < t1)
        P = S[:, sel] ** 2
        tot = P.sum()
        parts = []
        for nm, lo, hi in BANDS:
            m = (f >= lo) & (f < hi)
            parts.append(f"{nm} {100 * P[m].sum() / tot:4.1f}")
        M = S[mid_sel][:, sel]
        H = median_filter(M, size=(1, 17))
        Pc = median_filter(M, size=(17, 1))
        hr = (H ** 2).sum() / ((H ** 2).sum() + (Pc ** 2).sum())
        sec_rms = np.sqrt((mono[int(t0 * sr):int(t1 * sr)] ** 2).mean())
        print(f"    {s['kind']:9s} rms {20 * np.log10(sec_rms + 1e-9):6.1f} dB | " + " | ".join(parts) + f" | harmonic-mid {hr:.2f}")
    # whole-track kick share and tonal mid
    P = S ** 2
    kick_share = P[(f >= 40) & (f < 100)].sum() / P.sum()
    mid_share = P[(f >= 250) & (f < 2000)].sum() / P.sum()
    print(f"  whole track: 40-100 Hz share {100 * kick_share:.1f}%   250-2k share {100 * mid_share:.1f}%")


def main():
    args = sys.argv[1:]
    d = MUS
    if args and args[0] == "--old":
        d = args[1]
        args = args[2:]
    bpms = [int(a) for a in args] or [130, 140, 150, 160]
    for b in bpms:
        sc = json.load(open(os.path.join(MUS, f"club_{b}.json")))
        analyse(os.path.join(d, f"club_{b}.wav"), b, sc)


if __name__ == "__main__":
    main()

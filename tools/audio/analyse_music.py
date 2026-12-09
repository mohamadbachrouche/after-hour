"""Objective checks for the club music loops (we cannot listen). Run from the repo root:
    uv run --with numpy --with scipy --with soundfile python tools/audio/analyse_music.py            # compact table of all 24 OGGs
    uv run --with numpy --with scipy --with soundfile python tools/audio/analyse_music.py --detail bunker/deep_130 [...]
    uv run --with numpy --with scipy --with soundfile python tools/audio/analyse_music.py --compare OLD.wav neon/trance_140
Compact table: kick-on-every-beat % in groove/drop and in the breakdown, RMS/peak/LUFS~, seam step, duration check
(272 beats at the BPM). --detail prints the old per-section report. WAV and OGG are both readable.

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


def load(path):
    if path.endswith(".wav"):
        sr, d = wavfile.read(path)
        return sr, d.astype(np.float64) / 32768.0
    import soundfile as sf
    d, sr = sf.read(path, dtype="float64")
    return sr, d


def kick_stats(mono, sr, bpm, sidecar):
    """Per section kind: % of quarter notes with a 40-100 Hz hit (same detector as the detail report)."""
    low = bp(mono, 40, 100, sr)
    hop = int(0.005 * sr)
    nfr = len(low) // hop
    env = np.sqrt((low[:nfr * hop].reshape(nfr, hop) ** 2).mean(axis=1))
    beat = 60.0 / bpm
    peaks, pres = [], []
    for b in range(sidecar["totalBeats"]):
        i = int(round(b * beat * sr / hop))
        peaks.append(env[max(i, 0):min(i + 30, nfr)].max())
        pre = env[max(i - 8, 0):max(i - 2, 1)]
        pres.append(pre.mean() if len(pre) else 0.0)
    peaks, pres = np.array(peaks), np.array(pres)
    drop = [s for s in sidecar["sections"] if s["kind"] == "drop"][0]
    ref = np.median(peaks[drop["startBeat"]:drop["startBeat"] + drop["lengthBeats"]])
    out = {}
    for s in sidecar["sections"]:
        sl = slice(s["startBeat"], s["startBeat"] + s["lengthBeats"])
        hit = ((peaks[sl] >= 0.4 * ref) & (peaks[sl] >= 2.0 * pres[sl])).mean() * 100
        out.setdefault(s["kind"], []).append(hit)
    return {k: float(np.mean(v)) for k, v in out.items()}


def row(theme, track, bpm):
    sc = json.load(open(os.path.join(MUS, theme.capitalize(), f"{track}_{bpm}.json")))
    path = os.path.join(MUS, theme.capitalize(), f"{track}_{bpm}.ogg")
    sr, y = load(path)
    mono = y.mean(axis=1)
    ks = kick_stats(mono, sr, bpm, sc)
    wrap = np.concatenate([y[-2000:], y[:2000]], axis=0)
    stp = np.abs(np.diff(wrap, axis=0)).max(axis=1)
    seam = stp[1999]
    local = np.delete(stp, 1999).max() + 1e-9
    dur_ok = abs(len(y) / sr - 272 * 60.0 / bpm) < 0.01 and sc["totalBeats"] == 272 and abs(sc["loopSeconds"] - len(y) / sr) < 0.01
    size = os.path.getsize(path) / 1e6
    return (f"{theme[0]}/{track:10s} {bpm}  {ks.get('normal', 0):5.0f} {ks.get('drop', 0):5.0f} {ks.get('breakdown', 0):5.0f}  "
            f"{20 * np.log10(np.sqrt((y ** 2).mean())):6.1f} {20 * np.log10(np.abs(y).max()):6.1f} {_lufs(y.T):6.1f}  "
            f"{seam:.4f} {seam / local:4.2f}  {len(y) / sr:6.1f} {'ok' if dur_ok else 'BAD'}  {size:4.2f}"), size


def table():
    print("theme/track    bpm  grv%  drp%  brk%   rms   peak   LUFS~  seam  s/loc  dur(s)       MB")
    tot = 0.0
    for theme, tracks in (("bunker", ["warehouse", "deep", "industrial"]), ("neon", ["hardhouse", "trance", "acid"])):
        for t in tracks:
            for b in (130, 140, 150, 160):
                r, sz = row(theme, t, b)
                tot += sz
                print(r)
    print(f"total {tot:.1f} MB")


def compare(old_wav, spec):
    theme, name = spec.split("/")
    track, bpm = name.rsplit("_", 1)
    sr, a = load(old_wav)
    _, b = load(os.path.join(MUS, theme.capitalize(), name + ".ogg"))
    n = min(len(a), len(b))
    a, b = a[:n].mean(axis=1), b[:n].mean(axis=1)
    c = float(np.corrcoef(a, b)[0, 1])
    print(f"{spec} vs {os.path.basename(old_wav)}: len {len(a)} samples, correlation {c:.4f}, "
          f"rms old {np.sqrt((a ** 2).mean()):.4f} new {np.sqrt((b ** 2).mean()):.4f}")


def analyse(path, bpm, sidecar):
    sr, y = load(path)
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
    if args and args[0] == "--compare":
        compare(args[1], args[2])
        return
    if args and args[0] == "--detail":
        for spec in args[1:]:
            theme, name = spec.split("/")
            track, bpm = name.rsplit("_", 1)
            d = os.path.join(MUS, theme.capitalize())
            analyse(os.path.join(d, name + ".ogg"), int(bpm), json.load(open(os.path.join(d, name + ".json"))))
        return
    table()


if __name__ == "__main__":
    main()

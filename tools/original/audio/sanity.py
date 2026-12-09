"""Sanity checks for the rendered original audio; writes tools/original/audio/sanity_report.json and prints a summary.

1. every file non-silent (RMS > 1e-4)
2. music loop point: sample jump between last and first sample vs typical sample step, and 10 ms RMS of last vs first
3. beat grid: kick onsets (low-passed envelope derivative) in groove/normal parts vs i*beatSec from the JSON
Usage: uv run --with numpy --with soundfile --with scipy python tools/original/audio/sanity.py
"""
import json
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt
from common import REPO

A = REPO / "Assets/_Project/Audio/Original"


def main():
    rep = dict(silent=[], music={}, sfxCount=0)
    for p in sorted(A.rglob("*.ogg")):
        x, sr = sf.read(str(p), dtype="float32", always_2d=True)
        rms = float(np.sqrt((x ** 2).mean()))
        if rms <= 1e-4: rep["silent"].append(p.name)
        if "Sfx" in str(p): rep["sfxCount"] += 1
    for js in sorted(p for p in (A / "Music").glob("*_*.json") if not p.name.startswith("_")):
        m = json.loads(js.read_text())
        x, sr = sf.read(str(js.with_suffix(".ogg")), dtype="float32", always_2d=True)
        n10 = int(0.01 * sr)
        jump = float(np.abs(x[0] - x[-1]).max())
        step99 = float(np.percentile(np.abs(np.diff(x, axis=0)), 99.9))
        # reference: biggest sample step within 5 ms after each ordinary downbeat inside the file
        dd = np.abs(np.diff(x, axis=0)).max(1)
        bars = [dd[int(b * m["barSec"] * sr):int(b * m["barSec"] * sr) + int(0.005 * sr)].max() for b in range(1, m["totalBars"])]
        downbeat_step = float(np.median(bars))
        wrap_step = float(np.abs(x[0] - x[-1]).max())
        step_med = float(np.median(np.abs(np.diff(x, axis=0))))
        first_rms = float(np.sqrt((x[:n10] ** 2).mean())); last_rms = float(np.sqrt((x[-n10:] ** 2).mean()))
        # beat grid
        mono = x.mean(1)
        sm = int(0.001 * sr)                       # wideband 1 ms envelope: the kick click/attack is a sharp rise
        env = np.convolve(np.abs(mono), np.ones(sm) / sm, mode="same")
        d = np.maximum(0, np.diff(env, prepend=0))
        offs = {}
        for kind in ("normal", "drop"):
            o = []
            for i, b in enumerate(m["beats"]):
                if b["kind"] != kind or b["silent"]: continue
                t = i * m["beatSec"]
                a, z = int((t - 0.025) * sr), int((t + 0.07) * sr)
                if a < 0 or z > len(d): continue
                seg = d[a:z]
                if seg.max() < 1e-4: continue
                o.append((a + int(np.argmax(seg))) / sr - t)
            o = np.array(o)
            offs[kind] = dict(n=int(len(o)), medianMs=float(np.median(o) * 1000) if len(o) else None,
                              p10Ms=float(np.percentile(o, 10) * 1000) if len(o) else None, p90Ms=float(np.percentile(o, 90) * 1000) if len(o) else None)
        rep["music"][js.stem] = dict(
            lengthSec=len(x) / sr, loopJump=jump, typicalStep99_9=step99, medianStep=step_med,
            loopWrapStep=wrap_step, medianDownbeatStep=downbeat_step, loopClick=bool(wrap_step > 1.5 * max(bars)), firstRms10ms=first_rms, lastRms10ms=last_rms,
            lengthMatchesJson=abs(len(x) - m["lengthSamples"]) <= 1, kickOffset=offs)
    (REPO / "tools/original/audio/sanity_report.json").write_text(json.dumps(rep, indent=1))
    print(json.dumps(rep, indent=1))


if __name__ == "__main__":
    main()

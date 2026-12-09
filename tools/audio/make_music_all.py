"""Regenerates every music loop (2 styles x 3 tracks x 4 BPMs = 24 OGG + JSON). Run from the repo root:
    uv run --with numpy --with scipy --with soundfile python tools/audio/make_music_all.py [--jobs 4]
Bunker: warehouse, deep, industrial (make_audio.py) -> Assets/_Project/Audio/Music/Bunker/<track>_<bpm>.ogg
Neon:   hardhouse, trance, acid (make_audio_neon.py) -> Assets/_Project/Audio/Music/Neon/<track>_<bpm>.ogg
Seeds are fixed, so the output is deterministic. Loops render in parallel processes."""
import argparse
import os
import sys
from concurrent.futures import ProcessPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def job(a):
    theme, track, bpm = a
    if theme == "bunker":
        import make_audio as m
    else:
        import make_audio_neon as m
    m.make_music(track, bpm)
    return a


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--jobs", type=int, default=4)
    a = ap.parse_args()
    import make_audio, make_audio_neon
    jobs = [("bunker", t, b) for t in make_audio.TRACKS for b in make_audio.BPMS] + \
           [("neon", t, b) for t in make_audio_neon.TRACKS for b in make_audio_neon.BPMS]
    with ProcessPoolExecutor(a.jobs) as ex:
        list(ex.map(job, jobs))

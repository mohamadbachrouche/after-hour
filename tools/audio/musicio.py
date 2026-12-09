"""Shared writer for the music loops: encodes a (samples, 2) float array to OGG Vorbis (quality ~0.6) + JSON sidecar.
Kept separate so the Bunker and Neon generators write identical file formats."""
import json
import os
import numpy as np
import soundfile as sf
from dsp import SR


def _encode(path, y):
    # sf.write() segfaults on long Vorbis buffers, so write in blocks. libsndfile's "compression level" is
    # 1 - quality: 0.4 = Vorbis quality 0.6.
    with sf.SoundFile(path, "w", SR, 2, format="OGG", subtype="VORBIS") as f:
        sf._snd.sf_command(f._file, 0x1301, sf._ffi.new("double*", 0.4), 8)
        for i in range(0, len(y), 4096):
            f.write(y[i:i + 4096])


def write_loop(outdir, name, st, sidecar, ceiling=0.944):
    """Encode, decode again and, if Vorbis overshoot pushes the decoded peak over `ceiling` (-0.5 dBFS), trim the
    gain and re-encode so the shipped file never clips in the engine."""
    os.makedirs(outdir, exist_ok=True)
    path = os.path.join(outdir, name + ".ogg")
    y = np.clip(st, -1, 1).astype(np.float32)
    for _ in range(8):
        _encode(path, y)
        dec, _sr = sf.read(path, dtype="float32")
        pk = float(np.abs(dec).max())
        if pk <= ceiling:
            break
        y = (y * (ceiling / pk * 0.985)).astype(np.float32)
    with open(os.path.join(outdir, name + ".json"), "w") as f:
        json.dump(sidecar, f, indent=2)

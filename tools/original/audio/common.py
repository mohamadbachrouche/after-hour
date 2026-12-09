"""Shared helpers: extract Philipp's audio <script> block, seed Math.random, write Vorbis."""
import base64, pathlib
import numpy as np

REPO = pathlib.Path(__file__).resolve().parents[3]
HTML = REPO / "reference" / "After_Hour.html"
SR = 44100


def audio_script():
    """Text of the audio <script> block (the one defining window.AcidTrack ... window.SFX), byte-for-byte unchanged."""
    lines = HTML.read_text(encoding="utf-8").split("\n")
    start = next(i for i, l in enumerate(lines) if "window.AcidTrack =" in l)
    s = start
    while lines[s].strip() != "<script>":
        s -= 1
    e = next(i for i in range(start, len(lines)) if lines[i].strip() == "</script>")
    return "\n".join(lines[s + 1:e]), s + 2, e


# Deterministic Math.random (mulberry32); window.__seed(n) re-seeds.
INIT_JS = r"""
(() => {
  const mulberry32 = (a) => () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
  window.__seed = (s) => { Math.random = mulberry32(s); };
  window.__seed(1);
})();
"""


def b64_to_f32(chunks):
    return np.concatenate([np.frombuffer(base64.b64decode(c), dtype="<f4") for c in chunks])


def write_ogg(path, data, sr=SR, quality=0.6):
    """data: (n,) or (n, ch) float32. Vorbis via libsndfile (the local ffmpeg has no libvorbis).
    libsndfile's default compression_level 0.4 means VBR quality 0.6 (what we want), so it is left at default."""
    import soundfile as sf
    data = np.clip(data, -1, 1).astype("float32")
    ch = 1 if data.ndim == 1 else data.shape[1]
    with sf.SoundFile(str(path), "w", sr, ch, format="OGG", subtype="VORBIS") as f:
        for i in range(0, len(data), SR):      # one big write segfaults libsndfile's vorbis encoder here
            f.write(data[i:i + SR])

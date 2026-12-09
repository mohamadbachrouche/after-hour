#!/usr/bin/env python3
"""Extract every embedded image of reference/After_Hour.html (pixel-exact) into Assets/_Project/Art/Original.

ASSETS -> Sprites/, ICONS -> Icons/, DECOR_FRAMES -> decor_frames.json + Decor/<name>.png (cut from the 'decor' atlas),
any other data: URI -> Misc/. Also scans for spritesheet/frame definitions and logs them.
Writes manifest.json (keeps entries with source 'generated' written by dump_textures.py).
Run: uv run --with pillow python tools/original/extract_images.py
"""
import base64, io, json, re
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
HTML = ROOT / "reference" / "After_Hour.html"
OUT = ROOT / "Assets" / "_Project" / "Art" / "Original"
PNG_MAGIC = b"\x89PNG\r\n\x1a\n"

lines = HTML.read_text(encoding="utf-8").split("\n")
manifest = []


def decode_uri(uri):
    m = re.match(r"data:image/png;base64,(.*)$", uri, re.S)
    if not m:
        raise ValueError("not a png data uri: " + uri[:40])
    raw = base64.b64decode(m.group(1))
    assert raw.startswith(PNG_MAGIC), "not a PNG"
    return raw


def find_obj(name):
    for i, l in enumerate(lines):
        if re.match(r"\s*const %s = \{" % name, l):
            body = l.split("=", 1)[1].strip().rstrip(";")
            return i + 1, json.loads(body)
    raise SystemExit("object not found: " + name)


def write(sub, key, raw, source, line):
    d = OUT / sub
    d.mkdir(parents=True, exist_ok=True)
    p = d / (key + ".png")
    p.write_bytes(raw)
    im = Image.open(io.BytesIO(raw))
    w, h = im.size
    manifest.append({"key": key, "file": str(p.relative_to(OUT)), "width": w, "height": h, "source": source, "line": line})
    print("%-8s %-22s %4dx%-4d %s" % (source, key, w, h, im.mode))


counts = {}
for name, sub, src in (("ASSETS", "Sprites", "assets"), ("ICONS", "Icons", "icons")):
    line, obj = find_obj(name)
    for k, uri in obj.items():
        write(sub, k, decode_uri(uri), src, line)
    counts[src] = len(obj)

# decor atlas frames
dline, frames = find_obj("DECOR_FRAMES")
OUT.mkdir(parents=True, exist_ok=True)
(OUT / "decor_frames.json").write_text(json.dumps(
    {"atlas": "Sprites/decor.png", "frames": {k: {"x": v[0], "y": v[1], "w": v[2], "h": v[3]} for k, v in frames.items()}}, indent=1))
atlas = Image.open(OUT / "Sprites" / "decor.png").convert("RGBA")
(OUT / "Decor").mkdir(exist_ok=True)
for n, (x, y, w, h) in frames.items():
    atlas.crop((x, y, x + w, y + h)).save(OUT / "Decor" / (n + ".png"))
    manifest.append({"key": n, "file": "Decor/%s.png" % n, "width": w, "height": h, "source": "decor", "line": dline,
                     "atlas": "decor", "frame": [x, y, w, h]})
counts["decor"] = len(frames)

# any other data: URI anywhere outside the ASSETS/ICONS lines
other = 0
for i, l in enumerate(lines):
    if re.match(r"\s*const (ASSETS|ICONS) = ", l):
        continue
    for m in re.finditer(r"data:([a-z/+\-]+);base64,([A-Za-z0-9+/=]+)", l):
        other += 1
        print("EXTRA data uri line %d mime %s" % (i + 1, m.group(1)))
        if m.group(1) == "image/png":
            write("Misc", "extra_line%d_%d" % (i + 1, other), base64.b64decode(m.group(2)), "other", i + 1)
counts["other_data_uris"] = other

# spritesheet / frame definitions
pat = re.compile(r"addSpriteSheet|load\.spritesheet|frameWidth|textures\.addBase64|\.add\([^)]*,\s*0,\s*[^)]*\)|addAtlas|load\.atlas")
found = [{"line": i + 1, "text": l.strip()[:200]} for i, l in enumerate(lines) if pat.search(l) and not l.lstrip().startswith("const ")]
(OUT / "frame_definitions_found.json").write_text(json.dumps(found, indent=1))
print("frame definition matches:", json.dumps(found, indent=1))

# merge: keep generated entries + notes from an earlier dump_textures.py run
mp = OUT / "manifest.json"
keep, notes = [], {}
if mp.exists():
    old = json.loads(mp.read_text())
    keep = [e for e in old.get("textures", []) if e.get("source") == "generated"]
    notes = old.get("notes", {})
mp.write_text(json.dumps({"textures": manifest + keep, "notes": notes, "counts": counts}, indent=1))
print("counts", counts)

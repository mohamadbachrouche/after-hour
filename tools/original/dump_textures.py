#!/usr/bin/env python3
"""Export every runtime-generated texture of the original game (pixel-exact) to Art/Original/Generated + manifest.json.

Loads the game headless (seeded Math.random), waits for CLUB.create() to finish, then for each key in
CLUB.textures.list that is NOT one of the base64 ASSETS draws the texture source (frame cut rectangle) onto a 2D canvas and
exports PNG. Textures created by makeTextures() are: bullet, px, px1, mark, bottle, waveshot, disc (Graphics.generateTexture,
no RNG). Others: ab_sub (addBase64 alias of ICONS.r_i_knock), dark (canvas redrawn at runtime for blackout: skipped, listed),
and Phaser internals (__DEFAULT, __MISSING, __WHITE, a uuid key = Phaser's own white/placeholder textures).
Usage: uv run --with playwright --with pillow python tools/original/dump_textures.py [--seed 1]
"""
import argparse, base64, io, json, re, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import harness
from PIL import Image
from playwright.sync_api import sync_playwright

ap = argparse.ArgumentParser()
ap.add_argument("--seed", type=int, default=1)
args = ap.parse_args()

src = harness.HTML.read_text(encoding="utf-8")
asset_keys = set()
for name in ("ASSETS",):
    m = re.search(r"const %s = (\{.*?\});\n" % name, src, re.S)
    asset_keys |= set(json.loads(m.group(1)).keys())

DYNAMIC = {"dark": "canvas texture W x H redrawn every frame during blackout (setBlackout/darkTex); not exportable as a static image"}
ALIAS = {"ab_sub": "textures.addBase64('ab_sub', ICONS.r_i_knock): pixel-identical copy of Icons/r_i_knock.png"}

JS = """
() => {
  const out = [];
  const tm = CLUB.textures;
  for (const key of tm.getTextureKeys()) {
    const tex = tm.get(key);
    const names = tex.getFrameNames ? tex.getFrameNames() : [];
    const src = tex.getSourceImage();
    const frames = (names.length ? names : ['__BASE']);
    for (const fn of frames) {
      const f = tex.get(fn);
      const c = document.createElement('canvas');
      c.width = f.cutWidth || f.width; c.height = f.cutHeight || f.height;
      const x = c.getContext('2d');
      let ok = true, err = '';
      try { x.drawImage(src, f.cutX, f.cutY, c.width, c.height, 0, 0, c.width, c.height); } catch (e) { ok = false; err = String(e); }
      out.push({ key, frame: fn, w: c.width, h: c.height, srcType: src && src.constructor && src.constructor.name,
                 srcW: src && (src.width || src.naturalWidth), srcH: src && (src.height || src.naturalHeight),
                 data: ok ? c.toDataURL('image/png') : null, err });
    }
  }
  return out;
}
"""

with sync_playwright() as p:
    b = p.chromium.launch(args=["--use-gl=swiftshader", "--enable-unsafe-swiftshader"])
    pg = b.new_page(viewport={"width": 1280, "height": 720})
    pg.clock.install(time=0)
    harness.open_game(pg, args.seed, wait_ready=False)
    pg.clock.run_for(1500)
    harness.wait_club(pg)
    pg.clock.run_for(500)
    items = pg.evaluate(JS)
    b.close()

gen_dir = harness.OUT / "Generated"
gen_dir.mkdir(parents=True, exist_ok=True)
for old in gen_dir.glob("*.png"):
    old.unlink()

mp = harness.OUT / "manifest.json"
man = json.loads(mp.read_text()) if mp.exists() else {"textures": [], "notes": {}, "counts": {}}
man["textures"] = [e for e in man["textures"] if e.get("source") != "generated"]
notes = {"dynamic_skipped": {}, "rng_dependent": [], "aliases": {}, "internal": [], "seed": args.seed}
n = 0
for it in items:
    key, fr = it["key"], it["frame"]
    if key in asset_keys:
        continue
    if key in DYNAMIC:
        notes["dynamic_skipped"][key] = DYNAMIC[key]
        continue
    if re.fullmatch(r"[0-9a-f\-]{36}", key):
        notes["dynamic_skipped"]["<uuid>"] = "Phaser Text-object canvas texture (random uuid key, text re-rendered at runtime): skipped"
        continue
    if not it["data"]:
        notes["dynamic_skipped"][key] = "draw failed: " + it["err"]
        continue
    raw = base64.b64decode(it["data"].split(",", 1)[1])
    name = key if fr in ("__BASE",) else "%s__%s" % (key, fr)
    internal = key.startswith("__") or re.fullmatch(r"[0-9a-f\-]{36}", key) is not None
    if internal:
        name = "internal_" + name.strip("_")
        notes["internal"].append(key)
    if key in ALIAS:
        notes["aliases"][key] = ALIAS[key]
    (gen_dir / (name + ".png")).write_bytes(raw)
    im = Image.open(io.BytesIO(raw))
    man["textures"].append({"key": key, "file": "Generated/%s.png" % name, "width": im.width, "height": im.height,
                            "source": "generated", "line": 2345 if not internal and key not in ALIAS else 0,
                            "frame": fr, "internal": internal, "alias_of": "r_i_knock" if key == "ab_sub" else None})
    print("generated %-30s %3dx%-3d (%s %sx%s)" % (name, im.width, im.height, it["srcType"], it["srcW"], it["srcH"]))
    n += 1

man["notes"] = notes
man["counts"]["generated"] = n
mp.write_text(json.dumps(man, indent=1))
print("generated textures:", n, "| skipped dynamic:", list(notes["dynamic_skipped"]))

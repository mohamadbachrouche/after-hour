#!/usr/bin/env python3
"""Parity scorer: web original vs Unity build, per scenario (tools/original/scenarios.json).

Inputs : docs/parity/original/<scenario>_{full,canvas}.png   (tools/original/capture.py)
         docs/parity/unity/<scenario>_{full,canvas}.png      (Unity build, -afterhourParity <dir>)
Outputs: docs/parity/compare/<scenario>.png (side by side: original | Unity | diff heat map; full image on top, 640x360 canvas below)
         docs/parity/SCORES.md and docs/parity/scores.json

Metrics (SSIM on luminance, MAD = mean absolute difference over RGB in 0..255, lower is better, SSIM higher is better):
  full   : whole 1920x1080 screenshot.
  UI     : only the pixels that belong to the HTML overlay (HUD, menus, texts). The UI mask of a screenshot is every pixel where the
           full screenshot differs from its own canvas shown 3x with nearest-neighbour (so the world drawn by the canvas is masked
           out); the mask of both sides is united and dilated by 6 px.
  canvas : the 640x360 canvas on the *static club area*: pixels that differ from the per-pixel median club (median over the scenarios of the same
           lighting class and side: normal / house lights / blackout; a class with one member masks nothing) by more than 24 levels on either side (vampires, player, beams, effects, items) are masked, dilated by 2 px.
           'static %' says how much of the canvas is left after masking.
Usage: uv run --with pillow --with numpy --with scikit-image python tools/original/parity_score.py [--unity DIR] [--only a,b]
"""
import argparse, json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi
from skimage.metrics import structural_similarity as ssim

ROOT = Path(__file__).resolve().parents[2]
ap = argparse.ArgumentParser()
ap.add_argument("--orig", default=str(ROOT / "docs/parity/original"))
ap.add_argument("--unity", default=str(ROOT / "docs/parity/unity"))
ap.add_argument("--out", default=str(ROOT / "docs/parity/compare"))
ap.add_argument("--md", default=str(ROOT / "docs/parity/SCORES.md"))
ap.add_argument("--only", default="")
args = ap.parse_args()

scen = [s["name"] for s in json.loads((ROOT / "tools/original/scenarios.json").read_text())["scenarios"]]
if args.only:
    scen = [s for s in scen if s in set(args.only.split(","))]
O, U, OUT = Path(args.orig), Path(args.unity), Path(args.out)
OUT.mkdir(parents=True, exist_ok=True)


def load(p, size=None):
    im = Image.open(p).convert("RGB")
    if size and im.size != size:
        im = im.resize(size, Image.NEAREST if im.size[0] <= size[0] else Image.LANCZOS)
    return np.asarray(im).astype(np.float32)


def lum(a):
    return a[..., 0] * 0.299 + a[..., 1] * 0.587 + a[..., 2] * 0.114


def ssim_map(a, b):
    return ssim(lum(a), lum(b), data_range=255.0, win_size=7, full=True)[1]


def dilate(m, r):
    return ndi.binary_dilation(m, structure=np.ones((2 * r + 1, 2 * r + 1), bool)) if r > 0 else m


def ui_mask(full, canvas):
    up = np.repeat(np.repeat(canvas, 3, axis=0), 3, axis=1)
    return np.abs(full - up).max(axis=2) > 6


# lighting classes: the median club is taken per class (house lights / blackout change the whole frame brightness)
CLASSES = {"house": {"intermission", "shop_bar", "chest_after_boss", "chest_overlay"}, "dark": {"blackout"}}


def klass(n):
    for k, v in CLASSES.items():
        if n in v:
            return k
    return "normal"


def medians(side_dir, names):
    out = {}
    for k in {klass(n) for n in names}:
        stack = [load(side_dir / f"{n}_canvas.png", (640, 360)) for n in names if klass(n) == k and (side_dir / f"{n}_canvas.png").exists()]
        out[k] = np.median(np.stack(stack), axis=0)
    return out


def heat(d):
    d = np.clip(d / 128.0, 0, 1)
    r = np.clip(d * 2, 0, 1); g = np.clip(d * 2 - 1, 0, 1); b = np.zeros_like(d)
    return (np.stack([r, g, b], axis=2) * 255).astype(np.uint8)


def tile(arr, w, h, nearest):
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).resize((w, h), Image.NEAREST if nearest else Image.LANCZOS)


have = [n for n in scen if (O / f"{n}_full.png").exists() and (U / f"{n}_full.png").exists()]
medO, medU = medians(O, have), medians(U, have)
try:
    font = ImageFont.truetype(str(ROOT / "Assets/_Project/Art/Original/Fonts/CascadiaMono-Bold.ttf"), 22)
except Exception:
    font = ImageFont.load_default()

rows, results = [], {}
for n in scen:
    if n not in have:
        rows.append((n, None)); continue
    fo, fu = load(O / f"{n}_full.png"), load(U / f"{n}_full.png", (1920, 1080))
    fo = fo if fo.shape == fu.shape else np.asarray(Image.fromarray(fo.astype(np.uint8)).resize((1920, 1080))).astype(np.float32)
    co = load(O / f"{n}_canvas.png", (640, 360)); cu = load(U / f"{n}_canvas.png", (640, 360))
    # full
    sm = ssim_map(fo, fu)
    full_ssim, full_mad = float(sm.mean()), float(np.abs(fo - fu).mean())
    # UI region
    um = dilate(ui_mask(fo, co) | ui_mask(fu, cu), 6)
    ui_cov = float(um.mean())
    ui_ssim = float(sm[um].mean()) if um.any() else float("nan")
    ui_mad = float(np.abs(fo - fu)[um].mean()) if um.any() else float("nan")
    # canvas static area
    mo = np.abs(co - medO[klass(n)]).max(axis=2) > 24; mu = np.abs(cu - medU[klass(n)]).max(axis=2) > 24
    sm_c = ssim_map(co, cu)
    st = ~dilate(mo | mu, 2)
    cv_ssim = float(sm_c[st].mean()) if st.any() else float("nan")
    cv_mad = float(np.abs(co - cu)[st].mean()) if st.any() else float("nan")
    cv_all_ssim, cv_all_mad = float(sm_c.mean()), float(np.abs(co - cu).mean())
    results[n] = dict(full_ssim=full_ssim, full_mad=full_mad, ui_ssim=ui_ssim, ui_mad=ui_mad, ui_cov=ui_cov, canvas_ssim=cv_ssim,
                      canvas_mad=cv_mad, canvas_static=float(st.mean()), canvas_all_ssim=cv_all_ssim, canvas_all_mad=cv_all_mad)
    # compare image
    W, H, hdr = 800, 450, 30
    img = Image.new("RGB", (W * 3, (H + hdr) * 2), (13, 13, 16))
    d = ImageDraw.Draw(img)
    dfull = np.abs(fo - fu).mean(axis=2); dcan = np.abs(co - cu).mean(axis=2)
    cm = np.array(tile(np.stack([st * 255] * 3, 2).astype(np.float32), 640, 360, True)).astype(np.float32)[..., 0] > 0
    heat_c = heat(dcan); heat_c[~st] = (heat_c[~st] * 0.35 + np.array([0, 0, 90]) * 0.65).astype(np.uint8)   # blue tint = masked (moving) area
    tiles = [("original full", tile(fo, W, H, False)), ("Unity full", tile(fu, W, H, False)), ("diff full (mean |d|)", Image.fromarray(heat(dfull)).resize((W, H))),
             ("original canvas", tile(co, W, H, True)), ("Unity canvas", tile(cu, W, H, True)), ("diff canvas (blue = masked)", Image.fromarray(heat_c).resize((W, H), Image.NEAREST))]
    for i, (lab, t) in enumerate(tiles):
        x, y = (i % 3) * W, (i // 3) * (H + hdr)
        d.text((x + 8, y + 3), lab, fill=(230, 230, 230), font=font)
        img.paste(t, (x, y + hdr))
    img.save(OUT / f"{n}.png")
    print(f"{n:18s} full ssim {full_ssim:.3f} mad {full_mad:5.1f} | UI ssim {ui_ssim:.3f} mad {ui_mad:5.1f} | canvas static ssim {cv_ssim:.3f} mad {cv_mad:5.1f} ({st.mean()*100:.0f}%)")
    rows.append((n, results[n]))

(ROOT / "docs/parity/scores.json").write_text(json.dumps(results, indent=1))
md = ["# Parity scores (web original vs Unity, Classic preset, German, seed 1)", "",
      "Generated by `tools/original/parity_score.py`. SSIM: 1 = identical (luminance, 7 px window). MAD: mean absolute difference per RGB channel (0-255), 0 = identical.",
      "`UI` = only the pixels of the HTML overlay (HUD/menus), `canvas static` = the 640x360 canvas without moving objects (vampires, player, beams, effects) - see the script header.",
      "Randomness (lamp targets, decor scatter, vampire positions) makes the world differ even when the code is identical, so the canvas numbers are an upper bound on the error.",
      "Side-by-side + heat maps: `docs/parity/compare/<scenario>.png`.", "",
      "| scenario | full SSIM | full MAD | UI SSIM | UI MAD | UI area | canvas SSIM (static) | canvas MAD (static) | static area | canvas SSIM (all) |", "|---|---|---|---|---|---|---|---|---|---|"]
for n, r in rows:
    if r is None:
        md.append(f"| {n} | - | - | - | - | - | - | - | - | - |"); continue
    md.append(f"| [{n}](compare/{n}.png) | {r['full_ssim']:.3f} | {r['full_mad']:.1f} | {r['ui_ssim']:.3f} | {r['ui_mad']:.1f} | {r['ui_cov']*100:.0f}% | {r['canvas_ssim']:.3f} | {r['canvas_mad']:.1f} | {r['canvas_static']*100:.0f}% | {r['canvas_all_ssim']:.3f} |")
if results:
    avg = lambda k: np.nanmean([r[k] for r in results.values()])
    md.append(f"| **mean** | {avg('full_ssim'):.3f} | {avg('full_mad'):.1f} | {avg('ui_ssim'):.3f} | {avg('ui_mad'):.1f} | {avg('ui_cov')*100:.0f}% | {avg('canvas_ssim'):.3f} | {avg('canvas_mad'):.1f} | {avg('canvas_static')*100:.0f}% | {avg('canvas_all_ssim'):.3f} |")
Path(args.md).write_text("\n".join(md) + "\n")

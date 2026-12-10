# Builds the side-by-side images of the report: Philipp's web game (left) vs the Unity Original (right), 1920x540 JPEG each,
# from docs/parity/original/<s>_full.png and docs/parity/unity/<s>_full.png -> docs/shots/parity_pairs/<s>.jpg
# Run: uv run --with pillow python tools/report/make_pairs.py
import pathlib
from PIL import Image, ImageDraw

root = pathlib.Path(__file__).resolve().parents[2]
out = root / "docs/shots/parity_pairs"
out.mkdir(parents=True, exist_ok=True)
SCENES = ["start_screen", "wave1_3s", "wave5_mid", "boss_wave10", "blackout_fixed", "intermission", "shop_bar",
          "level_up", "chest_overlay", "game_over", "win", "settings_pause", "test_shop"]
W, H = 960, 540
for s in SCENES:
    a = Image.open(root / f"docs/parity/original/{s}_full.png").convert("RGB").resize((W, H), Image.LANCZOS)
    b = Image.open(root / f"docs/parity/unity/{s}_full.png").convert("RGB").resize((W, H), Image.LANCZOS)
    sheet = Image.new("RGB", (W * 2 + 6, H), (255, 255, 255))
    sheet.paste(a, (0, 0)); sheet.paste(b, (W + 6, 0))
    sheet.save(out / f"{s}.jpg", quality=86)
    print(s)

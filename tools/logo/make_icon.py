#!/usr/bin/env python3
# Makes the app icon and the browser tab icon from the logo.
# tools/logo/logo_source.png -> Assets/_Project/Art/Logo/app_icon.png (1024x1024) and tools/logo/favicon.ico (16/32/48)
# Why: the logo has a wide empty border, so uncropped it is unreadable at small icon sizes. Needs: pip install pillow
import pathlib
from PIL import Image, ImageChops

MARGIN = 0.05            # empty border on each side, as a share of the icon
BACKGROUND_NOISE = 9     # brightness steps around the background colour that count as background
root = pathlib.Path(__file__).resolve().parents[2]

src = Image.open(root / "tools/logo/logo_source.png").convert("RGB")
bg = src.getpixel((40, 40))
r, g, b = ImageChops.difference(src, Image.new("RGB", src.size, bg)).split()
mask = ImageChops.lighter(ImageChops.lighter(r, g), b).point(lambda v: 255 if v > BACKGROUND_NOISE else 0)
x0, y0, x1, y1 = mask.getbbox()
side = round(max(x1 - x0, y1 - y0) / (1 - 2 * MARGIN))
left, top = (x0 + x1 - side) // 2, (y0 + y1 - side) // 2
print("symbol", (x0, y0, x1, y1), "crop", side)

clean = Image.new("RGB", src.size, bg)      # flat background instead of the generator's faint noise
clean.paste(src, (0, 0), mask)
icon = clean.crop((left, top, left + side, top + side)).resize((1024, 1024), Image.LANCZOS)
icon.save(root / "Assets/_Project/Art/Logo/app_icon.png")
icon.save(root / "tools/logo/favicon.ico", sizes=[(16, 16), (32, 32), (48, 48)])

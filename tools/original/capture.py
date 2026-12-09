#!/usr/bin/env python3
"""Reference capture runner for Philipp's original web game (parity screenshots for the Unity port).

Per scenario (scenarios.json): fresh browser context (clean localStorage), Math.random replaced by mulberry32(seed) before any
page script, Playwright fake clock (page.clock.install + run_for; Phaser's requestAnimationFrame loop is driven by it, verified),
steps (clicks, keys, evals on window.CLUB), then two screenshots written to docs/parity/original/:
  <name>_full.png   - the #game element at 1920x1080 (canvas + HTML overlay UI)
  <name>_canvas.png - the native 640x360 Phaser canvas (read inside the 'postrender' event so the WebGL buffer is valid)
Usage: uv run --with playwright --with pillow --with numpy python tools/original/capture.py [--seed 1] [--font cascadia]
       [--only name1,name2] [--out DIR] [--shots full,canvas]
--font cascadia: maps ui-monospace / "Cascadia Mono" / monospace to the bundled Cascadia Mono TTFs, because the original
author's Windows machine renders that font; headless Chromium here would otherwise fall back to a serif/other monospace.
"""
import argparse, base64, json, sys, time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import harness
from playwright.sync_api import sync_playwright

ap = argparse.ArgumentParser()
ap.add_argument("--seed", type=int, default=1)
ap.add_argument("--font", choices=["cascadia", "none"], default="none")
ap.add_argument("--only", default="")
ap.add_argument("--out", default=str(harness.ROOT / "docs" / "parity" / "original"))
ap.add_argument("--shots", default="full,canvas")
ap.add_argument("--scenarios", default=str(Path(__file__).resolve().parent / "scenarios.json"))
args = ap.parse_args()

scen = json.loads(Path(args.scenarios).read_text())["scenarios"]
if args.only:
    names = set(args.only.split(","))
    scen = [s for s in scen if s["name"] in names]
out = Path(args.out)
out.mkdir(parents=True, exist_ok=True)

GOD_JS = "(()=>{ if(window.__god) return; window.__god = setInterval(()=>{ if (CLUB.state==='wave'||CLUB.state==='paused') CLUB.hp = CLUB.stats.maxHp; }, 50); })()"
GRAB_JS = """() => { window.__snap = null; CLUB.game.events.once('postrender', () => { window.__snap = CLUB.game.canvas.toDataURL('image/png'); }); }"""


def grab_canvas(page, path):
    page.evaluate(GRAB_JS)
    for _ in range(10):
        page.clock.run_for(20)
        data = page.evaluate("window.__snap")
        if data:
            Path(path).write_bytes(base64.b64decode(data.split(",", 1)[1]))
            return True
    return False


def run_step(page, step):
    if "wait" in step:
        left = step["wait"]
        while left > 0:                      # chunks keep long waits responsive to page errors
            d = min(left, 500)
            page.clock.run_for(d)
            left -= d
    elif "eval" in step:
        page.evaluate("() => { " + step["eval"] + " }")
    elif "click" in step:
        page.locator(step["click"]).click(timeout=5000)
    elif "fill" in step:
        page.locator(step["fill"][0]).fill(step["fill"][1], timeout=5000)
    elif "key" in step:
        # hold across a few frames: Phaser polls JustDown once per frame, an instant down+up would be missed
        page.keyboard.down(step["key"])
        page.clock.run_for(60)
        page.keyboard.up(step["key"])
    elif "keydown" in step:
        page.keyboard.down(step["keydown"])
    elif "keyup" in step:
        page.keyboard.up(step["keyup"])
    elif "move" in step:
        box = page.locator("#game").bounding_box()
        x, y = step["move"]
        page.mouse.move(box["x"] + x / 640 * box["width"], box["y"] + y / 360 * box["height"])
    elif "god" in step:
        page.evaluate(GOD_JS)
    else:
        raise ValueError("unknown step " + json.dumps(step))
    page.clock.run_for(16)                   # let the game process the input


results = []
with sync_playwright() as p:
    browser = p.chromium.launch(args=["--use-gl=swiftshader", "--enable-unsafe-swiftshader", "--autoplay-policy=no-user-gesture-required",
                                      "--force-device-scale-factor=1"])
    for s in scen:
        name = s["name"]
        t0 = time.time()
        ctx = browser.new_context(viewport={"width": 1920, "height": 1080}, device_scale_factor=1)
        page = ctx.new_page()
        errors = []
        page.on("pageerror", lambda e, errors=errors: errors.append(str(e)))
        status = "ok"
        try:
            page.clock.install(time=0)
            harness.open_game(page, args.seed, font=("cascadia" if args.font == "cascadia" else None), wait_ready=False)
            page.clock.run_for(800)
            harness.wait_club(page)
            page.mouse.move(960, 400)
            for step in s["steps"]:
                run_step(page, step)
            shots = s.get("shots", args.shots.split(","))
            if "full" in shots:
                page.locator("#game").screenshot(path=str(out / (name + "_full.png")))
            if "canvas" in shots and not grab_canvas(page, out / (name + "_canvas.png")):
                status = "canvas grab failed"
            st = page.evaluate("[CLUB.state, CLUB.wave]")
            if errors:
                status += " | page errors: " + errors[0][:120]
        except Exception as e:  # keep going so one broken scenario does not stop the batch
            status = "FAILED: " + str(e).split("\n")[0][:200]
            st = None
        ctx.close()
        results.append((name, status, st))
        print("%-20s %-10s state=%s  %.1fs" % (name, status, st, time.time() - t0), flush=True)
    browser.close()
(out / "capture_report.json").write_text(json.dumps([{"scenario": n, "status": s, "state_wave": st} for n, s, st in results], indent=1))

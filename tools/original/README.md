# tools/original - tooling around Philipp's web game (`reference/After_Hour.html`)

All scripts run from the repo root with uv (Playwright + headless Chromium are installed; no HTTP server is used - the HTML is
loaded via `file://`, and Phaser 4.2.1 is served from `vendor/phaser.min.js` through `page.route`).

| Script | What it does | Run |
|---|---|---|
| `extract_images.py` | Decodes every base64 PNG (ASSETS, ICONS) unchanged to `Assets/_Project/Art/Original/{Sprites,Icons}`, writes `decor_frames.json`, cuts the decor atlas into `Decor/`, logs frame definitions, writes `manifest.json`. | `uv run --with pillow python tools/original/extract_images.py` |
| `dump_textures.py [--seed N]` | Loads the game, exports every runtime-generated texture (`makeTextures`, `addBase64` alias) to `Art/Original/Generated/`, adds them to `manifest.json` (source=generated) and records skipped dynamic textures (`dark`, Phaser text canvases) in `manifest.json` notes. Run after `extract_images.py`. | `uv run --with playwright --with pillow --with numpy python tools/original/dump_textures.py` |
| `capture.py` | Parity capture of the original: scenarios from `scenarios.json` -> `docs/parity/original/<name>_full.png` (1920x1080 `#game`) and `<name>_canvas.png` (native 640x360 canvas) + `capture_report.json`. Options: `--seed N` (mulberry32 `Math.random`), `--font cascadia`, `--only a,b`, `--shots full,canvas`, `--out DIR`. | `uv run --with playwright --with pillow --with numpy python tools/original/capture.py --font cascadia --seed 1` |
| `harness.py` | Shared helpers (seed script, Phaser route, Cascadia @font-face override, wait-for-ready). Not run directly. | - |

## Notes
- **Deterministic clock:** `page.clock.install(time=0)` + `page.clock.run_for(ms)` drives Phaser's `requestAnimationFrame` loop (verified: ~60 frames per
  simulated second). Page-side polling (`wait_for_function`) is frozen under the fake clock, so waits are done from Python.
- **Seed:** `Math.random` is replaced before any page script; each scenario uses a fresh browser context (clean `localStorage`, so no save game).
- **Font:** `--font cascadia` maps `ui-monospace`, `Cascadia Mono`, `monospace`, `Consolas` to `Assets/_Project/Art/Original/Fonts/CascadiaMono-{Regular,Bold}.ttf`
  (Philipp's Windows machine renders Cascadia Mono; headless Chromium here would use another font). Use it for all parity captures.
- **Canvas grab:** WebGL buffers are not preserved, so the canvas is read inside Phaser's `postrender` event.
- **Scenario steps** (`scenarios.json`): `wait`, `eval` (JS on `window.CLUB`, e.g. `CLUB.jumpToWave(5)`, `CLUB.endWave()`, `CLUB.openShop()`), `click`, `fill`,
  `key` (held ~60 ms so Phaser's per-frame `JustDown` sees it), `keydown`/`keyup`, `move`, `god` (keeps hp full so the player survives while waiting).
  Beat-driven blackout is forced in the `blackout` scenario by calling `renderDark()` and pinning `setBlackout(true)`.
- `vendor/phaser.min.js` is Phaser 4.2.1 (MIT) unchanged from cdnjs.

## Parity scoring (web original vs Unity build)
| Script | What it does |
|---|---|
| `parity_score.py` | Scores `docs/parity/original/*` against `docs/parity/unity/*` (same scenario names): SSIM + mean abs difference on the full screenshot, on the UI-only pixels and on the static canvas area; writes `docs/parity/compare/<scenario>.png` (side by side + heat maps), `docs/parity/SCORES.md`, `scores.json`. `uv run --with pillow --with numpy --with scikit-image --with scipy python tools/original/parity_score.py` |
| `audio_score.py` | Log-mel similarity + loudness/length difference of every music track and SFX: offline render vs the clip as Unity imports it (dumped with `AfterHour.Editor.ParityTools.DumpAudio`). Writes `docs/parity/AUDIO_SCORES.md`. |

Unity side: build (`tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac`), then
`tools/run_app.sh 240 -afterhourPreset classic -afterhourParity "$PWD/docs/parity/unity"` (optionally `-afterhourParityOnly a,b`).
`ParityTour` (Scripts/UI) replays the scenarios with UI entry points and `IRunFlow`; it resets lang/bpm/run save afterwards.

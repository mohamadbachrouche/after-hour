# Original theme plan – Philipp's look on `main`

Brief (2026-12-09, from the user via the orchestrating session): replace the 3D "Brawl Stars" presentation on `main` with
**`Original`**, a presentation that looks, sounds and feels exactly like Philipp's web game `reference/After_Hour.html`
(Phaser 4.2.1, 640×360, pixel art, HTML/CSS overlay UI, Web-Audio music + SFX). The simulation stays untouched.
The 3D version is archived on branch `3d-brawl-stars` (tag `3d-final`, pushed + verified 2026-12-09).

## Fixed decisions (details in docs/archive/ASSUMPTIONS.md A17+)
- **Rendering:** the world is drawn by an orthographic, straight top-down camera into a **640×360 RenderTexture**
  (point filter, no MSAA) and blitted to the screen with letterboxing like Phaser `Scale.FIT` + `CENTER_BOTH`
  (the original canvas is 640×360 too and is CSS-scaled with `image-rendering: pixelated`). Sprites: PPU 20
  (1 px = 0.05 m = `Arena.WorldScale`), point filter, no mipmaps, no compression, lying flat on the XZ plane.
- **Depth sorting:** Phaser `depth` → world height `y = depth * 1e-4` (ortho camera looking down; transparent
  objects are sorted back to front by camera distance). One helper `OriginalDepth.Set(transform, depth)`.
- **UI:** uGUI canvas over the letterboxed 16:9 game rect; **1 cqw = 1 % of the game rect width** (helper
  `Cqw`). Font: **Cascadia Mono** (SIL OFL 1.1), the first redistributable family of the original stack
  `ui-monospace, "Cascadia Mono", Consolas, monospace`; in-canvas Phaser texts (`monospace`) also Cascadia Mono.
- **Audio:** Philipp's Web-Audio code is run unchanged in headless Chromium with `OfflineAudioContext`
  (tools/original/audio/). Music = long renders of each track per tempo + JSON with sections/beats; SFX = one
  OGG per sound/variant.
- **One presentation** on `main`: `Original`. No themes, no `-afterhourTheme`, `ThemePrefs` removed.
- Code: `Assets/_Project/Scripts/Art/Original/` (namespace `AfterHour.Art.Original`), UI in
  `Scripts/UI/Original/` (`AfterHour.UI`), art in `Assets/_Project/Art/Original/`, audio in `Assets/_Project/Audio/Original/`.

## Milestones (tags continue after m11)
| # | Milestone | Tag |
|---|---|---|
| 1 | Setup: private repo, 3d branch/tag, resume task, Playwright, plan + PARITY + presentation spec, reference capture runner | m12 |
| 2 | Assets: all images extracted, generated textures ported, music + SFX rendered | m13 |
| 3 | 2D renderer + club (camera, decor scatter, depth, beams/lights); 3D presentation removed | m14 |
| 4 | Characters + effects (player, vampires, elites/traits, partner placeholder, boss, abilities, VFX, numbers, shake) | m15 |
| 5 | UI: every overlay + HUD 1:1, new elements in his style, language setting | m16 |
| 6 | Audio integration: music per tempo, light sync, SFX | m17 |
| 7 | Gameplay alignment: boss name Count 909, armchair +1 tile, Classic preset | m18 |
| 8 | Parity pass (pixel diff + audio similarity) | m19 |
| 9 | Own songs (if time), polish, benchmark, Mac + WebGL builds | m20 |
| 10 | Tests + report | m21 |

## Tools
- `tools/original/` – Playwright (uv: `uv run --with playwright python …`) harness for the web game: local
  Phaser copy, seeded `Math.random`, controllable clock, test-mode wave select, screenshot scenarios;
  image extraction; audio rendering.
- Parity table: `docs/archive/PARITY.md`. Presentation spec of the original: `docs/archive/ORIGINAL_PRESENTATION.md`.

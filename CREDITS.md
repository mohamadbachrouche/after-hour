# Credits

## Philipp's web game (the original)
All art, music and sound effects of the game on `main` are **Philipp's**, from his web game `reference/After_Hour.html`:
- **Art:** every sprite, icon, decor frame and generated texture in `Assets/_Project/Art/Original/` is extracted pixel-exact from his game
  (`tools/original/extract_images.py`, `dump_textures.py`; list in `Assets/_Project/Art/Original/manifest.json`).
- **Music:** the four tracks (Hard house 130, Trance 140, Acid 150, Hard techno 160 BPM) in `Assets/_Project/Audio/Original/Music/` are rendered
  from his Web-Audio code, unchanged, with an `OfflineAudioContext` (`tools/original/audio/`).
- **Sound effects:** the 42 sounds in `Assets/_Project/Audio/Original/Sfx/` are rendered the same way from his code.
- **Game design, numbers, UI layout and texts** are ported from his code (`docs/archive/PORT_PLAN.md`, `docs/archive/ORIGINAL_PRESENTATION.md`).
- The new elements (AI partner, elite and trait looks, wave-event banners, chips) are placeholders built only from his sprites and effects;
  see `docs/ART_TODO_PHILIPP.md` for what he still needs to draw.

## Third-party software and fonts
- **Cascadia Mono** (Regular, Bold) by Microsoft, SIL Open Font License 1.1, release v2407.24 of https://github.com/microsoft/cascadia-code -
  files and licence in `Assets/_Project/Art/Original/Fonts/`. Used for the menus, the HUD and the in-canvas texts because the original game's CSS
  font stack is `ui-monospace, "Cascadia Mono", Consolas, monospace`.
- **Phaser 4.2.1** (MIT, https://phaser.io) - `tools/original/vendor/phaser.min.js`, downloaded unchanged from cdnjs. It is used **only by the
  capture harness** (`tools/original/`) to run Philipp's web game headlessly for the parity comparison; it is not part of the game.
- Unity 6000.0.66f1 with the packages listed in `Packages/manifest.json` (Unity licence / package licences).

## Our own work
- The few sounds that do not exist in the web game (`partner_*`, `elite_spawn`, `shield_break`, `split`, `pickup_xp`, `ui_hover`) are synthesised
  for this project (`Assets/_Project/Audio/Sfx/`), level-matched to similar original sounds.
- Code, tools, tests and documentation of this repository.

No third-party models, fonts or sound libraries are in `main`. (The archived 3D version on branch `3d-brawl-stars` used Quaternius CC0
models and the Lilita One font; its credits are in that branch.)

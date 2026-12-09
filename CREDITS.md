# Credits

## Club environment (graphics pass, milestone 7)
- All club geometry (floor, walls, bar, DJ stage, sofa, pillars, crates, clutter) is generated procedurally in code
  (`Assets/_Project/Scripts/Art/Club/`). No third-party models are used for the club.
- All club textures (concrete, graffiti walls, posters, stickers, EXIT/BAR signs, glows) are painted procedurally at
  load time with a built-in 5x7 pixel font; no external images. Original work for this project.

## Characters (Graphics pass, `Assets/_Project/Art/Characters/`)
All models by **Quaternius** (https://quaternius.com), licence **CC0 1.0**, sourced via Poly Pizza (https://poly.pizza):
Business Man (player), SWAT (partner), Hoodie Character (raver), Punk (glowstick raver), Adventurer (thrower),
Zombie (tank), Man in Suit (boss Bvici). Recoloured with the project's own toon shader; sunglasses, glowsticks,
bottle, headphones, cape and guns are procedural.

## UI
- **Lilita One** (display font for all UI text) by Juan Montoreano, SIL Open Font License 1.1.
  Source: https://github.com/google/fonts/tree/main/ofl/lilitaone - files in `Assets/_Project/Art/UI/Fonts/` (licence text: `OFL.txt`).
- All UI panels, buttons, bars and icons are generated procedurally in code (`Scripts/UI/UiSprites.cs`), no third-party art.

## Club lighting, VFX and post-processing (Assets/_Project/Scripts/Art/Fx, Art/Fx, Resources/Fx)
No third-party assets: the FxUnlit shader, all textures (generated in code), meshes, particle setups and
post-processing profiles were written for this project.

## Small props (Graphics pass, `Assets/_Project/Scripts/Art/Props/`)
Pfand token, tracers, wave shot, vinyl disc, bottle, shards and chest are procedural (primitives + generated meshes), no third-party assets.

## Music
All 24 club music loops (`Assets/_Project/Audio/Music/`) are synthesised by `tools/audio/` (numpy/scipy), no samples, no third-party material.

## Original theme (tools/original, Assets/_Project/Art/Original)
- **Phaser 4.2.1** (MIT, https://phaser.io) - `tools/original/vendor/phaser.min.js`, downloaded unchanged from cdnjs; used only by the
  reference capture/extraction tools to run Philipp's web game headlessly.
- **Cascadia Mono** (Regular, Bold) by Microsoft, SIL Open Font License 1.1, release v2407.24 of https://github.com/microsoft/cascadia-code -
  files and licence in `Assets/_Project/Art/Original/Fonts/`. Used because the original game's CSS font stack is
  `ui-monospace, "Cascadia Mono", Consolas, monospace`.
- All images in `Assets/_Project/Art/Original/` are extracted from Philipp's web game `reference/After_Hour.html` (the project's reference game).

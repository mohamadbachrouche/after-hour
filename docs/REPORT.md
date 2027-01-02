# After Hour – Unity port: report for the "Original look" run

*HTW Berlin · Unternehmenssoftware · first written after milestone 20 (tag `m20`, 10 December 2026); tests, benchmark and the neural nets (sections 5 and 9) updated until 2 January 2027.*

This report covers the second run of the project. In the first run the web game by Philipp (`reference/After_Hour.html`, Phaser) was ported to Unity as a 3D "Brawl Stars" style game. Philipp did not want an AI-made look, so in this run the **presentation was replaced** by an exact copy of his game: his pixel art, his menus, his music and his sound effects. The simulation (waves, weapons, shop, boss, AI partner) was not touched. The 3D version is kept on its own branch (section 7).

## 1. What changed in this run

**Before:** `main` showed 3D toon-shaded characters in two club styles (Neon / Bunker) with generated techno music.
**Now:** `main` has one presentation, called `Original`:

| Part | How it works now |
|---|---|
| Picture | The arena is drawn by a straight top-down camera into a **640×360** texture (no smoothing, no MSAA) and shown in the largest centred 16:9 area, exactly like Phaser's `Scale.FIT`. All sprites, icons and decor frames are extracted pixel-exact from his game. Colour space is Gamma so blending matches the browser. |
| Club and lights | Base floor, DJ booth, pillars, sofa, armchair, random decor (litter, posters, stickers, crates) and the light show (beams, spots, dark layer, blackout) are ported from his code. |
| Characters and effects | Player, vampires, boss "Count 909" (DJ, coffin, stone, flee/petrify choreography), pickups, projectiles, damage numbers, camera shake, dance party after death. |
| Menus and HUD | Every overlay recreated 1:1 as uGUI in his HTML/CSS layout (1 cqw = 1 % of the game width), font **Cascadia Mono**. |
| Audio | His four music tracks (130 / 140 / 150 / 160 BPM) and 42 sound effects, rendered from his Web-Audio code unchanged; light show synchronised to the music clock. |
| Own songs | Port of his "choose own songs" feature (tempo and section detection). |
| New (not in the web game) | Language switch English / German, **neural nets as vampires and AI partner** (they match our scripts and do not beat them, section 9), elite vampires and traits, wave events, wave-modifier chips (the **After Hour** rules). |
| Classic rules | The **Classic** rules preset (original rules) is no longer on `main`; it lives on branch `classic-rules`, tag `classic-final` (section 3.9). |
| Removed | All 3D models, shaders, the Neon/Bunker themes, the generated music and its tools. A test (`OriginalOnlyTests`) fails if any of it comes back. |

### Status per milestone (tags m12–m21)

Orchestrator: **Claude Opus 5.5**. Workers: **Claude Sonnet 5.5** (Haiku was not used; every task needed the large web source or Unity engineering).

| # | Milestone | Status | Tag | Models |
|---|---|---|---|---|
| 1 | Setup: repo (private then, public now), 3D branch archived, plan, presentation spec, parity table, capture runner | done | `m12` | Opus (setup, plan); Sonnet (capture runner, presentation spec, PARITY.md with 349 rows) |
| 2 | Assets: all images extracted, generated textures ported, music + 42 SFX rendered | done | `m13` | Sonnet (extraction, audio rendering) |
| 3 | 2D renderer + club (camera, decor, depth sorting, beams and lights); 3D removed | done | `m14` | Opus (camera, pixel-image layer); Sonnet (decor, lights) |
| 4 | Characters + effects (player, vampires, elites/traits, partner placeholder, boss, FX, numbers, shake) | done | `m15` | Sonnet (two workers) |
| 5 | UI 1:1 + new elements in his style + language/rules options | done | `m16` | Sonnet |
| 6 | Audio integration: tracks per tempo, Original Tempo, light sync, SFX | done | `m17` | Sonnet |
| 7 | Gameplay alignment: boss name Count 909, Classic preset, armchair one tile right | done | `m18` | Opus |
| 8 | Parity pass: pixel and audio comparison against the web game | done | `m19` | Sonnet |
| 9 | Own songs, polish, benchmark, Mac universal + WebGL builds | done | `m20` | Sonnet (own songs); Opus (benchmark, builds, Addressables fix) |
| 10 | Tests + this report (screenshots, parity chapter, PDF) | done | `m21` (set by the orchestrator after merge) | Sonnet (report worker) |

Worker/model log: `docs/archive/PROGRESS.md`. Decisions taken without asking: `docs/archive/ASSUMPTIONS.md` (A17–A26 and the own-songs notes).

## 2. Philipp's web game vs the Unity Original, side by side

**How it was measured.** `tools/original/` runs the web game headlessly (Playwright + Chromium) with a seeded random generator, a controllable clock and test-mode wave selection, and takes 1920×1080 screenshots of 19 scenes. The Unity build is started with the same scene (Classic preset, German, same seed) and screenshots it at the same size. `tools/original/parity_score.py` compares them. These captures were made before Classic was removed from `main`; the Classic preset and the Unity-side parity tooling now live on branch `classic-rules` (tag `classic-final`). The left picture below is always the **web game**, the right one **Unity**. Full comparisons including heat maps are in `docs/parity/compare/`.

**Scores** (`docs/parity/SCORES.md`). SSIM: 1.00 = identical. "UI" = only the HTML overlay pixels, "canvas static" = the 640×360 canvas without moving things (vampires, player, beams, effects).

| Scene | Full SSIM | UI SSIM | Canvas static SSIM | Comment |
|---|---|---|---|---|
| start screen | 0.839 | 0.831 | 0.974 | Unity has extra rows (language, rules, settings), so the block is centred differently |
| wave 1, 3 s | 0.834 | 0.742 | 0.952 | random vampire positions and lamps |
| wave 5 | 0.860 | 0.705 | 0.965 | same |
| boss wave 10 | 0.873 | 0.709 | 0.962 | banner animation timing |
| blackout (random lamps) | 0.712 | 0.689 | 0.718 | **not a rendering difference** (see below) |
| blackout (lamps frozen on both sides) | 0.847 | 0.677 | **0.998** | the canvas is identical |
| lights white (frozen) | 0.919 | 0.883 | 0.864 | |
| intermission | 0.913 | 0.840 | 0.981 | |
| shop (bar) | 0.904 | 0.904 | 0.982 | |
| level-up | 0.928 | 0.924 | 0.981 | |
| chest after boss / chest overlay | 0.848 / 0.938 | 0.711 / 0.938 | 0.968 / 0.967 | |
| game over | 0.924 | 0.920 | 0.977 | |
| win | 0.901 | 0.895 | 0.977 | |
| settings / pause | 0.810 | 0.800 | 0.979 | extra rows |
| test shop | 0.697 | 0.680 | 0.977 | |
| **mean of 19 scenes** | **0.842** | **0.788** | **0.949** | |

Reading the numbers: the **static canvas matches at 0.95**; the remaining difference is random content (see section 4). The blackout scene scores 0.71 in the random version only because each side picks different lamp targets and colours; with the lamps frozen the canvas scores **0.998**. The parity pass raised the mean full SSIM from 0.830 to 0.849 on the 16 original scenarios (Chrome paints CSS borders in whole pixels, dashed borders, shop card heights and stat-row pitch were the real differences found and fixed).

**Parity table.** `docs/archive/PARITY.md` lists 349 items of the web game (render, club, decor, lights, player, vampires, boss, effects, pickups, HUD, every screen, music, SFX, new elements): **316 done** (verified in screenshots or by reading the cited original lines), **26 differ** (reason given, section 4), **7 n/a** (dead code in the original: B/W strobe, boss "phase 2", the never-visible "E: Bar" prompt; touch HUD, error box; own-songs rows which were done later in milestone 9).

### 2.1 Screen by screen (left: web game, right: Unity; Classic preset, German)

**Start screen** (full SSIM 0.839)

![start](shots/parity_pairs/start_screen.jpg)

**Wave 1** (0.834) and **wave 5** (0.860). Vampire positions and light beams are random on both sides.

![wave1](shots/parity_pairs/wave1_3s.jpg)

![wave5](shots/parity_pairs/wave5_mid.jpg)

**Boss wave 10, "Welle 10 · COUNT 909"** (0.873)

![boss](shots/parity_pairs/boss_wave10.jpg)

**Blackout with the lamps frozen** (full 0.847, canvas 0.998)

![blackout](shots/parity_pairs/blackout_fixed.jpg)

**Intermission** (0.913)

![intermission](shots/parity_pairs/intermission.jpg)

**Bar shop** (0.904) and **level-up** (0.928)

![shop](shots/parity_pairs/shop_bar.jpg)

![levelup](shots/parity_pairs/level_up.jpg)

**Loot crate** (0.938)

![chest](shots/parity_pairs/chest_overlay.jpg)

**Game over** (0.924) and **win** (0.901)

![gameover](shots/parity_pairs/game_over.jpg)

![win](shots/parity_pairs/win.jpg)

**Pause / settings** (0.810) and **test shop** (0.697; the test shop is the original's cheat shop, opened with the test-mode button)

![settings](shots/parity_pairs/settings_pause.jpg)

![testshop](shots/parity_pairs/test_shop.jpg)

### 2.2 Audio parity

Source: `docs/parity/AUDIO_SCORES.md` (`tools/original/audio_score.py`). The reference is the offline render of his Web-Audio code; "Unity" is the same clip as the Unity importer decodes it. Similarity is a log-mel cosine (1.0 = identical).

| Kind | Clips | Mean similarity | Loudness difference | Length difference |
|---|---|---|---|---|
| music (acid 150, hardhouse 130, hardtechno 160, trance 140) | 4 | **0.9997** | ≤ 0.01 dB | 0 ms |
| sound effects | 42 | 0.986 (min 0.887, `ultready__B`) | ≤ 0.65 dB | 0 ms |
| **all** | **46** | **0.9863** | max 0.65 dB | max 0 ms |

The music comes through the importer essentially bit-exact. The few lower sound-effect scores are very quiet clips whose tails are dominated by Vorbis quantisation noise; level and length are unchanged, so nothing is missing or cut. An earlier Python re-creation of the sounds had been compared in `docs/archive/audio_parity.md` (similarity 0.90–0.99, but its peak levels were far off the original); that is why the exact render of his code is used now.

The sound of the game cannot be shown in a PDF; it was checked by the numbers above.

## 3. Screenshots of the planned changes in the Original look

All images are 1920×1080 from the built Mac app (`tools/report/capture_report_shots.sh`), **After Hour** rules, in `docs/shots/original/`. English on the left, German on the right.

### 3.1 Title and settings

| English | German |
|---|---|
| ![](shots/original/en_title.png) | ![](shots/original/de_title.png) |

The title screen has his difficulty buttons (tempo = difficulty: 130 / 140 / 150 / 160 BPM), his **Original tempo** button (his four tracks in random order, a new pick after every play-through, never the same twice in a row; the game tempo follows the track), **Choose own songs** and New run, laid out and centred exactly like his start screen. The only additions are the **Sprache / Language** row below it and a **hover hint**: with the mouse over a difficulty button, one muted line under the row says what it does to the vampires (Easy "10 % slower than normal" … Hard "20 % faster than normal"; Original tempo "The music sets the vampires' speed – it changes with every song"). Settings are in the pause menu (gear icon or Esc).

![](shots/original/de_title_hint.png)

The pause screen holds the settings (music and effects volume, "Choose songs", screen shake, light show, play solo, language, test mode), his item list on the left and the stat list on the right:

| English | German |
|---|---|
| ![](shots/original/en_pause.png) | ![](shots/original/de_pause.png) |

### 3.2 Early wave, late wave

Early wave (wave 3) with the AI partner next to the hero (the HUD shows partner life and the current order):

| English | German |
|---|---|
| ![](shots/original/en_hud_early_wave3.png) | ![](shots/original/de_hud_early_wave3.png) |

Late wave (wave 33, god mode so the bot survives): many more vampires, elites and traits.

| English | German |
|---|---|
| ![](shots/original/en_late_wave33.png) | ![](shots/original/de_late_wave33.png) |

### 3.3 Elites and all traits

`-afterhourShowcase` lines up every vampire type, normal and elite (scale 1.35, gold outline): raver, glowstick raver, tank (bouncer) and thrower. Traits are shown by tint and effects: armoured = steel, fast = warm tint with red/blue after-images, regenerating = green sparks, splitter = violet, bloodlink = pulsing red floor ring, shielded = cyan bubble ring.

| English | German |
|---|---|
| ![](shots/original/en_elites_traits.png) | ![](shots/original/de_elites_traits.png) |

### 3.4 Wave events

**Blackout** (waves 7, 17, 27, 37): the lights go out except the strobes and the vampires' eyes.

| English | German |
|---|---|
| ![](shots/original/en_blackout_wave7.png) | ![](shots/original/de_blackout_wave7.png) |

**Rush** (waves 13, 23, 33, 39: spawn interval ×0.6, speed ×1.15) and **tank wave** (16, 26, 36: tank weight ×5):

| Rush, wave 23 | Tank wave, wave 16 |
|---|---|
| ![](shots/original/en_rush_wave23.png) | ![](shots/original/en_tank_wave16.png) |

### 3.5 Intermission with wave-modifier chips

After wave 24 the panel shows what the next wave brings as chips (tougher vampires, harder bites, faster vampires, elite vampires, special traits). Shop `[E]` and Next wave `[Space]` are his buttons.

| English | German |
|---|---|
| ![](shots/original/en_intermission_chips.png) | ![](shots/original/de_intermission_chips.png) |

### 3.6 Partner

The AI partner is a **cyan palette swap of the hero sprite** with a small "AI" tag over its head and a cyan floor ring; the HUD shows `Partner 80 / 80` and the current order `[F] [G] [H]` (visible in the HUD screenshots above). Philipp has to draw the real sprite (section 4.3).

### 3.7 Boss "Count 909", loot crate, shop, level-up

| Boss, wave 10 (English) | Boss, wave 10 (German) |
|---|---|
| ![](shots/original/en_boss.png) | ![](shots/original/de_boss.png) |

| Loot crate (English) | Loot crate (German) |
|---|---|
| ![](shots/original/en_chest.png) | ![](shots/original/de_chest.png) |

| Bar shop (English) | Bar shop (German) |
|---|---|
| ![](shots/original/en_shop.png) | ![](shots/original/de_shop.png) |

| Level-up (English) | Level-up (German) |
|---|---|
| ![](shots/original/en_levelup.png) | ![](shots/original/de_levelup.png) |

### 3.8 Game over and win

| Game over (English) | Win (English) |
|---|---|
| ![](shots/original/en_gameover.png) | ![](shots/original/en_win.png) |

### 3.9 Classic rules (moved to their own branch)

The **Classic** rules preset (Philipp's original rules: 20 + 2 × wave vampires, unlocks at 11 / 21 / 31, no elites, traits, events or partner) has been removed from `main`. After Hour is the only rule set there. Classic is kept unchanged on branch **`classic-rules`** (tag **`classic-final`**), together with its tests (`ClassicPresetTests`, the Classic armchair check) and the Unity half of the parity tooling (`ParityTour`, `-afterhourPreset classic`, `tools/original/parity_score.py`) and the balance probe that compared both rule sets.

## 4. Remaining differences and why

### 4.1 Differences to the web game (27 "differs" rows in PARITY.md)

| Difference | Why | Rows |
|---|---|---|
| **Random content is not identical**: decor scatter (litter, posters, stickers, crates), lamp targets and colours per beat, vampire positions, shop and level-up offers | The web game uses `Math.random`; Unity uses the seeded arena generator, and the presentation has its own generator so it never changes the simulation. Same asset sets and counts, different positions. This is the main reason the full-frame SSIM stays around 0.85. | D02–D15, L02, L08–L11 |
| **Crates are not solid.** In the web game the 1–2 beer crates per wave at the left/bottom edge block movement; in Unity they are only drawn. | Their positions come from the presentation's random generator; making them solid would need simulation-side randomness and a geometry change. The rectangles are exposed in `OriginalDecor.CrateBlocks` for a later change (A24). | D15 |
| Shards use the `bbroken_N` frames | The original references a frame that does not exist and Phaser draws its missing-texture box. We kept the intended look (A23). | R11 |
| Weapon label shows **[R]** instead of **[Q]** | In Unity R swaps weapons; F/G/H are the partner orders, so the weapon key moved (A6). | H02 |
| Effects volume default **100 %** (web: 35 %) | His effect clips are rendered at his volume 100 %; the slider shows the saved value. | G02 |
| Banner animation timing, crosshair position, "best wave" line | The web capture runs the CSS animation on real time under a fake clock; the capture has no mouse pointer; the best wave depends on the save. Not visible differences in play. | H12, P34 |
| Settings (pause) centred differently | Its new rows (language, own songs, play solo) make the block taller. The start screen keeps his centring; the language row hangs below his rows without moving them. | – |
| **Traits have no text labels**, no endless-damage indicator | Traits are shown only by tint and effects on the vampires. | Y16, Y18 |
| Dead code in the original is not shown: B/W strobe, boss "phase 2", "E: Bar" prompt; `levelup` sound is silent | These never appear in the web game either (A23, A25). | L18, B22, P35 |
| Touch controls not ported | Desktop only. | H16 |

### 4.2 Decisions taken without asking (docs/archive/ASSUMPTIONS.md)

| # | Decision |
|---|---|
| A17 | `main` has one presentation, `Original`; the 3D version is archived on `3d-brawl-stars`. |
| A18 | 640×360 render texture, point filter, FIT letterbox (not forced to whole-number steps; at 1920×1080 and 2560×1440 it is whole-number anyway); Gamma colour space. |
| A19 | Font Cascadia Mono (SIL OFL). His CSS stack starts with `ui-monospace`, which is SF Mono on a Mac and may not be redistributed; Cascadia Mono is the first redistributable family of his stack and is what Windows shows. |
| A20 | The boss is **Count 909** again (the 3D run had called him Bvici). |
| A21 | Classic preset (original rules, German, no partner); later removed from `main`, kept on branch `classic-rules` (tag `classic-final`). |
| A22 | The armchair moves one floor tile (32 px) to the right in the After Hour rules so the gaps to the sofa and pillar stay walkable. |
| A23, A25 | Original quirks: dead code not shown, silent `levelup`, shards, invisible strobe. |
| A24 | Crates drawn but not solid; decor has its own seeded generator. |
| A26 | Audio: only his tracks and sounds; the music never stops after the first run starts; Original Tempo; a few Unity-only sounds (partner, elite spawn, shield break, split, XP pickup, hover) are our own and level-matched. |
| Own songs | 1:1 maths port of his tempo and section detection; desktop folder dialog; not persisted (like the original). |

### 4.3 What Philipp needs to draw

Everything new is a placeholder built from his own sprites; each can be replaced **without a code change** by saving a PNG as `Assets/_Project/Art/Original/Sprites/<key>.png` and running `Tools > AfterHour > Build Original Sprite Library`. Full list with sizes and style rules: [`docs/ART_TODO_PHILIPP.md`](ART_TODO_PHILIPP.md). Summary (32×32, transparent, hard pixel edges, hero-like front view, feet at the bottom):

| Priority | Sprite | Today |
|---|---|---|
| 1 | `partner_pistol.png` (optional `partner_katana.png`) | cyan palette swap of `player_pistol` plus an "AI" tag |
| 2 | `raver_elite.png`, `raver_glow_elite.png`, `raver_tank_elite.png`, `raver_thrower_elite.png` | normal vampire scaled 1.35 with a 1 px gold outline |
| 3 | `trait_shield.png`, `trait_armoured.png`, `trait_bloodlink.png` (64×20), `px_green.png`, `px_violet.png` (2×2) | tints, rings and tinted sparks |
| 4 | `bullet_partner.png` (4×2), `px_gold.png` (2×2) | his bullet / spark, tinted |

Only `partner_pistol` is wired in the code today; the other keys are agreed names and need one `if (OriginalSprites.Has(key))` line each when the art exists.

## 5. Tests, benchmark, known limits

### 5.1 Test results

Run on 2026-12-29 on the Mac (Unity 6000.0.66f1) on the final code, after the code review fixes (commit a53f33e, merged as 14cb191).

| Suite | Result | What it covers |
|---|---|---|
| EditMode | **188 / 188 passed** | economy, shop, stats, XP · waves, bands, events, elites, traits · player · boss · partner · localization EN/DE (every key in both languages) · audio sidecars, beat maths, clip index, original music and SFX present · ML contract and independent arenas · vampire rules hold for every brain · our network runner = the trained model · armchair gaps stay walkable · Original-only guard (no 3D asset, shader or theme code, every extracted texture present) · own-songs analysis against the JS reference · character look rules · run rules: saved runs, test mode, wave jump, rerolls, auto-aim |
| PlayMode | **35 / 35 passed** | the bot plays waves, boss wave 10, death, same seed = same run, every ability · audio playback (music per tempo, light sync, SFX events) · boss choreography visuals · Original UI (HUD, overlays, language) · character visuals · shell smoke test · the game is driven by the neural nets by default, by the scripts when switched off · menus between waves, shop buttons, autoplay leaves the player's save alone |
| Autoplay | works | `-afterhourAutoplay` lets the bot play the built game; `-afterhourUiTour` captures every screen; also `-afterhourShowcase`, `-afterhourStartWave n`, `-afterhourGod`, `-afterhourShots dir`, `-afterhourShotEvery s`, `-afterhourLang de\|en` |
| Parity | see section 2 | 19 scenes scored (tooling now on branch `classic-rules`), 46 audio clips scored |
| WebGL | runs at 60 fps with the neural nets | wave 1 in headless Chrome, wave 29 in a visible Chrome window (section 5.2) |

The six Classic tests (5 in `ClassicPresetTests`, 1 armchair check) moved to branch `classic-rules`; all other tests are unchanged.

### 5.2 Benchmark

Wave 29, 1920×1080, MacBook with M3 chip, bot player. The new runs lasted 30 s each with about 40 vampires alive on average:

| Version | Mode | Average fps | 1 % low |
|---|---|---|---|
| Mac app, before the neural nets | vSync on (60 Hz) | **59.4** | 30.1 |
| Mac app, before the neural nets | vSync off | **1655** | 337 |
| Mac app, neural nets on (2026-12-28) | vSync on (60 Hz) | **58.3** | 29.8 |
| Mac app, neural nets on (2026-12-28) | vSync off | **1828** | 384 |
| Browser (Chrome 159, visible window), neural nets on (2026-12-28) | browser refresh (60 Hz) | **60.0** | 56.4 |

One run each, so differences of about 1 fps may be chance; there is no sign that the neural nets slow the game down. The new Mac runs were on battery. The Chrome figures were measured from the page's own frame times, the Mac figures with `-afterhourBenchmark`.

The 1 % low of 30.1 with vSync on is **vSync quantisation**: an occasional missed refresh shows as a 33 ms frame. It also happens at wave 1 with five vampires (32.5), so it is not caused by the load. Uncapped the game runs at 1655 fps average and 337 fps 1 % low, so there is a very large reserve.

### 5.3 Known bugs and limits

| Item | Detail |
|---|---|
| Own songs: **pitch shifts with tempo** | Unity cannot time-stretch; when a song's BPM is changed to the run's BPM its pitch changes too. The web game keeps the pitch. |
| Own songs: **no dynamics compressor** | The original compresses own songs; here only the 4.8 kHz club low-pass is applied. |
| Own songs: **not in the browser build** | The buttons are disabled with a note. Formats the decoder rejects (e.g. flac/opus on some platforms) are skipped with the original's "can't play" message. Nothing is saved between sessions (like the original). |
| Saves from **older versions** load with full hero life | Runs saved since 2026-12-28 keep life, weapon, the marks on the floor and Original Tempo. |
| The original's **crates are visual only** | See section 4.1. |
| Randomness differs from the web game | See section 4.1; this also limits the parity scores. |
| Partner, elites and traits look like **placeholders** | See section 4.3. |
| Traits have no text labels | Only tint and effects. |
| Windows build **not yet started on a PC** | Built on the Mac on 2026-12-28 (x86-64, 45 MB zip); only the files were checked. The universal Mac app contains x86_64 and arm64. |
| Neural nets **not yet tested with people** | All results in section 9 come from a bot player. |
| **Difficulty is a cliff** | The test bot never dies in waves 1-7, but in about 70 % of the games in waves 16-23 and 87 % in waves 24-30. A balanced curve is the next goal, see section 9. |
| macOS "unsigned app" warning | First start: right-click → Open. |

## 6. How to play

### 6.1 Controls

| Key | Action |
|---|---|
| W A S D | move |
| Mouse | aim |
| Left mouse (hold) | attack (pistols / katana) |
| Right mouse | wave shot (Kick-Drum item) |
| Q | attack ability |
| Space | movement ability; in the intermission: next wave |
| R / mouse wheel | swap pistols ↔ katana |
| F / G / H | partner orders: follow / hold / focus my target |
| E | open or close the shop at the bar (intermission) |
| M | music on / off |
| Esc | pause (items, stats, settings) |

### 6.2 How a run works

- A run is **40 waves**: waves 1–20 last 30 s, waves 21–40 last 45 s. Every **10th wave** (10, 20, 30, 40) is a **boss wave against Count 909** and ends when he is dead (no timer).
- Killing vampires gives XP, ultimate charge and **Pfand tokens** (marks). Enough XP means a **level-up**: pick 1 of 4 upgrades.
- After each wave comes the **intermission**: no regeneration; walk around, press **E** at the bar for the **shop** (buy items, reroll), **Space** starts the next wave. After a boss a **loot crate** appears: walk into it and pick a new ability (Q or Space slot) or keep yours.
- Chips in the intermission show what the next wave brings: tougher vampires, harder bites, faster vampires, elites, traits, events.
- **Elites** (gold outline, ×2.5 HP, one random trait), **traits** (armoured, fast, shielded, regenerating, splitter, bloodlink) and **events** (blackout, rush, tank wave, glow party) get more common with the wave number. The **AI partner** fights with you.
- If you die: dance party, then New run / Settings / Main menu. After beating wave 40 you can **continue endlessly** (vampires get tougher every wave).

### 6.3 Settings

- **Title screen:** difficulty = tempo (Easy 130, Normal 140, Medium 150, Hard 160 BPM) or **Original tempo** (his four tracks in random order, a new pick after every play-through, the game tempo follows the track); hovering a button shows what it does to the vampires' speed; **Choose own songs**; New run / Continue; **Sprache / Language** (Deutsch, English; changes immediately). After Hour rules are the only rules (Classic: branch `classic-rules`).
- **Settings (pause menu, gear icon in the HUD):** music and effects volume, choose songs, screen shake, light show, play solo (no AI partner), AI vampires / AI partner (neural nets, on by default; off = scripted), language, test mode (his cheat shop).
- **Own songs:** "Choose songs" opens a folder dialog (Mac). The game measures each song's tempo, finds the quiet and loud parts and plays them as the music, with the light show following. If the dialog is unavailable, put songs in the folder `AfterHour Songs` in your Music folder.
- Language, tempo, volumes, best wave and the saved run are stored per device; the game starts in German on a German system, otherwise in English, and on Normal.

### 6.4 How teammates get the game

| Way | Works on | What to do |
|---|---|---|
| **Mac app** | every Mac (Apple Silicon and Intel) | get `Builds/dist/AfterHour-mac-universal.zip` (**53 MB**), unzip, right-click `AfterHour.app` → **Open** → **Open** (first start only, the app is unsigned) |
| **Browser (WebGL)** | Windows, Mac, Linux, desktop browsers | get `Builds/dist/AfterHour-webgl.zip` (**29 MB**), unzip, run `python3 -m http.server 8000` in the folder (Windows: `py -m http.server 8000`), open <http://localhost:8000>, click once so the music starts. `?autoplay=1` lets the bot play (demo). No own songs in the browser. |
| **Unity project** | Mac / Windows with Unity | install Git LFS, clone the repo, open with Unity 6000.0.66f1, open `Assets/_Project/Scenes/Game.unity`, press Play |

The zips are not in git (`Builds/` is ignored). Build them with `tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMacUniversal` and `...BuildWebGL`, then `tools/package.sh`. Details: [`docs/PLAYING.md`](PLAYING.md).

**The repo is public**: anyone can clone it, and only pushing needs a collaborator invite. The browser version is online on GitHub Pages: <https://mohamadbachrouche.github.io/after-hour/> (branch `gh-pages`). Ready-made Windows, Mac and browser zips are attached to the GitHub release `playtest-2`.

## 7. Where the 3D version lives

The previous 3D "Brawl Stars" version (Quaternius models, toon shader, Neon and Bunker club styles, generated techno, the report of the first run) is kept unchanged:

- branch **`3d-brawl-stars`**, tag **`3d-final`** (both pushed to GitHub).

Run it from source:

```bash
git fetch
git checkout 3d-brawl-stars
```

or keep both versions side by side in a second folder:

```bash
git worktree add ../after-hour-3d 3d-brawl-stars
```

Then open that folder in Unity Hub with Unity **6000.0.66f1** (Git LFS must be installed) and open `Assets/_Project/Scenes/Game.unity`. To rebuild its Mac app:

```bash
tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac
```

The result is `Builds/Mac/AfterHour.app` inside that checkout. Its own documentation, including the old report, is in that branch's `docs/`.

## 8. Credits and licences

Details in `CREDITS.md`. All art, music and sound effects are **Philipp's** (extracted from, or rendered from, his web game). Font: Cascadia Mono (Microsoft, SIL OFL 1.1). Phaser 4.2.1 (MIT) is used only by the capture and comparison harness in `tools/original/`, not by the game. No third-party models, fonts or audio libraries are in `main`.

## 9. Neural nets as enemies and teammates (December 2026)

**Every vampire and the AI partner in the game are played by neural networks** that we trained ourselves on a MacBook Air M3 (the boss is
scripted). Full story with method and mistakes: **`docs/ML_RESULTS.md`**; every training run: `docs/archive/ML_HISTORY.md`; commands: `ml/README.md`. In Settings either role can be
switched back to the scripted version.

![What the two networks see and decide](ml/network_io.svg)

**Method.** Two small networks (two hidden layers of 256 neurons) first learn by **imitation** from our hand-written AI (DAgger: the
network plays, the teacher says what it would have done), then **reinforcement learning** (Unity ML-Agents: MA-POCA for the
vampire team, PPO for the partner) tries to improve them. Test games decide, not the training reward: the versions after reinforcement learning were not measurably better, so the game uses the imitated networks.
The game runs the networks with our own C# code, so it needs no ML package and works in the browser.

![Imitation, reinforcement learning, test games](ml/training_pipeline.svg)

**Result: the networks match our scripts and do not beat them.** The neural vampires are slightly less dangerous than the scripted ones (the player dies in 38 % ±2 of the test games, all scripted: 41 % ±1; compared within the same start waves 4 points less, z = -3.7). The neural partner keeps the player alive about as well as the scripted one (43 % ±2, within the noise; 44 % vs 44 % when it gets orders), with about a fifth fewer kills, and it **obeys orders**: told to hold, it stays within 12 px of the spot (script: 10 px).

![How often the player dies](ml/evaluation.png)

| Setup | Games | Player dies | z | Waves 1-7 | 8-15 | 16-23 | 24-30 | Partner kills / game |
|---|---|---|---|---|---|---|---|---|
| All scripted | 4,136 | 41 % ±1 | – | 0 % | 13 % | 73 % | 86 % | 31.5 |
| Neural partner | 720 | 43 % ±2 | +1.0 | 0 % | 20 % | 74 % | 88 % | 25.3 |
| Neural vampires | 912 | 38 % ±2 | -1.5 | 0 % | 12 % | 67 % | 77 % | 33.0 |
| **Both neural (the game)** | 904 | **41 % ±2** | +0.4 | 0 % | 17 % | 71 % | 88 % | 25.6 |

| With random orders | Games | Player dies | z | Hold: distance to the spot | Focus: damage on the target |
|---|---|---|---|---|---|
| Scripted partner | 840 | 44 % ±2 | – | 10 px | 65 % |
| Neural partner | 704 | 44 % ±2 | 0.0 | 12 px | 55 % |

Measured on 29 and 30 December 2026 with the current game, 8,216 games. A bot plays the hero; start waves 1-30, ten random seeds (four for the neural partner alone and the orders); ± one standard error; |z| > 2 is a real difference to the scripted game. The z in the table compares plain averages; within the same start waves it is -3.7 for the neural vampires, +1.9 for the neural partner and +0.7 for both.

![Player deaths by start wave](ml/by_wave.png)

Neural and scripted games get dangerous at the same waves. The test before the code review fixes
(25 December, four of the ten seeds) gave nearly the same numbers, but 93 % of those games ran exactly the same again; the independent check is the six new seeds.
Reinforcement learning on top of the imitation made no measurable difference, so the networks are as good as their teacher, not better.

**What went wrong first.** An earlier version of this report claimed vampires that kill the player in 88 % of the games "through teamwork" and a
partner level with the script. Checking those results showed that

- the vampires **exploited a missing rule**: the bottle cooldown existed only in the scripted brain, so the network threw 4-5 times too often;
  with the rule enforced they were weaker than the script (21 % player deaths instead of 42 %);
- the **evaluation was unfair and drifted** (it changed the bot player too, always used the same seed, and timers were not reset between runs);
  measured fairly, that partner was clearly worse than the script (57 %);
- the **imitation was broken**: ML-Agents divides movement outputs by 3, its own imitation ignores that, so copied agents learned to
  move at a third of the speed.

![The December networks, measured fairly](ml/correction.png)

All three are fixed and covered by tests. The lesson we would pass on: an agent optimises what you measure, not what you mean, and a
surprisingly good result is a reason to look for a bug.

**All 22 training runs.** 13 before the review of 24 December that found these mistakes, 9 after it. Only the two green ones are in the game.

![All 22 training runs and what came after each](ml/timeline.png)

![Reward during training](ml/learning_curves.png)

A rising reward did not mean a better network: the reward of partner v11 rose during its training (from about 5.3 to 7.1), and it still played worse than v10. That is why only test games decide.

**Next goal: a balanced game (30 December, simulator only).** The networks in the game are copies of the script, and only 3 % of our 139 M training steps could have made them
better. We also changed what "better" means: not the strongest network, but a game that is neither too easy nor too hard. We built a simulator that runs the real game
rules without Unity and trained two new networks in it. **They are not in the game yet**, the player in these tests is a bot, and the target numbers are a placeholder until the team agrees.

![Player deaths by start wave: script, vampire network and target](ml/balance.png)

| Player dies in waves | 1-7 | 8-15 | 16-23 | 24-30 | Mean distance to the target |
|---|---|---|---|---|---|
| Target (**placeholder**, not agreed yet) | 5 % | 15 % | 30 % | 45 % | – |
| Script | 0 % | 18 % ±2 | 69 % ±3 | 87 % ±2 | 22 points |
| Vampire network with difficulty setting | 0 % | 8 % ±2 | 32 % ±3 | 44 % ±3 | 4 points |
| The same + new partner network | 0 % | 6 % ±1 | 45 % ±3 | 46 % ±3 | 8 points |

1,024 games per setup; ± one standard error (the lines in the chart: 95 % range).

- **Vampires with a difficulty setting:** one network, set from easy to hard per wave. It comes much closer to the target than the script, but it is not stronger than the script,
  and nobody dies in waves 1-7 at any setting.
- **A partner that chooses its own position:** 42.7 kills per game instead of 31.3 (2,080 games each); the player dies just as often (42 %).

**Attack slots** (rule since 20 December, `docs/archive/ASSUMPTIONS.md` A27): at most 4 melee vampires may attack the player at once (3 per partner), the rest
have to stay back, whichever brain they have.

## Appendix: reproducing this report

```bash
AH_PROJECT=<checkout that has Builds/Mac> tools/report/capture_report_shots.sh
uv run --with pillow python tools/report/make_pairs.py
uv run --with markdown python tools/report/render_report.py
```

The first command captures `docs/shots/original/`, the second builds the side-by-side pictures from `docs/parity/`, the third writes `docs/REPORT.html` and `docs/REPORT.pdf`.

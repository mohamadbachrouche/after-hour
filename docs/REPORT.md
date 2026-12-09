# After Hour – Unity port: final report

*HTW Berlin · Unternehmenssoftware capstone · built 8–9 December 2026 · Unity 6000.0.66f1 (URP) · public repo `mohamadbachrouche/after-hour`*

---

## 1. Summary

The web game *After Hour* (Phaser 3, ~5,200 lines) was rebuilt as a Unity 6 game. It has the same rules and numbers, the late-game changes from the brief, an AI partner, 3D "Brawl Stars"-style graphics in **two selectable club styles** (colourful *Neon* and dark *Bunker* techno), synthesised club music with three tracks per style, English and German, and prepared but disabled ML-Agents code paths. It runs as a macOS app (`Builds/Mac/AfterHour.app`). The autoplay bot plays it end to end, through waves, shop, level-ups, chest, boss, game over, win and endless.

| # | Milestone (brief §4) | Status | Tag |
|---|---|---|---|
| 1 | Setup, repo, docs, PORT_PLAN | **done** | m1 |
| 2 | Core gameplay (greybox) | **done** | m2 |
| 3 | Shared config, wave modifiers, elites, traits | **done** | m3 |
| 4 | Abilities, chests, boss Bvici, win, endless, pause | **done** | m4 |
| 5 | AI partner (scripted, F/G/H) | **done** | m5 |
| 6 | Localization EN/DE (Unity Localization) | **done** | m6 |
| 7 | Graphics pass (characters, club, lighting/VFX, UI, props) | **done**, later extended with a second style (§2) | m7 |
| 8 | Audio (club music, SFX) | **done**: 24 music loops (2 styles × 3 tracks × 4 tempos) + 43 SFX (§3). Stretch goal "own MP3 + drop detection" not done | m8 |
| 9 | ML preparation (disabled) | **done** | m9 |
| 10 | Polish, performance, macOS build | **done** | m10 |
| 11 | Testing + report | **done** | m11 |

**Size.** About 19,600 lines of C# (of which about 2,500 are the frozen Neon art copies), plus about 2,100 lines of tests (§8). There are 8 JSON config files, 375 localization keys in EN and DE, 7 character models (plus a procedural vampire look in Bunker) and 24 music loops.

**Tests.** 123 EditMode tests and 20 PlayMode tests, all green. There are 0 compiler warnings in our code.

**What was added after the first overnight build** (and is part of this report):

- A second visual style, **Bunker (techno)**, which is now the default. The original look is kept as **Neon (original)**; only its vampires were re-dressed (long clothes + cloaks). Both can be chosen in Settings at any time, also in the middle of a run (§2).
- Three music tracks per style, each at four tempos (§3).
- A shared UI restyle between the two styles (§2.4).
- A post-run menu with New run, Settings and Main menu (§4.2).
- Vampires in both styles dressed like vampires: long trousers, long sleeves and a cloak with a high collar (§2.3).
- Slider controls in Settings for language, club style and track (§4.2).
- A browser (WebGL) build and a universal Mac app so teammates can play on their own devices (§12).
- A fix for a silent-build bug and an audio probe to prove the build is not silent (§9).

---

## 2. Two club styles

### 2.1 The idea

The game is set in a Berlin techno club, but the first overnight build looked like a colourful arcade: rainbow LED floor, purple and green ravers, a red robot tank. It reads well and feels like *Brawl Stars*, but it is not what a techno club looks like. A second version was made to look like a real Berlin warehouse. Instead of replacing the first, both were kept: the original look stays available, and two complete styles show that the art layer is really separated from the simulation (design rule: logic never depends on art).

| | **Neon (original)** | **Bunker (techno)** – default |
|---|---|---|
| Place | colourful arcade club | Berlin warehouse: board-formed concrete, steel, chain-link fence, black speaker stacks |
| Light | rainbow LED floor, moving coloured lights | red and white light only, haze, strobes, desaturated colour grade |
| Vampires | coloured ravers in long sleeves and trousers (purple, neon-green with glowsticks, orange thrower), each with a dark cloak lined in its neon colour | chalk-white skin, black and blood-red clothes, scalloped capes with red lining (procedural), collars, fangs, glowing eyes |
| Tank | big bouncer in a neon-red jacket (humanoid body, widened) | a bouncer in a long coat on the humanoid body |
| Music | Trance, Hard house, Acid | Warehouse, Deep, Industrial |
| Feel | "Brawl Stars" arcade | dark, hard, club night |

The simulation, balance, controls, UI layout and all numbers are identical in both styles. Only meshes, materials, lights, post-processing, props and music differ.

### 2.2 Theme architecture

- **`Core/ThemePrefs`** holds the choice. It is presentation-only: only art, UI and audio code read it, never the simulation. The value is stored in PlayerPrefs under `afterhour.theme` (`neon` or `bunker`). The command line `-afterhourTheme neon|bunker` overrides the preference, which is how the screenshots and tests pick a style.
- **Four art entry points** dispatch on the theme: `CharacterModels`, `ClubArtModule`, `FxModule` (lighting, post-processing, VFX) and `PropVisualFactory`. Each one calls either the Bunker implementation or the frozen Neon copy. The music player and the Settings screen read the theme too, to pick the track set.
- **Neon is a frozen copy.** The 8 art files that the Bunker restyle changed (character models, club builder, textures and animator, lighting, post-processing, VFX, props) were copied from commit `027b323` (the overnight build) into `…/Neon/` folders with the namespace suffix `…Neon`. They are not edited any more, so the original look cannot drift. Everything else (simulation, UI logic, localization) is shared.
- **Live switch.** In Settings, "Club style" can be changed at any time. `ArtDirector.Detach()` removes the art observers of the old style, `GameRoot.RebuildArt()` builds the new club, characters, lights and props, and the music set is swapped. The run continues while this happens, because art only listens to events. The Unity render settings (fog, ambient light, post-processing profile) are restored between the two themes, so no setting leaks from one style into the other.
- **Tests.** PlayMode `ThemeTests` build the arena under both styles and check club, lighting, music set and vampire capes for each; a third test switches the style twice in the middle of a run and checks that the run keeps going with exactly one set of visuals.

### 2.3 Side by side

The same moments are captured once per style. Left: Neon, right: Bunker.

| Neon (original) | Bunker (techno) |
|---|---|
| ![Neon title](shots/report2/neon_title.png) *Title screen* | ![Bunker title](shots/report2/bunker_title.png) *Title screen* |
| ![Neon early wave](shots/report2/neon_hud_early_wave3.png) *Wave 3: player, AI partner and the first ravers* | ![Bunker early wave](shots/report2/bunker_hud_early_wave3.png) *Wave 3: the same situation* |
| ![Neon late wave](shots/report2/neon_hud_late_wave33.png) *Wave 33: late game, all vampire types, elites* | ![Bunker late wave](shots/report2/bunker_hud_late_wave33.png) *Wave 33: the same wave* |
| ![Neon blackout](shots/report2/neon_blackout_wave27.png) *Wave 27, blackout moment* | ![Bunker blackout](shots/report2/bunker_blackout_wave27.png) *Wave 27, blackout moment* |

**Vampire types.** In both styles the four types and their elites are told apart by silhouette first and colour second. The showcase mode lines them up, hypnotised so they dance: front row raver, glowstick raver, tank, thrower; back row the elite of each, bigger with a gold outline and aura.

| Neon (original) | Bunker (techno) |
|---|---|
| ![Neon vampire types](shots/report2/neon_vampire_types.png) *Purple raver, neon-green glowstick raver, red bouncer tank, orange thrower; all in long clothes with cloaks lined in their neon colour* | ![Bunker vampire types](shots/report2/bunker_vampire_types.png) *Chalk-skinned vampires in black and red with capes; the tank is a bouncer in a long coat* |

**Boss Bvici** (wave 10, fight 1: vinyl discs, boss bar and boss HUD visible):

| Neon (original) | Bunker (techno) |
|---|---|
| ![Neon boss](shots/report2/neon_boss_bvici.png) | ![Bunker boss](shots/report2/bunker_boss_bvici.png) |

### 2.4 Shared UI style

Both styles use the same UI, restyled to sit "between neon and bunker": graphite panels, magenta-red and cyan accents, and the chunky Lilita One font, kept from the first build. Rarity colours (common, rare, epic, legendary) stay recognisable on the dark panels. Layout and behaviour are the same in both styles; only the world behind the UI changes.

| Role | Colour | Used for |
|---|---|---|
| Panel | graphite `#2B2E38`, darker steel `#16171F` | menus, cards, HUD frames |
| Overlay | `#07080C` at 90 % (game over with a red cast, win with a teal cast) | full-screen screens |
| Primary button | red-magenta `#ED215C` | Start, Next wave, Back, New run |
| Secondary button | dark steel `#40454F` with a cyan strip `#33E0FF` | Settings, Shop, Style, Track |
| Toggle on / off | teal `#0A9988` / grey `#4D4D52` | Screen shake, Light show, Play solo |
| Edges | magenta `#FF3880`, cyan `#33E0FF` | thin neon edge on panels and bars |
| Unchanged | gold, health red, XP green, ability blue, rarity colours | semantic HUD values |

---

## 3. Music

Each style has **three tracks**, and every track exists at **all four difficulty tempos** (130, 140, 150, 160 BPM), so there are 6 × 4 = **24 seamless loops** (OGG Vorbis). The player chooses the *track* in Settings. The difficulty chooses the *tempo* version. Switching style, track or difficulty swaps the loop instantly; the new loop starts from its first bar.

| | Track 1 | Track 2 | Track 3 |
|---|---|---|---|
| **Bunker (techno)** | **Warehouse** – peak-time techno, the default | **Deep** – deep, hypnotic techno | **Industrial** – hard, dark industrial techno |
| **Neon (original)** | **Trance** | **Hard house** | **Acid** |

The four difficulty levels use 130, 140 (default), 150 and 160 BPM. The loops have groove, breakdown (no kick) and drop sections, which the club lights follow. The Neon set is the overnight sound of the first build, now offered as three tracks.

**How the music was made and checked.** All music is synthesised offline with numpy (`tools/audio/make_audio.py` for Bunker, `tools/audio/make_audio_neon.py` for Neon; shared DSP in `tools/audio/dsp.py`). Because nobody could listen during the unattended work, a script checks every loop numerically (`tools/audio/analyse_music.py`):

- a kick on every beat in groove and drop sections, and no kick in breakdowns;
- loudness about −10 LUFS (Bunker) and −11 LUFS (Neon, level-matched in the game by +1.5 dB);
- seamless loop: the end of the file continues into the start without a click or a jump in level.

A final check on the built game is the **audio probe** (`-afterhourAudioProbe`), which logs the loudness of the real output mix every 2 seconds (§9).

---

## 4. Screenshots

All images are 1920×1080 from the built app, captured automatically by `-afterhourUiTour`, `-afterhourAutoplay` and `-afterhourShowcase` (how: `docs/report_shotlist.md`). Each screen that looks different in the two styles is shown in both. The world behind the UI differs; the UI itself is the same.

### 4.1 Run screens

| Neon (original) | Bunker (techno) |
|---|---|
| ![Neon HUD](shots/report2/neon_hud_wave1.png) *HUD: life, level/XP, weapon, partner and orders, wave, timer, Pfand tokens, Space/Q ability buttons with cooldowns* | ![Bunker HUD](shots/report2/bunker_hud_wave1.png) *The same HUD* |
| ![Neon level-up](shots/report2/neon_levelup.png) *Level-up: 4 upgrade cards in rarity colours, reroll* | ![Bunker level-up](shots/report2/bunker_levelup.png) *Level-up* |
| ![Neon shop](shots/report2/neon_shop.png) *The bar (shop): 4 items with rarity, stats, price, reroll* | ![Bunker shop](shots/report2/bunker_shop.png) *The bar* |

Screens that are the same in both styles are shown once, in Bunker:

| | |
|---|---|
| ![Intermission](shots/report2/bunker_intermission_modifiers.png) *Intermission after wave 24, showing the modifiers of wave 25 (more HP, damage, speed, elites, traits)* | ![Chest](shots/report2/bunker_chest.png) *Chest after a boss: swap the Q or Space ability, or keep* |
| ![Pause stats](shots/report2/bunker_pause_stats.png) *Pause: stats sheet* | ![Win](shots/report2/bunker_win.png) *Win screen after wave 40, with the option to continue in endless mode* |

### 4.2 Settings and game over

Settings now contain: music and SFX volume, screen shake, lights, difficulty, "Play solo" and three **slider controls**:

- **Language**: English | Deutsch
- **Club style**: Neon | Bunker
- **Track**: the three tracks of the active style

Every option is visible on the slider. The player drags the knob left or right and it snaps to the nearest option, or clicks an option directly. The control (`UI/UiOptionSlider.cs`) scales to many options: with about ten languages it switches to a compact mode (current name on the knob, dots for the rest), so more languages can be added later without a new UI. The title screen uses the same control for the language.

| Neon (original) | Bunker (techno) |
|---|---|
| ![Neon settings](shots/report2/neon_settings.png) *Settings with the sliders on Neon and the Neon tracks* | ![Bunker settings](shots/report2/bunker_settings.png) *Settings with the sliders on Bunker and the Bunker tracks* |
| ![Neon game over](shots/report2/neon_gameover.png) *Game over with the wave reached and the best wave* | ![Bunker game over](shots/report2/bunker_gameover.png) *Game over* |

**After a run** (game over or win) the screen offers three buttons: **New run**, **Settings** (difficulty, club style, track) and **Main menu**. This way the style, track and difficulty can be changed between two runs without going back to the title screen.

### 4.3 German

The whole game is available in German, and the language switches immediately. The German original item names are kept in the shop.

| | | |
|---|---|---|
| ![DE title](shots/report2/bunker_title_de.png) *Startbildschirm* | ![DE settings](shots/report2/bunker_settings_de.png) *Einstellungen mit Clubstil und Musikstück* | ![DE shop](shots/report2/bunker_shop_de.png) *Die Bar mit den Original-Itemnamen* |

---

## 5. Architecture

![Architecture](architecture.svg)

**Main design decisions, in plain language:**

1. **The simulation keeps the original pixel units.** The arena is 640×360 "web pixels", and speeds are in px/s, exactly as in the Phaser code. The 3D world is just a view: 1 px = 5 cm, so the club is 32×18 m. Every number in `docs/PORT_PLAN.md` (with line references into the web game) can therefore be checked 1:1 against `Assets/_Project/Config/*.json`.
2. **Body + brain.** A *body* (PlayerBody, VampireBody, BossBody, PartnerBody) enforces the rules: speed, HP, cooldowns, collision. A *brain* only decides and returns a small command struct (`PlayerCommand`, `VampireCommand`, …). Swapping a brain never changes the rules. The human brain, the scripted brains, the test bot and a future neural network all plug into the same `Brain` slot. Only `HumanInputBrain` reads the keyboard and mouse.
3. **Everything lives in an `Arena`.** Each Arena has its own config, seeded random generator, event hub, roster of entities, services and run state. Nothing in the simulation is static, so several arenas run side by side (the training scene has 8). Features install themselves via `[ArenaInstaller]` methods (player, waves, run flow, boss, partner, ML), so the game scene, the tests and the training arena are set up identically.
4. **Deterministic fixed-step simulation.** The arena ticks at 60 Hz in a fixed order (entities by kind, then systems), with its own lightweight 2D collision (boxes and circles) instead of PhysX. The same seed gives the same run (tested), at any `Time.timeScale`.
5. **The presentation only listens.** Art, UI, audio, camera and VFX subscribe to arena events and read state; they never write simulation state. The art layer builds a `Visual` child per entity from `VisualKey`. If a model is missing, a coloured primitive appears. The graphics pass was done by independent *art modules* (characters, club, lighting/VFX, props), each in its own folder. Because of this separation a second complete art style (§2) could be added without touching the simulation: the same entities get a different `Visual` child depending on the club style.
6. **One shared config.** All numbers live in JSON: spawn formula, wave bands, elites, traits, events, enemy stats, 72 items, 13 upgrades, boss, abilities and partner. Tuning never needs code, and the ML trainer uses the same files.
7. **Damage in one place.** `Combat.cs` ports `damageEnemy`, `killEnemy` and `blast`: multipliers, crits, lifesteal, knockback, burn and rewards. Every weapon, ability, item and the partner go through it.

Docs: `docs/ARCHITECTURE.md` (developer view), `docs/PORT_PLAN.md` (every system and number of the web game), `docs/ASSUMPTIONS.md` (decisions taken alone), `docs/ML_CONTRACT.md`.

---

## 6. Changes compared with the web version

| Area | Web game | Unity port |
|---|---|---|
| Max vampires alive | 20 + 2 × wave | **10 + 1 × wave** (`waves.json`: `maxAliveBase`, `maxAlivePerWave`) |
| Type unlocks | thrower 11, tank 21, glowstick 31 | **thrower 6, tank 14, glowstick 22** |
| Late-game upgrades | HP ×1.629 every 10 waves only | **wave bands** (below), elites, traits, wave events, on top of the original HP steps |
| Rewards | XP / Pfand per kill as listed | **XP ×1.15, Pfand ×1.2**, ramped in from ×0.85 of that at wave 1 to full at wave 12; elites ×3 |
| Endless | +5 % enemy damage per wave | + **6 % HP per wave**, elite chance +0.5 %/wave (max 50 %), events repeat every 10 waves |
| Boss name | "Count 909" | **Bvici** (config `displayName`) |
| Weapon swap | F / wheel | **R** / wheel (F/G/H are partner orders) |
| AI partner | – | **new** (below) |
| Graphics | pixel art, 2D | 3D toon-shaded models, fixed 55° camera, dynamic club lighting, VFX, bloom |
| Languages | German | **English + German** (Unity Localization, switch at any time) |

**Wave bands** (`waves.json → bands`):

| Waves | HP × | Damage × | Speed × | Elite chance | Trait chance | Extra weight for special types |
|---|---|---|---|---|---|---|
| 1–5 | 1.00 | 1.00 | 1.00 | 0 | 0 | – |
| 6–10 | 1.15 | 1.00 | 1.00 | 0 | 0 | – |
| 11–15 | 1.30 | 1.10 | 1.00 | 4 % | 5 % | – |
| 16–20 | 1.45 | 1.15 | 1.03 | 6 % | 8 % | tank/thrower ×1.3 |
| 21–25 | 1.60 | 1.25 | 1.05 | 8 % | 12 % | ×1.3–1.5 |
| 26–30 | 1.80 | 1.35 | 1.08 | 11 % | 18 % | ×1.6–1.8 |
| 31–35 | 2.00 | 1.45 | 1.10 | 14 % | 25 % | ×2.0 |
| 36–40 | 2.25 | 1.60 | 1.12 | 18 % | 32 % | ×2.2 |
| 41+ (endless) | 2.25 + 6 %/wave | 1.60 + 5 %/wave | 1.12 | 20 % (+0.5 %/wave) | 40 % | ×2.5 |

**Elites** have scale 1.35, HP ×2.5, damage ×1.25, speed ×1.05 and rewards ×3, plus one random trait. They get a gold outline and aura.

**Traits**, with the wave from which each unlocks:

- **armoured** (11): −40 % damage taken.
- **fast** (11): speed ×1.35.
- **shielded** (14): the first hit is absorbed.
- **regenerating** (18): +4 % max HP per second.
- **splitter** (21): splits into 2 children with 40 % HP on death.
- **bloodlink** (25): heals vampires within 60 px for 1.5 HP/s.

**Wave events:**

- **blackout:** waves 7, 17, 27 and 37. The lights go out every 8th beat except the strobes and the eyes.
- **rush:** waves 13, 23, 33 and 39. Spawn interval ×0.6, speed ×1.15, groups +1.
- **tank wave:** waves 16, 26 and 36. Tank weight ×5.
- **glow party:** waves 24 and 34. Glowstick weight ×5.

In endless mode all events repeat every 10 waves. The intermission screen shows the next wave's band, events and unlocks as coloured chips.

**Balancing the economy (brief §3.2).** `Tools > AfterHour > Balance Probe` (`docs/balance_probe.md`) lets the bot play waves 1–30 twice. One run uses the original rules (cap 20+2w, original unlocks, no bands, no elites, rewards ×1). The other uses the new rules. Both use 3 seeds and keep the player alive. The probe compares level-ups and Pfand earned.

- The first guess, ×1.6 XP and Pfand, gave +26 % levels and +60 % Pfand. Elites and the earlier tank and thrower unlocks already raise the reward per kill.
- After calibration, at wave 30 the new rules give **40.7 vs 41.3 levels (−2 %)** and **1,873 vs 1,885 Pfand (−1 %)**, so the number of level-ups and shop purchases is the same as in the original.
- The new rules have only about 64 % as many kills late in the game, but each kill is worth more.
- Waves 25–40 are clearly harder: the vampires have 1.6–2.25× HP and 1.25–1.6× damage, with elites, traits and events on top. In the original these waves only had the ×1.629 HP step.

**AI partner (new).**

- **Body and weapon:** a SWAT-style hero with its own pistol and HP. HP is 80 + 4/wave, damage 2 + 1 every 5 waves, cooldown 0.42 s, range 150 px.
- **Scripted brain:** it follows the player 30–70 px away, behind them relative to the nearest threat. It steps back from vampires and targets the best threat in line of sight, scored by distance to itself plus half the distance to the player.
- **Orders:** **F** follow, **G** hold position, **H** focus (shoot the vampire closest to the mouse when H was pressed).
- **Death:** it respawns 15 s after going down, at the latest at the next wave start.
- **Settings:** it can be switched off with "Play solo".


---

## 7. ML preparation (disabled)

**What exists:**

- **`AfterHour.ML.Contract`** (always compiled, no ML-Agents types):
    - `ObservationBuilder` per role, with fixed-size, normalised float vectors: vampire 45, boss 46, partner 99, player 96 floats.
    - `ActionDecoder`, which maps actions to the command structs.
    - `RewardSpec` / `RewardTracker`, which compute rewards from arena events.
    - `TrainingArena` + `TrainingConfig`, which loop runs forever with the bot.
    - Covered by 11 EditMode tests, including a test that 4 arenas evolve independently and that the same seed gives the same result.
- **`AfterHour.ML`** (only with the scripting define **`AFTERHOUR_ML`**):
    - `VampireAgent`, `BossAgent`, `PartnerAgent` and `PlayerAgent`, each an ML-Agents `Agent` that also implements the matching brain interface. The heuristic is the scripted brain.
    - `MLBrainInstaller`, which swaps the brains of spawned entities.
    - Compiled and tested with the define on (in a copy of the project). The real project keeps it **off**, so the game always runs with scripted brains.
- **Training scene:** `Assets/_Project/Scenes/Training.unity`, with 8 arenas in a grid, different seeds, no UI and no audio. It is built by `Tools > AfterHour > Build Training Scene`.
- **Configs:** PPO configs in `ml/config/{vampire,boss,partner,player}.yaml`, with `ml/README.md`.
- **Packages:** ML-Agents 4.0.0 + Inference Engine 2.4.1 are installed and compile.

**Action spaces:**

- **vampire:** 2 continuous (move) + discrete throw.
- **boss:** 2 continuous (move) + discrete attack choice (none, discs, scratch, bass, crowd).
- **partner:** 4 continuous (move, aim) + discrete fire.
- **player:** move, aim, fire, Space, Q, swap.

**Episodes** end on player death, win, N waves cleared (default 3) or a time limit (180 s). Full index-by-index tables are in `docs/ML_CONTRACT.md`.

**To start training:**

1. Run `Tools > AfterHour > ML > Enable ML define`.
2. Install Python ML-Agents matching package 4.0 (`ml/README.md`).
3. Build or open the Training scene and set `UseMl` on the training prefab (menu `…/Toggle UseMl in training prefab`).
4. Run `mlagents-learn ml/config/vampire.yaml --run-id=vampire_01`, then press Play.
5. Put the resulting `.onnx` into the `MLModels` asset to play against the trained brain. Nothing has been trained.


---

## 8. Test results

| Suite | Result | What it covers |
|---|---|---|
| EditMode | **123 / 123 passed** | wave formula + bands + events + elites/traits (16) · stats, armour, XP curve, shop prices, rerolls, offers, interest, Pfand loss (41) · player helpers (12) · boss math (9) · partner (10) · audio sidecars/beat math, all 24 music loops (44.1 kHz stereo, length = sidecar) and the audio clip index (12) · localization: every key in EN + DE, every code key exists, Unity tables = CSV (10) · ML contract + independent arenas (11) |
| PlayMode | **20 / 20 passed** | bot plays waves 1–3 with shop + level-ups (93 kills, level 4) · boss wave 10 spawns and is beaten, chest follows · death → game over · same seed = same run · each ability: hypnose freezes, mist teleports + slows, subwoofer / ult / surf damage, bats bite, dash invulnerable · shell smoke test · **OptionSliderTests** (drag to a stop, click to jump, real pointer events, relabel, 10-option compact mode) · **ThemeTests**: for both club styles the club, lighting, music set and the vampire cloaks (now in both styles) are built correctly, and the style can be switched |
| Autoplay | works | `-afterhourAutoplay` lets the bot play the built game (it also handles level-up, shop, chest, next wave and endless). `-afterhourUiTour` captures every screen. `-afterhourShowcase` lines up all types and elites. `-afterhourStartWave n`, `-afterhourGod`, `-afterhourShots dir`, `-afterhourTheme neon\|bunker`, `-afterhourAudioProbe` |
| Music analysis | works | `tools/audio/analyse_music.py` checks all 24 loops: kick on every beat in groove and drop, no kick in breakdowns, about −9 LUFS, seamless loop |
| Build | works | `Builds/Mac/AfterHour.app` (Apple Silicon, ~111 MB) starts and plays in both styles; no errors in the player log |

The **regression test for the silent build** (`LibraryIndexesEveryClip`) fails if the audio clip index is empty or misses a clip (§9).

**Benchmark** (built app, 1920×1080, MacBook Air M3, all effects on; `-afterhourBenchmark file.json`):

| Style | Scene | Avg fps | 1 % low | Vampires alive |
|---|---|---|---|---|
| Neon | Wave 1, vSync off | **787** | **494** | 4 |
| Neon | Wave 29, vSync off | **331** | **230** | 40 |
| Neon | Wave 1, vSync on, screen on, window in front | **59.9** | **47.8** | 4 |
| Neon | Wave 29, vSync on, screen on, window in front | **59.9** | **46.9** | 41 |
| Neon | Wave 29, vSync on, window in background | 48.4 | 12.0 | 40 |
| Bunker | Wave 29, vSync off | **234** | **151** | 39 |
| Bunker | Wave 29, vSync on, screen on, window in front | **59.8** | **44.6** | 40 |

The real frame cost is about 3 ms at wave 29. With the screen on and the game as the front window, it holds 60 fps from wave 1 to wave 29 (40 s runs, 2,400 frames each). The ~12 fps dips seen in the first overnight run only happen when the window sits behind another app, because macOS then throttles its presentation. Bunker costs more per frame than Neon (about 4.3 ms against 3 ms at wave 29, mostly the haze sheets and the extra light beams), but both hold 60 fps with vSync on. All numbers are in `docs/bench/`.

**Run it yourself:**

```bash
tools/test.sh EditMode
```

```bash
tools/test.sh PlayMode
```

```bash
tools/run_app.sh 60 -afterhourAutoplay -afterhourStartWave 29 -afterhourNoVsync -afterhourBenchmark /tmp/b.json
```

```bash
tools/run_app.sh 30 -afterhourAutoplay -afterhourTheme bunker -afterhourAudioProbe
```

---

## 9. Problems, known bugs, manual steps

**The silent build.** After the first report, the user started the built game and heard nothing. Cause: the file `Resources/AudioLibrary.asset`, which lists every audio clip, had been saved **empty**. An import hook rebuilt the list in the middle of an import, before the clips could be loaded, and the empty result was committed. Fix:

- the rebuild is deferred and never saves an incomplete list;
- the build script rebuilds the list and aborts if it is empty;
- the EditMode test `LibraryIndexesEveryClip` checks that every clip is in the list;
- `-afterhourAudioProbe` logs the RMS and peak of the real output mix every 2 s. In the built app it reads RMS 0.13–0.24 with peaks up to 0.68, so the build is audible.

**Problems solved during development:**

- **Usage limits.** All parallel workers stopped at the same time; an hourly scheduled check-in plus resumed workers continued the run. `docs/PROGRESS.md` holds the exact state for any fresh session.
- **Stale git worktrees.** Some worker worktrees started from the first commit, so the brief now begins with `git merge --ff-only main`.
- **URP shaders stripped in the player build.** Materials created from `Shader.Find` came out pink or crashed, so materials are now cloned from Resources templates.
- **TextMesh Pro resources in batch mode.** `ImportPackage` doesn't run before `-quit`, so the scene builder unpacks the package itself.
- **Unity Localization tables in the build.** These need Addressables content, so the build script now builds it first. A CSV fallback stays in place.
- **glTFast job-safety exception on skinned models in batch import.** Fixed by turning the jobs debugger off during import.
- **Balance.** The first reward multipliers were far too generous; this was found and fixed with the balance probe.
- **Performance investigation:**
    - Changes: MSAA off with FXAA, 1 shadow cascade, max 4 lights per object, a character-model pool (no instantiation mid-wave) and a cap on floating damage numbers per frame.
    - The remaining dips were traced with profiler markers to macOS throttling a background window, not to the game.
- **Keeping the old look.** The Bunker restyle changed 8 art files in place. To keep the original, they were frozen as copies under `…/Neon/` (from commit `027b323`) and the live switch had to restore the render settings between themes, otherwise fog and post-processing of one style leaked into the other.

**Known bugs and limitations:**

- **Tank visuals in Neon.** The Neon tank uses the Quaternius zombie model scaled up; it reads as "big red brute" but looks blocky up close. The Bunker tank is a bouncer on the humanoid body.
- **No real sprint animation for bats/mist.** The player plays roll/cast clips instead.
- **Darkroom invisibility** has no transparent look, because the toon shader is opaque.
- **Saving.** A saved run restores items, level, Pfand and abilities, but not hero HP (full HP on continue) or Pfand lying on the floor.
- **Intermission interest.** The amount of interest earned is not shown as its own line (the token total is shown).
- **Language and style preferences** are stored in PlayerPrefs, so the screenshot tours change them. Switch them in Settings if needed.
- **Music was verified by measurement, not by ear.** The loops were designed and checked by script (§3). A human listening pass is still open.
- **Not done:**
    - The stretch goal of loading your own MP3s with beat/drop detection.
    - A Windows build (optional in the brief).
    - Mixamo animations; the Quaternius CC0 clips are used instead, see below.

**By hand:**

- **Mixamo (optional).** The characters already have CC0 animations (idle, run, shoot, slash, roll, hit, death, wave/clap); dancing is procedural on the beat. If you want Mixamo clips (e.g. a real dance), see `docs/MIXAMO.md`. Mixamo files must stay in the git-ignored folder `Assets/_Project/ThirdParty/Mixamo/` because of their licence.
- **macOS Gatekeeper.** The app is not signed. On first start, right-click → Open, or run `xattr -dr com.apple.quarantine Builds/Mac/AfterHour.app`.
- **`Builds/` is not in git.** Rebuild with the command in §10.

---

## 10. How to play

**Launch the app:** open `Builds/Mac/AfterHour.app`. To rebuild it:

```bash
tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac
```

**Pick the style from the command line (optional):** add `-afterhourTheme neon` or `-afterhourTheme bunker` when starting the app.

**Open in the Editor:** use Unity Hub → Add → the repo folder (Unity 6000.0.66f1). Open `Assets/_Project/Scenes/Game.unity` and press Play. If the scene or config ever looks out of date, run `Tools > AfterHour > Build Game Scene`.

| Key | Action |
|---|---|
| W A S D | move |
| Mouse | aim |
| Left mouse (hold) | attack with the current weapon (pistols / katana) |
| Right mouse | Kick-Drum wave shot (with that item) |
| R / mouse wheel | swap pistols ↔ katana |
| Space | movement ability (dash / bats / mist / crowdsurf); in the intermission: next wave |
| Q | attack ability (ult pressure wave / subwoofer / hypnosis) |
| E | open/close the bar (shop) in the intermission |
| F / G / H | partner: follow / hold position / focus my target |
| Esc | pause (stats, items, settings, quit run) |
| M | music on/off |

The club style (Neon or Bunker) and the music track are chosen in **Settings** (title screen, pause menu, and the post-run screen) and can be changed at any time, also during a run.

**How a run works:**

- **Waves.** There are 40 waves. Waves 1–20 last 30 s and waves 21–40 last 45 s. Vampires enter in groups through the four EXIT doors; a green flash on the sign warns you 1 s before.
- **Rewards.** Kills give XP, ult charge and sometimes Pfand tokens (walk over them or let the magnet pull them in).
- **Intermission.** Between waves your regeneration heals you and interest is paid on saved Pfand. Choose your level-up cards, then press **E** for the bar: 4 items, reroll for 5 → 7 → 9 … Pfand. Tokens still lying around when a wave ends partly vanish (40 %).
- **Boss Bvici.** He fights every 10 waves:
    - fight 1: vinyl discs;
    - fight 2: adds the scratch dash;
    - fight 3: adds the bass drop (hide behind a pillar);
    - fight 4: adds the crowd call.
    - After fights 1–3 he flees to his coffin and a **chest** lets you swap your Q or Space ability. After wave 40 he turns to stone and you win; then you can continue in **endless** mode.
- **Difficulty is tempo.** 130/140/150/160 BPM picks the tempo version of your chosen music track and makes the vampires walk and throw 10 % slower or up to 20 % faster.
- **Club style and music.** Settings has the sliders "Club style" (Neon | Bunker) and "Track" (three per style). The change applies immediately; a run in progress continues.
- **After a run.** When you die or win, the screen offers **New run**, **Settings** (difficulty, club style, track) and **Main menu**.
- **Language.** The English | Deutsch slider is on the start screen and in Settings and switches instantly.

**Tips:**

- Dash *through* trouble; you are invulnerable while dashing.
- Ravers and tanks only hurt on contact, so kite them in circles.
- Kill throwers early; their bottle lands where you are walking.
- Hypnosis plus the katana is a strong combo against crowds.
- Watch the intermission chips: "Rush" and "Tank wave" call for different builds.
- In blackout waves follow the red eyes.
- Tell the partner to **hold (G)** at a pillar during boss fights, and use **focus (H)** on elites.


---

## 11. Assets and licences

| Asset | Source | Licence |
|---|---|---|
| 7 character models with animations (Business Man, SWAT, Hoodie Character, Punk, Adventurer, Zombie, Man in Suit) | Quaternius via poly.pizza | CC0 1.0 |
| Lilita One font | Juan Montoreano, Google Fonts | SIL OFL 1.1 |
| Club environments (Neon and Bunker), props, VFX, UI sprites and icons, posters, textures, procedural vampire cloaks and long-clothes mesh split | procedural, made for this project | own work |
| Toon shader, FX shader | written for this project | own work |
| Music (24 loops: Bunker Warehouse / Deep / Industrial, Neon Trance / Hard house / Acid, each at 130/140/150/160 BPM, OGG Vorbis) and 43 SFX | synthesised offline with numpy by `tools/audio/make_audio.py` and `make_audio_neon.py` (SFX: the web game's WebAudio synths, `make_sfx.py`) | own work |

Details are in `CREDITS.md`. No paid assets and no Mixamo files are in the repository.

---

## 12. How teammates can play the game on their own devices

The game is single-player and runs entirely on the player's computer. There is no server to host, so "hosting" means putting a copy of the game where a teammate can get it. There are four ways; the full step-by-step guide is in `docs/PLAYING.md`.

| Way | Works on | What the teammate does |
|---|---|---|
| **1. Mac app (zip)** | every Mac (Apple Silicon and Intel) | unzip `AfterHour-mac-universal.zip`, right-click `AfterHour.app` → **Open** → **Open** (only the first time, the app is not signed) |
| **2. Browser (WebGL)** | Windows, Mac, Linux; Chrome, Edge, Firefox, Safari | open the hosted page, or unzip `AfterHour-webgl.zip`, run `python3 -m http.server 8000` in that folder (Windows: `py -m http.server 8000`) and open `http://localhost:8000`; click once so the music may start |
| **3. Unity project** | Mac or Windows with Unity | install Git LFS, clone, open in Unity Hub with Unity 6000.0.66f1, open `Assets/_Project/Scenes/Game.unity`, press **Play** |
| **4. Windows .exe** | Windows | someone with the *Windows Build Support (Mono)* module runs **Tools → AfterHour → Build Windows** and shares the zipped `Builds/Windows` folder |

**Making the shareable files.** On the Mac that has the project:

```bash
tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMacUniversal
tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildWebGL
tools/package.sh
```

This writes `Builds/dist/AfterHour-mac-universal.zip` (about 80 MB) and `Builds/dist/AfterHour-webgl.zip` (about 75 MB). Share them through any file sharing the team already uses (university cloud, OneDrive, a USB stick). They are not in git because `Builds/` is ignored.

**Hosting the browser version online (optional).** The WebGL folder is a static website, so any static host works:

- **itch.io**: new project → kind "HTML" → upload `AfterHour-webgl.zip` → tick "This file will be played in the browser". The page can stay private (draft or restricted) and only be shared with the team.
- **GitHub Pages**: free because the repo is public, but `Builds/` is not in git, so publish the WebGL files from a separate repository or a `gh-pages` branch.

The browser version accepts `?autoplay=1` (the bot plays by itself, useful for a demo on a projector) and `&theme=neon` or `&theme=bunker`.

**Getting the source.** The GitHub repository `mohamadbachrouche/after-hour` is public, so anyone can clone it; teammates who push changes are added as collaborators (GitHub → Settings → Collaborators). Audio, fonts and 3D models are stored with Git LFS, so install it once (`git lfs install`) before cloning.

**What was tested.** The Mac app (Apple Silicon) was played by hand and by the bot. The universal app contains both architectures (`lipo -info`: x86_64 arm64). The browser build was served with `python3 -m http.server` and played in a browser (title, new run, wave 1, sound effects, no console errors; `docs/shots/webgl/`). Its frame rate in a visible browser window and the Windows build were not measured here: this Mac's Unity has no Windows module.

---

## Appendix: who built what (orchestrator + workers)

The main session (Claude Opus 5.5) planned the architecture and wrote the Core: arena, roster, events, combat, run state, stats and config schema. It also did the integration, balancing, performance work, tests, screenshots and this report. Implementation was done by **Claude Sonnet 5.5 workers** in parallel git worktrees:

- PORT_PLAN
- player
- vampires + waves
- run flow + economy
- boss
- partner
- shell/UI greybox
- audio (first music set, SFX)
- localization
- characters + toon shader
- club environment
- lighting/VFX
- UI style
- props
- ML prep
- second round: Bunker club and lighting, vampire redesign, Bunker and Neon music sets, UI restyle, this report

Haiku was not used: every task needed reading the large web game or Unity engineering, so Sonnet was the safer choice. The full log is in `docs/PROGRESS.md`; decisions taken without asking are in `docs/ASSUMPTIONS.md` (A13 and A14 describe the music and the two styles).

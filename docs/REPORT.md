# After Hour – Unity port: overnight report

*HTW Berlin · Unternehmenssoftware capstone · built 8–9 December 2026 · Unity 6000.0.66f1 (URP) · private repo `after-hour`*

---

## 1. Summary

The web game *After Hour* (Phaser 3, ~5,200 lines) was rebuilt as a Unity 6 game. It has the same rules and numbers, the late-game changes from the brief, an AI partner, 3D "Brawl Stars"-style graphics, synthesised club music, English and German, and prepared but disabled ML-Agents code paths. It runs as a macOS app (`Builds/Mac/AfterHour.app`). The autoplay bot plays it end to end, through waves, shop, level-ups, chest, boss, game over, win and endless.

| # | Milestone (brief §4) | Status | Tag |
|---|---|---|---|
| 1 | Setup, repo, docs, PORT_PLAN | **done** | m1 |
| 2 | Core gameplay (greybox) | **done** | m2 |
| 3 | Shared config, wave modifiers, elites, traits | **done** | m3 |
| 4 | Abilities, chests, boss Bvici, win, endless, pause | **done** | m4 |
| 5 | AI partner (scripted, F/G/H) | **done** | m5 |
| 6 | Localization EN/DE (Unity Localization) | **done** | m6 |
| 7 | Graphics pass (characters, club, lighting/VFX, UI, props) | **done** | m7 |
| 8 | Audio (4 synthesised club tracks, 43 SFX) | **done** (stretch goal "own MP3 + drop detection" not done) | m8 |
| 9 | ML preparation (disabled) | **done** | m9 |
| 10 | Polish, performance, macOS build | **done** | m10 |
| 11 | Testing + report | **done** | m11 |

**Size.** About 16,400 lines of C# gameplay and presentation code, plus 1,950 lines of tests. There are 8 JSON config files, 364 localization keys in EN and DE, 7 character models and 4 music loops.

**Tests.** 123 EditMode tests and 12 PlayMode tests, all green. There are 0 compiler warnings in our code.

---

## 2. Screenshots

All images are 1920×1080 from the built app. They were captured automatically by `-afterhourUiTour`, `-afterhourAutoplay` and `-afterhourShowcase` (see §6).

### Start screen (English / German)
![Start screen EN](shots/report/en_title.png)
*Start screen: logo, difficulty as tempo (130/140/150/160 BPM), language toggle, settings.*

![Start screen DE](shots/report/de_title.png)
*The same screen in German; the language switches immediately.*

### Gameplay
*(These gameplay captures show the German HUD: the language preference was set to German by the German screenshot tour that ran just before.)*

![Early wave](shots/report/game_early_wave3.png)
*Wave 3: the player (black coat and sunglasses) with the AI partner (SWAT, blue), ravers coming in from the exits, the moving club lights and the LED dance floor. Bvici is DJing at the booth.*

![Late wave](shots/report/game_late_wave33.png)
*Wave 33: the late game, with all four vampire types, elites and traits. Up to 10 + wave vampires are alive at once.*

![Late wave 27](shots/report/game_late_wave27.png)
*Wave 27 is a blackout wave: every 8th beat the lights go out except the strobe and the vampires' eyes. Tanks (big red), throwers (orange) and glowstick ravers (green) are visible, with a gold-outlined elite at the bottom left.*

![Vampire types and elites](shots/report/game_vampire_types_elites.png)
*Showcase mode. The front row has the four vampire types: raver (purple hoodie), glowstick raver (neon green), tank (big red) and thrower (orange, with a bottle). The back row has the elite of each type: bigger, brighter, gold outline and aura. They are hypnotised, so they dance.*

![Boss fight](shots/report/game_boss_bvici.png)
*Boss Bvici, fight 2 (wave 20): boss bar, boomerang vinyl discs and the scratch-dash telegraph line.*

### Run screens (English)
| | |
|---|---|
| ![HUD](shots/report/en_hud_wave1.png) *HUD: life, level/XP, weapon, partner + orders, wave, timer, Pfand tokens, Space/Q ability buttons with cooldowns.* | ![Level-up](shots/report/en_levelup.png) *Level-up: 4 upgrade cards in rarity colours, reroll.* |
| ![Intermission](shots/report/en_intermission_modifiers.png) *Intermission after wave 24, showing the modifiers of wave 25 (more HP, damage, speed, elites, traits).* | ![Shop](shots/report/en_shop.png) *The bar (shop): 4 items with rarity, stats, price, reroll.* |
| ![Chest](shots/report/en_chest.png) *Chest after a boss: swap the Q or Space ability, or keep.* | ![Boss HUD](shots/report/en_boss_hud.png) *Boss wave HUD.* |
| ![Pause](shots/report/en_pause_stats.png) *Pause: stats sheet.* | ![Pause items](shots/report/en_pause_items.png) *Pause: owned items.* |
| ![Settings](shots/report/en_settings.png) *Settings: music/SFX volume, screen shake, lights, language, difficulty, "Play solo".* | ![Game over](shots/report/en_gameover.png) *Game over screen with the wave reached and best wave.* |
| ![Win](shots/report/en_win.png) *Win screen after wave 40, with the option to continue in endless mode.* | |

### Run screens (German)
| | |
|---|---|
| ![DE intermission](shots/report/de_intermission_modifiers.png) *Zwischenpause mit Modifikatoren der nächsten Welle.* | ![DE shop](shots/report/de_shop.png) *Die Bar mit den Original-Itemnamen.* |
| ![DE level-up](shots/report/de_levelup.png) *Level-Up-Karten.* | ![DE settings](shots/report/de_settings.png) *Einstellungen.* |

---

## 3. Architecture

![Architecture](architecture.svg)

**Main design decisions, in plain language:**

1. **The simulation keeps the original pixel units.** The arena is 640×360 "web pixels", and speeds are in px/s, exactly as in the Phaser code. The 3D world is just a view: 1 px = 5 cm, so the club is 32×18 m. Every number in `docs/PORT_PLAN.md` (with line references into the web game) can therefore be checked 1:1 against `Assets/_Project/Config/*.json`.
2. **Body + brain.** A *body* (PlayerBody, VampireBody, BossBody, PartnerBody) enforces the rules: speed, HP, cooldowns, collision. A *brain* only decides and returns a small command struct (`PlayerCommand`, `VampireCommand`, …). Swapping a brain never changes the rules. The human brain, the scripted brains, the test bot and a future neural network all plug into the same `Brain` slot. Only `HumanInputBrain` reads the keyboard and mouse.
3. **Everything lives in an `Arena`.** Each Arena has its own config, seeded random generator, event hub, roster of entities, services and run state. Nothing in the simulation is static, so several arenas run side by side (the training scene has 8). Features install themselves via `[ArenaInstaller]` methods (player, waves, run flow, boss, partner, ML), so the game scene, the tests and the training arena are set up identically.
4. **Deterministic fixed-step simulation.** The arena ticks at 60 Hz in a fixed order (entities by kind, then systems), with its own lightweight 2D collision (boxes and circles) instead of PhysX. The same seed gives the same run (tested), at any `Time.timeScale`.
5. **The presentation only listens.** Art, UI, audio, camera and VFX subscribe to arena events and read state; they never write simulation state. The art layer builds a `Visual` child per entity from `VisualKey`. If a model is missing, a coloured primitive appears. The graphics pass was done by independent *art modules* (characters, club, lighting/VFX, props), each in its own folder.
6. **One shared config.** All numbers live in JSON: spawn formula, wave bands, elites, traits, events, enemy stats, 72 items, 13 upgrades, boss, abilities and partner. Tuning never needs code, and the ML trainer uses the same files.
7. **Damage in one place.** `Combat.cs` ports `damageEnemy`, `killEnemy` and `blast`: multipliers, crits, lifesteal, knockback, burn and rewards. Every weapon, ability, item and the partner go through it.

Docs: `docs/ARCHITECTURE.md` (developer view), `docs/PORT_PLAN.md` (every system and number of the web game), `docs/ASSUMPTIONS.md` (decisions taken alone), `docs/ML_CONTRACT.md`.

---

## 4. Changes compared with the web version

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

## 5. ML preparation (disabled)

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

## 6. Test results

| Suite | Result | What it covers |
|---|---|---|
| EditMode | **123 / 123 passed** | wave formula + bands + events + elites/traits (16) · stats, armour, XP curve, shop prices, rerolls, offers, interest, Pfand loss (41) · player helpers (12) · boss math (9) · partner (10) · audio sidecars/beat math/files/clip index (12) · localization: every key in EN + DE, every code key exists, Unity tables = CSV (10) · ML contract + independent arenas (11) |
| PlayMode | **12 / 12 passed** | bot plays waves 1–3 with shop + level-ups (93 kills, level 4) · boss wave 10 spawns and is beaten, chest follows · death → game over · same seed = same run · each ability: hypnose freezes, mist teleports + slows, subwoofer / ult / surf damage, bats bite, dash invulnerable · shell smoke test |
| Autoplay | works | `-afterhourAutoplay` lets the bot play the built game (it also handles level-up, shop, chest, next wave and endless). `-afterhourUiTour` captures every screen. `-afterhourShowcase` lines up all types and elites. `-afterhourStartWave n`, `-afterhourGod`, `-afterhourShots dir` |
| Build | works | `Builds/Mac/AfterHour.app` (Apple Silicon, ~111 MB) starts and plays; no errors in the player log |

**Benchmark** (built app, 1920×1080, MacBook Air M3, all effects on; `-afterhourBenchmark file.json`):

| Scene | Avg fps | 1 % low | Vampires alive |
|---|---|---|---|
| Wave 1, vSync off | **787** | **494** | 4 |
| Wave 29, vSync off | **331** | **230** | 40 |
| Wave 1, vSync on, window in front | 59.9 | 47.8 | 4 |
| Wave 29, vSync on, window in front | 59.9 | 46.9 | 41 |
| Wave 29, vSync on, window in background | 48.4 | 12.0 | 40 |

The real frame cost is about 3 ms at wave 29. With the game as the front window and the screen on, it holds 60 fps from wave 1 to wave 29 (40 s runs, 2,400 frames each). The ~12 fps dips seen in the first overnight run only happen when the window sits behind another app, because macOS then throttles its presentation. All numbers are in `docs/bench/`.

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

---

## 7. Problems, known bugs, manual steps

**Problems solved during the night:**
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

**Known bugs and limitations:**
- **Tank visuals.** The tank uses the Quaternius zombie model scaled up; it reads as "big red brute" but looks blocky up close.
- **No real sprint animation for bats/mist.** The player plays roll/cast clips instead.
- **Darkroom invisibility** has no transparent look, because the toon shader is opaque.
- **Saving.** A saved run restores items, level, Pfand and abilities, but not hero HP (full HP on continue) or Pfand lying on the floor.
- **Intermission interest.** The amount of interest earned is not shown as its own line (the token total is shown).
- **Language setting.** The screenshot tours set the language preference, which is stored in PlayerPrefs. Switch it on the start screen if needed.
- **Not done:**
  - The stretch goal of loading your own MP3s with beat/drop detection.
  - A Windows build (optional in the brief).
  - Mixamo animations; the Quaternius CC0 clips are used instead, see below.

**By hand:**
- **Mixamo (optional).** The characters already have CC0 animations (idle, run, shoot, slash, roll, hit, death, wave/clap); dancing is procedural on the beat. If you want Mixamo clips (e.g. a real dance), see `docs/MIXAMO.md`. Mixamo files must stay in the git-ignored folder `Assets/_Project/ThirdParty/Mixamo/` because of their licence.
- **macOS Gatekeeper.** The app is not signed. On first start, right-click → Open, or run `xattr -dr com.apple.quarantine Builds/Mac/AfterHour.app`.
- **`Builds/` is not in git.** Rebuild with the command in §8.

---

## 8. How to play

**Launch the app:** open `Builds/Mac/AfterHour.app`. To rebuild it:

```bash
tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac
```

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
- **Difficulty is tempo.** 130/140/150/160 BPM picks the music and makes the vampires walk and throw 10 % slower or up to 20 % faster.
- **Language.** EN/DE is on the start screen and in Settings and switches instantly.

**Tips:**
- Dash *through* trouble; you are invulnerable while dashing.
- Ravers and tanks only hurt on contact, so kite them in circles.
- Kill throwers early; their bottle lands where you are walking.
- Hypnosis plus the katana is a strong combo against crowds.
- Watch the intermission chips: "Rush" and "Tank wave" call for different builds.
- In blackout waves follow the red eyes.
- Tell the partner to **hold (G)** at a pillar during boss fights, and use **focus (H)** on elites.

---

## 9. Assets and licences

| Asset | Source | Licence |
|---|---|---|
| 7 character models with animations (Business Man, SWAT, Hoodie Character, Punk, Adventurer, Zombie, Man in Suit) | Quaternius via poly.pizza | CC0 1.0 |
| Lilita One font | Juan Montoreano, Google Fonts | SIL OFL 1.1 |
| Club environment, props, VFX, UI sprites and icons, posters, textures | procedural, made for this project | own work |
| Toon shader, FX shader | written for this project | own work |
| Music (4 loops) and 43 SFX | synthesised offline by `tools/audio/make_audio.py` (music: four dark Berlin-warehouse techno presets, 130 deep / 140 peak-time / 150 acid / 160 industrial; SFX: the web game's WebAudio synths) | own work |

Details are in `CREDITS.md`. No paid assets and no Mixamo files are in the repository.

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
- audio
- localization
- characters + toon shader
- club environment
- lighting/VFX
- UI style
- props
- ML prep

Haiku was not used: every task needed reading the large web game or Unity engineering, so Sonnet was the safer choice. The full log is in `docs/PROGRESS.md`.

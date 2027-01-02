# PROGRESS – After Hour Unity port

**Last heartbeat:** 2027-01-02 (one best-wave record instead of two, a win at wave 40 now shows on the game-over screen; 192 EditMode + 36 PlayMode tests pass; before that, 2026-12-30: PR 1-4 merged, main 14cb191: 188 EditMode + 35 PlayMode tests pass; code review fixes in; Windows build script fixed; wave 29 with neural nets: Mac 58.3 fps vSync, Chrome 60.0 fps; browser version online at https://mohamadbachrouche.github.io/after-hour/ and release `playtest-2` (Windows, Mac, browser) are built from 14cb191; test games repeated on the current version, all training runs documented with charts, see `docs/ML_HISTORY.md`; next: start the Windows build on a real PC, play tests; 2026-12-30: why the nets do not beat the script measured with the new `tools/headless` simulator, see its README; vampire network with a difficulty setting trained there, deaths per wave 4 points from the assumed target instead of 22 with the script; not in the game yet)

# >>> Neural nets by default (branch `neural-by-default`, 2026-12-24/25) <<<
| # | Step | Status |
|---|---|---|
| 1 | Throw cooldown/range/visibility and the slot ring moved from the scripted brain into `VampireBody` + tests | done |
| 2 | Evaluation fixed: only the tested role is swapped, fresh seeds, equal episodes per arena, timers reset per run | done |
| 3 | Vampires: imitation with the correct action scale (`vampire_c1`), RL on top not better | done, in the game |
| 4 | Partner with F/G/H orders: imitation (`partner_c1`), RL on top not better | done, in the game |
| 5 | Neural nets on by default (own runner `PolicyNet`, also in the browser) | done |
| 6 | `ML_RESULTS.md`, REPORT section 9 + PDF corrected | done |

**Repeated 29/30 December on the current version** (`docs/ml/data/eval_after_fixes.md`, ten seeds): scripted 41 % ±1, neural partner 43 % ±2, neural vampires 38 % ±2, both 41 % ±2.
**Final evaluation of 25 December** (`ml/results/eval_final`): scripted 39 % ±2, neural partner 43 % ±2, neural vampires 37 % ±4, both 44 % ±4 player deaths.
**Since 30 December the goal is a balanced game** (`docs/ML_RESULTS.md`, "Next goal: a balanced game"). Simulator, new partner network and vampire network with a difficulty setting: branch
`claude/project-thread-ycbs68`, not merged, not in the game, tested only with a bot.
**Next:** agree on the target deaths per wave, merge the simulator, put the new networks into the game, play tests by the three of us (`docs/ML_TODO.md`).

# (previous) Original theme (Philipp's look) – see docs/ORIGINAL_THEME_PLAN.md <<<
## Original run – status
| # | Milestone | Status |
|---|---|---|
| 1 | Setup (private repo, 3d-brawl-stars + 3d-final pushed/verified, resume task `after-hour-original-resume` hourly, Playwright chromium installed, plan, spec, PARITY, capture runner) | done (tag after M2 merge) |
| 7 | Gameplay alignment | core done (boss name, Classic preset, armchair) |
| 2–10 | see ORIGINAL_THEME_PLAN.md | pending |

## Original run – done so far
- M1: repo private; branch `3d-brawl-stars` + tag `3d-final` pushed and verified on GitHub; resume task; Playwright chromium; docs/ORIGINAL_THEME_PLAN.md; capture runner tools/original/capture.py (16 scenarios → docs/parity/original/).
- M2 (images): 16 ASSETS + 114 ICONS + 113 decor frames + 8 generated textures extracted (Assets/_Project/Art/Original, manifest.json); Cascadia Mono fonts; Phaser 4.2.1 vendored for the harness.
- M3 foundation (commit cfeb8be): 3D presentation + ThemePrefs removed; gamma colour space; CameraRig = 640x360 RT pixel camera with FIT letterbox; PImage/PGraphics (Phaser image/graphics); OriginalSpriteLibrary (Tools/AfterHour/Build Original Sprite Library); OriginalStage parts; OriginalClub static club; snapshot tool `AH_GFX=1 tools/unity.sh snap -quit -executeMethod AfterHour.Art.Editor.OriginalSnapshot.Run -afterhourNoAudio -snapOut <png> -snapSeconds 4 [-snapWave N]`. EditMode 123/123, PlayMode 17/17 (3 ThemeTests deleted).

## Classic rules moved off main (2026-12-10)
- Branch `classic-rules` + annotated tag `classic-final` = main at eb97a49 (with Classic). Never delete or rewrite that branch.
- main: RulesPreset.cs, Settings.Preset, the Regeln/Rules row, the start-screen Settings button, waves.json/arena orig* fields, ParityTour, BalanceProbe, parity_score.py, ClassicPresetTests and the Classic armchair test removed. Language row hangs below the original #start column (ignoreLayout) so the column is centred exactly like the web game.

## Original run – exact next step
- None: the run is finished (tag m21). Possible follow-ups: Philipp draws the partner frames (docs/ART_TODO_PHILIPP.md), solid crates in the sim (OriginalDecor.CrateBlocks), WebGL fps in a visible browser, Windows build.

## Original run – earlier next-step notes (historical)
- Waiting for workers: presentation spec docs/ORIGINAL_PRESENTATION.md + docs/PARITY.md; audio renders (tools/original/audio). Then: club decor/lights worker (M3), characters/FX worker (M4), UI worker (M5), audio integration (M6). Generated music (Audio/Music Neon/Bunker) and tools/audio/make_audio*.py are still in the tree: delete when the original music is integrated.

## Original run – worker / model log
| Task | Model | Result |
|---|---|---|
| Image extraction + texture dump + capture runner | sonnet | done, merged (9bb813e) |
| Presentation spec ORIGINAL_PRESENTATION.md + PARITY.md (349 rows) | sonnet | done, merged |
| Render original music + SFX (OfflineAudioContext) | sonnet | done, merged e805504 (tag m13) |
| M6 audio integration | sonnet | done, merged (tag m17) |
| M8 final parity pass | sonnet | done (tag m19) |
| M9 own songs | sonnet | done (tag m20) |
| Benchmark + Mac universal + WebGL builds, Addressables target fix | opus | done: wave 29 59.4 fps vSync (1% low 30.1, vSync quantisation; uncapped 1655 avg / 337 1% low), WebGL runs headless with no console errors |
| M8 parity tooling + first pass | sonnet | done, merged 066d500 (SSIM UI 0.76 / static canvas 0.95, audio 0.986) |
| M3 club decor + lights | sonnet | done, merged 8f2c40b |
| M4a characters, pickups, FX, Core presentation events, ART_TODO_PHILIPP | sonnet | done, merged 40b7677 |
| M4b boss choreography + dance party | sonnet | done, merged |
| M5 UI 1:1 (uGUI, cqw) | sonnet | done, merged 6f512f4 |
| M7 boss name, Classic preset, armchair (+tests) | opus (orchestrator) | done 9b3502c |

---
# (previous run, 3D port – archived on branch 3d-brawl-stars)


## Status per milestone (SPEC §4)
| # | Milestone | Status |
|---|---|---|
| 1 | Setup + PORT_PLAN | done (tag m1) |
| 2 | Core gameplay greybox | done (tag m2) |
| 3 | Shared config + wave modifiers | done (tag m3) |
| 4 | Abilities, chests, boss, win, endless, pause | done (tag m4) |
| 5 | AI partner | done (tag m5) |
| 6 | Localization EN/DE | done (tag m6) |
| 7 | Graphics pass | done (tag m7) |
| 8 | Audio | done (tag m8) |
| 9 | ML preparation (disabled) | done (tag m9) |
| 10 | Polish, performance, macOS build | done (tag m10) |
| 11 | Testing + report | done (tag m11) |

## Done
- Unity 6000.0.66f1 project at repo root; packages: URP 17.0.4, Input System 1.14.2, Cinemachine 3.1.4, uGUI/TMP 2.0, Localization 1.5.4, glTFast 6.13.1, Test Framework 1.6.0, ML-Agents 4.0.0 (+Inference Engine 2.4.1) – all compile.
- `.gitignore`, `.gitattributes` (LFS), `CLAUDE.md`, `docs/SPEC.md`, scheduled task `after-hour-resume` (hourly, minute 7), caffeinate running.

- GitHub repo `after-hour` (private) created, pushed.
- docs/PORT_PLAN.md (full extraction of the web game), docs/ARCHITECTURE.md, docs/WORKER_BRIEF.md.
- Core contracts (Scripts/Core): Arena, Roster, SimEntity, Bodies, Brains, Services, Combat, RunState, PlayerStats, GameConfig (+ JSON in Config/), Scheduler, RNG, geometry, installers. Compiles.

- All gameplay merged; EditMode 101/101, PlayMode 5/5 (bot plays waves, boss wave, death, determinism). macOS build works (`tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac`); autoplay screenshots via `-afterhourAutoplay -afterhourShots <dir>`.
- Balance probe (`AfterHour.Editor.BalanceProbe.Run` → docs/balance_probe.md): reward multipliers calibrated (xpMul 1.15, marksMul 1.2, ramp from 0.85).

## In progress
- nothing – all milestones done.

## Exact next step
- None required. Deliverables: docs/REPORT.md + docs/REPORT.pdf, Builds/Mac/AfterHour.app (rebuild with BuildTools.BuildMac), tags m1–m11.
- Possible follow-ups: Windows build, own-MP3 beat/drop detection (stretch), Mixamo dance clips, tank model, interest line in intermission, ML training.

## Open problems
- Resolved: vSync dips were macOS throttling of a background window (uncapped: 331 fps avg / 230 fps 1% low at wave 29). Re-tested 2026-12-09 with the window in front and the screen on: 59.9 fps avg, 1% low 47 (wave 1) and 46.9 (wave 29).

## Worker / model log
| Task | Model | Result |
|---|---|---|
| PORT_PLAN.md from web game | sonnet | done |
| Player body/weapons/abilities | sonnet | done, merged (12 EditMode tests) |
| Vampires + wave director + modifiers | sonnet | done, merged (16 EditMode tests) |
| Run flow + shop + level-up + pickups | sonnet | done, merged (41 EditMode tests) |
| Boss Bvici | sonnet | done, merged (9 EditMode tests) |
| Shell: GameRoot, UI, greybox art, scene builder | sonnet | running |
| Audio: synthesised music per BPM + SFX + AudioDirector | sonnet | running |
| AI partner (scripted brain, F/G/H) | sonnet | done, merged (10 EditMode tests) |
| Localization EN/DE | sonnet | done, merged (10 tests, 364 keys) |
| Characters + toon shader | sonnet | done, merged (7 Quaternius CC0 models, legacy anims) |
| Props art (tokens, bullets, discs, chest) | sonnet | done, merged |
| Club environment | sonnet | done, merged (procedural, no external assets) |
| Lighting, VFX, post | sonnet | done, merged |
| UI style pass | sonnet | done, merged (UI tour: -afterhourUiTour) |
| ML preparation (disabled) | sonnet | done, merged (11 tests; compiles with define on) |
- 2026-12-09 fix: the build was silent. `Resources/AudioLibrary.asset` had been saved empty (the import postprocessor rebuilt it mid-import, before the clips were loadable; committed with "WIP UI restyle"). Fix: deferred rebuild that never saves an incomplete index, BuildMac rebuilds + aborts on an empty index, EditMode test `LibraryIndexesEveryClip`, and `-afterhourAudioProbe` logs the real mix level (built app: RMS 0.13–0.24, peak up to 0.68).
- 2026-12-09 user request "Berlin techno club": vampires redesigned (chalk skin, black/blood-red clothes, procedural scalloped capes with red lining, collars, fangs, glowing eyes; tank = bouncer on the humanoid body instead of the red robot), club rebuilt as a concrete/steel warehouse with red/white light, haze and desaturated post (worker), all four music presets rewritten as techno – 130 deep, 140 warehouse, 150 acid, 160 industrial (worker, verified by tools/audio/analyse_music.py). Shots: docs/shots/vampires/, docs/shots/techno/. The report screenshots in docs/shots/report/ still show the old look.
- 2026-12-09 two club styles: Settings → "Club style: Neon (original) / Bunker (techno)" (A14). Neon = exact overnight art + music (frozen copies), Bunker = restyle. PlayMode ThemeTests (both themes: club, lighting, music set, capes); real build checked for both (screenshots + audio probe) and the in-game switch clicked through by hand.
- 2026-12-09 user round 3: three music tracks per style at every BPM (24 OGG loops), live style switch mid-run, shared UI style between neon and bunker, New run / Settings / Main menu after a run, report rewritten for both styles (29 screenshots, docs/shots/report2/, captured by tools/report/capture_report_shots.sh) + PDF. Tests: EditMode 123, PlayMode 15. Bunker bench wave 29: 59.8 fps vSync (1 % low 44.6), 234 fps uncapped.
- 2026-12-09 user round 4: all vampires (both styles) in long trousers + long sleeves (runtime Skin-submesh split by bone weights, `Art/Characters/VampireClothing.cs`) and cloaks; Neon tank is a humanoid bouncer now. Settings: drag sliders (`UI/UiOptionSlider.cs`) for language, club style, track; title language slider. Builds for teammates: `BuildMacUniversal` (x86_64 + arm64), `BuildWebGL` (tested in a browser, no errors; frame rate in a visible window not measured: starting a local web server was blocked by the session's permissions), `BuildWindows` (needs the Windows module, untested), `tools/package.sh`, `docs/PLAYING.md`, report §12. Tests: EditMode 123, PlayMode 20. Sliders, track change and mid-run style switch tested by hand in the built app.

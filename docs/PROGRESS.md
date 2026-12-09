# PROGRESS – After Hour Unity port

**Last heartbeat:** 2026-12-09 01:14 (orchestrator session active)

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
| 11 | Testing + report | pending |

## Done
- Unity 6000.0.66f1 project at repo root; packages: URP 17.0.4, Input System 1.14.2, Cinemachine 3.1.4, uGUI/TMP 2.0, Localization 1.5.4, glTFast 6.13.1, Test Framework 1.6.0, ML-Agents 4.0.0 (+Inference Engine 2.4.1) – all compile.
- `.gitignore`, `.gitattributes` (LFS), `CLAUDE.md`, `docs/SPEC.md`, scheduled task `after-hour-resume` (hourly, minute 7), caffeinate running.

- GitHub repo `after-hour` (private) created, pushed.
- docs/PORT_PLAN.md (full extraction of the web game), docs/ARCHITECTURE.md, docs/WORKER_BRIEF.md.
- Core contracts (Scripts/Core): Arena, Roster, SimEntity, Bodies, Brains, Services, Combat, RunState, PlayerStats, GameConfig (+ JSON in Config/), Scheduler, RNG, geometry, installers. Compiles.

- All gameplay merged; EditMode 101/101, PlayMode 5/5 (bot plays waves, boss wave, death, determinism). macOS build works (`tools/unity.sh build -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac`); autoplay screenshots via `-afterhourAutoplay -afterhourShots <dir>`.
- Balance probe (`AfterHour.Editor.BalanceProbe.Run` → docs/balance_probe.md): reward multipliers calibrated (xpMul 1.15, marksMul 1.2, ramp from 0.85).

## In progress (parallel Sonnet workers in git worktrees under .claude/worktrees, branches worktree-agent-*)
- Props art.
- Then: screenshot tour worker (all screens EN/DE, each vampire type, elite, boss, shop, level-up, chest, intermission, pause, win, game over, settings), benchmark (wave 1 + wave 30 via `-afterhourBenchmark`), polish/perf (m10), report (m11).

## Exact next step
- When workers report: review, merge each branch into main, resolve CORE_REQUESTS, wire HumanInputBrain into GameRoot, compile, run EditMode+PlayMode, then Milestone 2/3 commit+tag+push.
- If this session died: check `git worktree list` and `git branch -a` for worker branches; merge the finished ones (compile after each).

## Open problems
- Perf dips (~20-35 fps) seen only while other Unity processes ran in parallel; re-measure with nothing else running (`-afterhourFps`, `-afterhourDiag`, `-afterhourBenchmark`).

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
| Props art (tokens, bullets, discs, chest) | sonnet | running |
| Club environment | sonnet | done, merged (procedural, no external assets) |
| Lighting, VFX, post | sonnet | done, merged |
| UI style pass | sonnet | done, merged (UI tour: -afterhourUiTour) |
| ML preparation (disabled) | sonnet | done, merged (11 tests; compiles with define on) |

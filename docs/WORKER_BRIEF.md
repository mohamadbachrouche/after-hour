# Worker brief (read before you start)

You are a worker on the After Hour Unity port. The orchestrator owns the architecture.

1. Read `CLAUDE.md`, `docs/ARCHITECTURE.md`, and all files in `Assets/_Project/Scripts/Core/` (they are short). Read the sections of `docs/PORT_PLAN.md` named in your task; open `reference/After_Hour.html` at the given line numbers when you need the exact original behaviour (it is the gameplay spec – port faithfully).
2. **Never edit `Assets/_Project/Scripts/Core/`** or files owned by other workers. If you need a Core change, append it to `docs/CORE_REQUESTS.md` and work around it locally (e.g. a small adapter in your own folder).
3. Only create/edit files in the folders your task names. Every class gets a short header `/// <summary>` comment: what it does and why. Namespace = folder (`AfterHour.Player`, …).
4. Simulation rules: use `arena.SimTime`, `arena.Rng`, `arena.Scheduler`, `arena.Events`, `arena.Config`; no `UnityEngine.Random`, no `Time.time`, no statics, no `FindObjectOfType`, no `GameObject.Find`. Entities are `SimEntity` subclasses created with `new GameObject(name).AddComponent<T>()` then `Init(arena, pos)` and `arena.Roster.Add(e)`; parent them under `arena.transform`. Do not create visuals – the Art layer does that from `VisualKey/VisualColor/VisualScale`.
5. All numbers come from `GameConfig` (JSON in `Assets/_Project/Config/`). If a number is missing, add a field to the config **schema request** in `docs/CORE_REQUESTS.md` and use a `const` in your own file marked `// TODO(config)` meanwhile.
6. **Library:** if `Library/` is missing in your working copy, first run `cp -Rc /Users/mohamadbachrouche/GitHub/UnSW/After_Hour/Library ./Library` (APFS clone, instant) before any Unity call.
7. Compile with `tools/compile.sh` (prints `COMPILE: OK` or our errors). Run EditMode tests with `tools/test.sh EditMode`. Zero errors and zero warnings in our code. Unity runs are limited to 2 at a time machine-wide (the script waits) – do not kill other Unity processes.
8. Commit your work on your branch with clear messages (end with `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`). Do not push. Do not merge.
9. Finish with a short report: files created, public API others can use, what is done/not done, known issues, and any CORE_REQUESTS you added.

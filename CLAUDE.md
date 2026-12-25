# After Hour – Unity port (project instructions for every Claude session)

**Read first, in this order:**
1. `docs/PROGRESS.md` – current state, exact next step, open problems, model log. Update its *Last heartbeat* line when you start and after every step.
2. `docs/SPEC.md` – the original brief (what to build, priorities in §4, code rules in §5, tests §6, report §7).
3. `docs/PORT_PLAN.md` – every system and number of the web game (`reference/After_Hour.html`) mapped to Unity.
4. `docs/ARCHITECTURE.md` – how the Unity code is structured.
5. `docs/ASSUMPTIONS.md` – decisions taken without asking.

**Workflow:** the main session (Opus) orchestrates; implementation goes to worker subagents (Sonnet for engineering, Haiku for simple well-specified work). Workers never edit `Assets/_Project/Scripts/Core/` or shared interfaces – they write requests to `docs/CORE_REQUESTS.md`. Commit after every sub-step. Each milestone: compile + tests green → commit `Milestone N: <name>` → tag `mN` → `git push origin main --tags`. Never force-push, never commit `Library/`, `Builds/` or Mixamo files.

**Unity:** 6000.0.66f1 at `/Applications/Unity/Hub/Editor/6000.0.66f1/Unity.app/Contents/MacOS/Unity`. Batch mode only:
`$U -batchmode -nographics -quit -projectPath <repo> -burst-disable-compilation -logFile <log>`; helper scripts in `tools/` (`tools/compile.sh`, `tools/test.sh`, `tools/build.sh`). If the Editor is open on the project, work on an APFS copy (`cp -Rc`) and sync back.

## Code rules (SPEC §5)
- **Body + brain everywhere:** `PlayerBody`+`IPlayerBrain` (`HumanInputBrain`, `BotPlayerBrain`), `VampireBody`+`IVampireBrain` (`ScriptedVampireBrain`), `BossBody`+`IBossBrain`, `PartnerBody`+`IPartnerBrain`. Brains return a command struct; bodies execute it. Only `HumanInputBrain` reads keyboard/mouse.
- **Arena-scoped:** everything under one `Arena` root with its own events, roster, wave manager and seeded RNG. No static singletons in simulation code, no `FindObjectOfType`. Several arenas must run side by side.
- **Simulation in `FixedUpdate`** (driven by `Arena`), seeded RNG per arena, identical at `Time.timeScale = 20`. Visuals/audio/UI only listen to events and never feed back.
- Gameplay is 2D on the XZ plane (sim uses `Vector2`, art maps (x,y)→(x,0,y)). Art lives on a `Visual` child; logic/colliders never depend on art; missing model → coloured primitive.
- All numbers in `Assets/_Project/Config/` (JSON, loaded through `GameConfig`). No magic numbers in gameplay code.
- Everything reproducible from editor builder menus (`Tools > AfterHour > …`), runnable in batch mode.
- Namespaces `AfterHour.Core / Player / Enemies / Boss / Partner / Items / Waves / UI / Audio / Art / ML / Editor`. Every class gets a short header comment: what it does and why.
- ML code only behind the scripting define `AFTERHOUR_ML`. It is on for desktop builds (training, "Record my play") and off for WebGL; everything must compile and run without it. The game plays with neural vampires and a neural partner by default through `PolicyNet`/`NeuralBrains` (define-free; Settings switch back to the scripts).
- **Game rules live in the bodies, never in a brain** (cooldowns, ranges, attack slots), so a neural net cannot skip them. Judge a model only by `tools/ml/evaluate.sh`, never by its training reward.
- Zero compiler errors and zero warnings from our code.

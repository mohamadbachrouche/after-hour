# After Hour – Unity port (project instructions for every Claude session)

**Read first, in this order:**
1. `README.md` – what the project is, where it stands, and that the networks match the scripts but do not beat them.
2. `docs/ARCHITECTURE.md` – how the Unity code is structured and which decisions still apply.
3. `docs/ML_TODO.md` – open work and the next goal. Keep it current when you finish or find something.
4. `docs/ML_RESULTS.md` – the neural networks: method, results, mistakes (commands: `ml/README.md`, inputs and rewards: `docs/ML_CONTRACT.md`).

**Documentation:** keep these documents, `docs/PLAYING.md` and `docs/REPORT.md` correct instead of adding new ones. `docs/archive/` is history (original brief `SPEC.md`, `PORT_PLAN.md`
with every number of the web game, `ASSUMPTIONS.md` with the reasons for decisions, training logs): look things up there, but do not update it and do not trust its status notes.

**Workflow:** the main session (Opus) orchestrates; implementation goes to worker subagents (Sonnet for engineering, Haiku for simple well-specified work). Workers never edit `Assets/_Project/Scripts/Core/` or shared interfaces – they report what they need to the main session. Commit after every sub-step. Each milestone: compile + tests green → commit `Milestone N: <name>` → tag `mN` → `git push origin main --tags`. Never force-push, never commit `Library/`, `Builds/` or Mixamo files.

**Unity:** 6000.0.66f1 at `/Applications/Unity/Hub/Editor/6000.0.66f1/Unity.app/Contents/MacOS/Unity`. Batch mode only:
`$U -batchmode -nographics -quit -projectPath <repo> -burst-disable-compilation -logFile <log>`; helper scripts in `tools/` (`tools/compile.sh`, `tools/test.sh`, `tools/unity.sh` for builds). If the Editor is open on the project, work on an APFS copy (`cp -Rc`) and sync back.

## Code rules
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

# After Hour – Unity port specification (original brief)

## 0. Who we are and what you are building

We are three Business Informatics students at HTW Berlin (course Unternehmenssoftware, capstone, deadline 19.01.2027). Our game **"After Hour"** exists as a single-file web game (Phaser 3, ~5,200 lines, German UI, pixel art): `reference/After_Hour.html`. **Read it completely first.** It is the gameplay specification.

Your job tonight: **rebuild After Hour as a real Unity game**, with much better graphics, scripted enemies, English + German, fully tested, with a report at the end. We will check the result tomorrow morning; nobody is watching while you work.

Later (NOT tonight) the enemies, the boss and the AI partner will become neural networks trained with Unity ML-Agents. Tonight: **build the code paths for that, but keep them disabled, and play everything with scripted brains.** No training.

## 1. How to work tonight

### 1.1 Orchestrator and workers
- You (the main session, **Opus 5.5**) are the **orchestrator**: you plan, own the core architecture, review and merge, run the tests, and write the report.
- Do implementation work through **worker subagents on Sonnet 5.5 or Haiku 5.5. You decide per task** which model fits, and set it on each subagent you start (`model: sonnet` / `model: haiku`, or custom subagents in `.claude/agents/`):
  - **Sonnet** for real engineering: gameplay systems, boss, abilities, AI brains, ML wrappers, shaders/VFX, editor builders, tricky bugs.
  - **Haiku** for simple, well-specified work: translating string tables, writing credits and docs, porting item/stat tables into config, renaming, repetitive asset import and setup, simple tests.
  - If a Haiku worker's result fails review or tests twice, redo the task with Sonnet. Never use Opus for workers. Log which model did which task in `docs/PROGRESS.md`.
- Give each worker a narrow, self-contained task with a clear folder it owns and a done-check.
- Workers never edit `Scripts/Core/` or shared interfaces. If they need a change there, they write it to `docs/CORE_REQUESTS.md` and you apply it.
- Run independent workers in parallel (each in its own git worktree/branch), then merge, compile, test.

### 1.2 Never stop, resume after usage limits
- Do not ask us questions and do not wait for approval. When something is unclear, choose the simplest option that fits this spec, log it in `docs/ASSUMPTIONS.md` (decision + reason), continue.
- Keep `docs/PROGRESS.md` up to date after every completed step: what is done, what is in progress, the exact next step, open problems. It must be enough for a fresh session with no memory to continue.
- **Usage limit:** at the very start, set up an automatic resume, the same way our previous project did: use your scheduling tool (a scheduled task / recurring check-in) to run **every hour** with the prompt *"Read docs/PROGRESS.md and this project's CLAUDE.md, then continue the After Hour Unity port exactly where it stopped. Do not redo finished steps."* When the 5-hour limit hits, the next check-in after the reset continues the work. When everything in section 9 is done, delete/disable that scheduled check-in.
- Also write a `CLAUDE.md` in the repo root that points to this spec (save this prompt as `docs/SPEC.md`), `docs/PROGRESS.md`, and the code rules in section 5, so every resumed session knows the project.
- **Git and GitHub, from the start:**
  - In step 1, create a **private** GitHub repo **`after-hour`** with `gh repo create after-hour --private --source . --remote origin`, set up Git LFS, and push the first commit.
  - Commit after every finished sub-step with a clear message.
  - **Every milestone (each numbered step in section 4) ends with:** compile + tests green → commit `Milestone N: <name>` → git tag `m<N>` → **push to GitHub** (`git push origin main --tags`). A milestone is only "done" in `docs/PROGRESS.md` once it is pushed.
  - Worker branches/worktrees are merged into `main` before the milestone commit; push only `main` and tags.
  - Never leave `main` in a non-compiling state, never force-push, never push Mixamo files or `Builds/`.

### 1.3 Tools on this Mac
- Unity **6000.0.66f1** is installed: `/Applications/Unity/Hub/Editor/6000.0.66f1/Unity.app/Contents/MacOS/Unity`. Use batch mode for everything (`-batchmode -nographics -quit -projectPath … -burst-disable-compilation -logFile …`). If the Editor happens to be open on the project, work on an instant APFS copy (`cp -Rc`) and sync results back, like before.
- git, git-lfs, `gh` (GitHub CLI, logged in), Python via `uv`, ffmpeg.
- **Yab browser** is open with tabs for Sketchfab, Mixamo, Kenney and other asset sites, already signed in. Use it to find and download assets. You may use any other site with free assets (Poly Pizza, Quaternius, Poly Haven, ambientCG, OpenGameArt, Freesound). **Never type passwords or create accounts.** If a site needs a login that isn't there, skip it and note it.
- Keep the Mac awake for the whole run (`caffeinate -dimsu &` at the start).

## 2. Tech stack (pin it)

| Area | Choice |
|---|---|
| Engine | Unity 6000.0.66f1, **URP**, C# |
| Packages | Input System (new), Cinemachine 3, TextMeshPro/uGUI, **Unity Localization** (EN/DE), glTFast if needed for model import, Unity Test Framework |
| ML (prepared, disabled) | ML-Agents **4.x** (the Unity 6 / Inference Engine release). Try to add it. If it does not compile, keep all ML code behind a scripting define `AFTERHOUR_ML` so the game compiles and runs without it. Either way the game must run with scripted brains by default. |
| Version control | New private GitHub repo **`after-hour`** (create it with `gh`), Git LFS for binary assets, Unity `.gitignore`. Never commit Mixamo files (licence), they go in a git-ignored folder; document how to download them. |
| Target | macOS app (Apple Silicon), MacBook Air M3, stable **60 fps** at 1920 px wide. Windows build optional. No mobile/touch. |

## 3. The game: what to port from `reference/After_Hour.html`

Port the **gameplay** faithfully: numbers, rules, feel. Change only what sections 3.2–3.6 say.

### 3.1 Core (must be complete and polished)
- **Setting:** a Berlin techno club after hours; the ravers are vampires. Inspired by the club scene in *Blade*. One closed arena (bar, DJ booth with Bvici, sofa corner, pillars, exits where vampires enter). Keep the original layout and proportions.
- **Player:** movement, aiming with the mouse, the two weapons (pistols and katana, swap), health, dash, ult, XP and levels, level-up choices.
- **Abilities:** Space slot (dash / bats / mist / surf) and Q slot (ult / subwoofer / hypnose) exactly as in the web version, including their effects on enemies (hypnosis freezes, mist makes enemies lose the player, etc.).
- **Enemies:** all four vampire types (raver, thrower, tank, glowstick raver) with their behaviours, spawning in groups at the exits.
- **Boss Bvici** every 10 waves: all phases, attacks (discs, scratch, bass, crowd), fight/flee/coffin arc.
- **Economy:** Pfandmarken (currency), bar shop between waves, all items with their stats, rarities, rerolls, chests, intermission screens.
- **Run structure:** wave count and timer as in the original, win screen, endless mode after the win, game over screen, pause with stats and items.
- **Difficulty by tempo:** the BPM presets (130/140/150/160) that scale game speed. Use one generated club track per preset (you may synthesise it like the web version or use free loops). Loading the player's own MP3s and beat/drop detection is a **stretch goal**; if done, the lights and screen shake follow the drops.
- **Settings:** music/sfx volume, screen shake, lights, language, difficulty.

### 3.2 Wave size and late-game scaling (CHANGED from the original)
- **Max vampires alive at once: `10 + 1 × wave`** (instead of 20 + 2 × wave). Keep group spawning at the exits.
- Fewer enemies must **not** make the game easier or the economy poorer:
  - Raise XP and Pfandmarken per kill so a run gives roughly the same number of level-ups and shop purchases as the original (document the multiplier).
  - **Later waves get upgrades, not just more spawns.** Design a wave-modifier table in the shared config, for example: more HP and damage per wave band; special types appear earlier and more often; **elite vampires** (bigger, glowing outline, +HP, one extra trait); traits such as *armoured* (damage reduction), *fast*, *shielded* (one hit absorbed), *regenerating*, *splitter* (splits in two on death), *bloodlink* (heals nearby vampires); and wave events (blackout wave with only strobe light, rush wave, tank wave). Show the active wave modifiers on the intermission screen.
  - Make sure waves 25–40 are clearly harder than in the original, and the endless mode keeps escalating.
- Put every number (spawn formula, multipliers, modifier table, enemy stats, item stats) in **one shared config** (ScriptableObjects or JSON in `Assets/_Project/Config/`), so tuning never needs code changes and the future training environment uses the same numbers.

### 3.3 AI partner (NEW)
- A second character fights on the player's side: **an AI partner** with its own weapon and health. Scripted brain tonight (follows the player, keeps distance, targets the closest threat, revives? no — keep it simple: if it dies it respawns after 15 s). Commands: **F** follow, **G** hold position, **H** focus my target. Can be turned off in settings ("Play solo").
- It uses the same body + brain structure as everything else (section 5), so later it can become a trained ML agent.

### 3.4 Graphics: "3D in 2D" like Brawl Stars / Clash of Clans
- **Gameplay stays 2D on a flat plane** (top-down movement, same rules), but everything is drawn with **3D models and a fixed, angled camera** (about 50–60° pitch, slight perspective or orthographic, like Brawl Stars). Bright, stylised, chunky, readable — not realistic, not pixel art.
- Look: toon/cel shading or soft stylised lighting in URP, strong outlines or rim light on characters, saturated club colours (magenta, cyan, purple), **dynamic club lighting** (moving spotlights, strobes on drops, neon signs, glowing glowsticks, emissive dance floor), particles (blood mist when a vampire dies, sparks, bottle shards, smoke from the fog machine), screen-space bloom.
- Characters: player (vampire hunter with sunglasses and coat), AI partner, the four vampire types, Bvici the vampire DJ. Use free stylised/low-poly models (Kenney, Quaternius, Sketchfab CC0/CC-BY, Poly Pizza) and **Mixamo animations** (idle, run, shoot, slash, dash, hit, die, dance for idle vampires). Each enemy type must be recognisable by silhouette and colour at a glance.
- The club: bar with bottles and the shop counter, DJ booth with decks and speakers, sofa corner, pillars, posters/graffiti, exits with EXIT signs, a disco floor. Keep the original layout.
- UI: chunky, rounded, playful buttons and cards like Brawl Stars / Clash of Clans (bold font with outline, coloured rarity frames, bouncy animations), HUD with health, XP, wave, timer, dash/ult cooldowns, Pfandmarken, boss bar.
- **Art sits on a "Visual" child object** of every gameplay object; logic and colliders never depend on art. If a model is missing, a coloured primitive appears so the game always works.
- Every external asset goes into `CREDITS.md` with source URL and licence. Free assets only, no paid packs.

### 3.5 Languages
- Full **English and German**: every UI text, item name/description, ability, tutorial hint, wave event, boss name/lines. Use Unity Localization (string tables EN/DE). Default = system language, switch in settings and on the start screen, takes effect immediately. Keep German item names from the original as the German table; write natural English translations (not word-for-word).

### 3.6 Out of scope tonight
Neural-network training, multiplayer, mobile/touch controls, online features, paid assets.

## 4. Order of work (priorities; finish each before the next)

1. **Setup:** project, packages, `.gitignore`/LFS, private GitHub repo `after-hour` with the first push, `CLAUDE.md`, `docs/SPEC.md`, `docs/PROGRESS.md`, scheduled resume, caffeinate. Read the whole web game and write `docs/PORT_PLAN.md`: every system, every number, and how it maps to Unity.
2. **Core gameplay in greybox** (primitives): arena, player, weapons, enemies (all 4 types), waves with the new formula, damage, XP/levels, shop, Pfandmarken, game over. Playable end to end.
3. **Shared config** with all numbers + wave-modifier table + elites/traits.
4. **Abilities, chests, boss Bvici, win screen, endless mode, pause/stats.**
5. **AI partner** (scripted) with commands.
6. **Localization EN/DE.**
7. **Graphics pass** (models, animations, club lighting, VFX, UI style). Parallel workers: characters, club environment, VFX/lighting, UI.
8. **Audio:** music per BPM preset, weapon and enemy sounds, boss sounds, UI sounds (free CC0/CC-BY or synthesised).
9. **ML preparation (disabled):** brains behind interfaces, ML agent wrappers behind `AFTERHOUR_ML`, observation/action contract in `docs/ML_CONTRACT.md`, a training arena prefab (several arenas side by side, no singletons), a bot player brain for training. **Do not train.**
10. **Polish, performance (60 fps on M3 Air), macOS app build.**
11. **Testing and report** (sections 6 and 7).

## 5. Code rules

- **Body + brain everywhere:** `PlayerBody` + `IPlayerBrain` (`HumanInputBrain`, later a bot brain), `VampireBody` + `IVampireBrain` (`ScriptedVampireBrain` per type), `BossBody` + `IBossBrain`, `PartnerBody` + `IPartnerBrain`. Brains return a command struct; bodies execute it. Only `HumanInputBrain` reads the keyboard/mouse.
- **Arena-scoped:** everything lives under one `Arena` root with its own events, roster, wave manager and RNG. No static singletons, no global `FindObjectOfType`. Several arenas must be able to run side by side (needed for training later).
- **Simulation in `FixedUpdate`** with seeded RNG per arena; it must behave identically at `Time.timeScale = 20`. Visuals, audio and UI only listen to events and never feed back into the simulation.
- **Everything generated or configured from code/config where sensible** (editor builder menus like `Tools > AfterHour > Build Arena`), so the project rebuilds reproducibly in batch mode.
- Namespaces `AfterHour.Core / Player / Enemies / Boss / Partner / Items / Waves / UI / Audio / Art / ML / Editor`. Short header comment on every class: what it does and why (we must explain it to our professor).
- Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/`, Mixamo files.

## 6. Testing (same standard as our previous project)

- Compile in batch mode after every step; zero errors and zero warnings from our code.
- **EditMode tests** for pure logic: wave formula and modifiers, damage and armour, item stat stacking, shop prices and rerolls, XP curve, localization (every key exists in EN and DE, no missing strings).
- **PlayMode tests:** a smoke test where a bot brain plays several waves including a boss wave, shop visits, level-ups and death/game over, with no errors in the log; a test that each ability affects enemies as specified.
- **Autoplay + screenshots:** a command-line flag (e.g. `-afterhourAutoplay`) that runs the bot in the built game and captures screenshots of: start screen (EN and DE), gameplay early and late wave, each vampire type, an elite, the boss fight, shop, level-up cards, chest, intermission with wave modifiers, pause/stats, win, game over, settings.
- **Benchmark:** fps (avg and 1 % low) in the built app at 1920 px, early wave and wave 30.
- Build `Builds/Mac/AfterHour.app` and confirm it starts.

## 7. Final report (the deliverable for tomorrow morning)

Write `docs/REPORT.md` and render it to **`docs/REPORT.pdf`** (with images), push everything to GitHub, then print a short summary.

The report must contain:
1. Summary: what was built, status per priority step (done / partial / not done).
2. **Screenshots** (from section 6), with captions, EN and DE.
3. Architecture overview (diagram: bodies, brains, arena, config, events) and the main design decisions in plain language.
4. Changes compared with the web version: wave formula, late-game upgrades and elites, AI partner, graphics, languages; with the balancing numbers.
5. The ML preparation: what exists, what is disabled, what the observation/action contract looks like, what is needed to start training.
6. Test results (EditMode, PlayMode, autoplay, benchmark).
7. Problems hit and how they were solved; known bugs and limitations; anything we must do by hand (e.g. Mixamo downloads).
8. **How to play:** how to open/launch (app and Editor), all controls in a table, how a run works (waves, shop, boss, abilities, partner commands, difficulty/tempo, language switch), and tips.
9. Assets and licences.

Start now with step 1. Do not stop until section 7 is done, apart from usage-limit pauses that your scheduled check-in resumes.

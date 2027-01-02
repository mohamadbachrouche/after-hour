# Architecture – After Hour (Unity)

## Big picture
```
GameRoot (scene)                         Presentation (listens only)
 ├─ Arena  ── Config (GameConfig from JSON)      Art: builds "Visual" child per SimEntity (sprite or primitive)
 │    ├─ Rng (SimRandom, seeded)                 UI: HUD + screens (uGUI, built from code)
 │    ├─ Events (ArenaEvents)  ───────────────►  Audio: cues → sounds, music clock
 │    ├─ Geometry (ArenaGeometry, 640x360 px)    Camera: top-down, 640x360 pixel picture, shake
 │    ├─ Roster (entities by kind, tick order)
 │    ├─ Run (RunState: wave, marks, xp, items, stats)
 │    ├─ Scheduler (delayed sim actions)
 │    └─ Services (Arena.Register / Arena.Get<T>): ICombat, IVampireFactory, IPickupFactory,
 │        IWaveInfo, IRunFlow, IPlayerInfo …  (+ IArenaSystem ticked after entities)
 └─ Bodies (SimEntity) each with a Brain:
      PlayerBody+IPlayerBrain · PartnerBody+IPartnerBrain · VampireBody+IVampireBrain · BossBody+IBossBrain
```

## Rules
- **Simulation units are the original web pixels** (arena 640 x 360), seconds, px/s. All numbers come from `Assets/_Project/Config/*.json` (`GameConfig`). `Arena.ToWorld()` maps sim (x,y) → world (x*s, h, -y*s), s = `Arena.WorldScale` (the game sets 0.05 → arena 32 x 18 m).
- **Tick order** (`Arena.Step`, FixedUpdate, 50 steps per second = `Arena.FixedStep`, which a test compares with the project setting, in `RunPhase.Playing` and `RunPhase.Intermission`): all entities by kind (Player, Partner, Vampire, Boss, Projectile, Hazard, Pickup), then systems by `Order` (Scheduler -50, …), then removal of entities flagged with `Remove()`.
- **Time:** use `arena.SimTime` (seconds) for every timer; never `Time.time`. Delays: `arena.Scheduler.After(sec, action, tag)`.
- **Randomness:** only `arena.Rng`. Never `UnityEngine.Random` in simulation code.
- **Tempo:** `arena.Tempo` (1 + (BPM−140)/100) multiplies vampire speed and throw rate only (like the original). During a run only `arena.TargetTempo` is set; the arena eases towards it in its fixed steps.
- **Missing services:** `Arena.Get<T>` returns null, `Arena.Require<T>` throws. `ArenaBootstrap.InstallAll` requires all core services, so a feature that did not install itself stops the start with an error.
- **Body + brain:** brains return a command struct (`Scripts/Core/Brains.cs`), bodies execute. Only `HumanInputBrain` reads input.
- **Damage:** always through `ICombat` (`Combat.cs`): hero→hostile (`DamageHostile(target, base, HitKind.X, knockAngle)`), enemy→player (`HurtPlayer` → `HeroBody.Hurt`), area (`Blast`). Kills/rewards are handled there (XP, Pfandmarken, ult).
- **Events:** simulation raises `arena.Events.*`; presentation subscribes. Presentation never writes simulation state directly. In the **Original Tempo** mode the playing track chooses the tempo: `GameRoot.FollowMusicTempo` passes it in as `Arena.TargetTempo` (an input, like the keyboard). The speed-up does not depend on the frame rate, but since the music decides when the tempo changes, a seed still does not repeat a run exactly in that mode. UI calls `IRunFlow` methods for player decisions (that is input, not feedback).
- **Art:** every entity exposes `VisualKey`, `VisualColor`, `VisualScale`; the Art layer creates a child named `Visual`. Gameplay never reads it.
- **No statics in simulation**, no `FindObjectOfType`. Several arenas may run at once (`Arena.AutoTick`, separate RNG/Events/Roster).

- **Brains in the game:** vampires and partner use the neural networks by default (`NeuralBrainSystem`), the scripts when switched off in Settings; the boss is always scripted. Rules such as cooldowns, ranges and attack slots live in the bodies, so no brain can skip them.

## Folders
`Assets/_Project/Scripts/<Namespace>/` – Core, Player, Enemies, Waves, Boss, Partner, Items, UI, Audio, Art, ML, Editor. In `ML`, the folder `Contract` (network runner `PolicyNet`, `NeuralBrains`, inputs, rewards) is always built; the rest needs the define `AFTERHOUR_ML`, which is on for desktop builds and off for WebGL.
`Assets/_Project/Config/` – JSON. `Assets/_Project/Tests/{EditMode,PlayMode}/` – tests.

## Key files (Core)
| File | Purpose |
|---|---|
| Arena.cs | world root, tick loop, services, phase, coordinate mapping |
| SimEntity.cs / Bodies.cs | entity base, HeroBody, HostileBody |
| Brains.cs | command structs + brain interfaces |
| Services.cs | ICombat, IVampireFactory, IPickupFactory, IWaveInfo, IRunFlow, IPlayerInfo, HitKind |
| Combat.cs | all damage rules (port of damageEnemy/killEnemy/blast) |
| RunState.cs / PlayerStats.cs | run progression, stat calculation (statsFromRun) |
| GameConfig.cs | config schema (+ defaults = original values) |
| ArenaGeometry.cs | collision against boxes/circles, LOS |
| SimScheduler.cs / SimRandom.cs / SimMath.cs | delays, RNG, JS-compatible rounding |

## Decisions that still apply
The full list with reasons, including superseded entries, is in [archive/ASSUMPTIONS.md](archive/ASSUMPTIONS.md) (numbers in brackets).

- **Own 2D collision** (circles and boxes) instead of Unity physics: repeatable, and several arenas can run side by side (A3).
- **Original pixel units** in the simulation, so every number can be compared with the web game (A7).
- **Drawing:** a top-down camera renders into a 640x360 texture without smoothing, in Gamma colour space, like Phaser (A18).
- **Attack slots:** at most 4 melee vampires attack the player at once and 3 each partner; the others wait on a ring (A27). Not in the web game.
- **Fewer but stronger vampires:** a cap of 10 + wave instead of 20 + 2 x wave, with higher rewards, elites, traits and events to compensate (A9, A10).
- **Crates are only drawn**, you can walk through them. In the web game they are solid (A24).
- **R swaps weapons** instead of the original key, because F / G / H are the partner orders (A6).
- **A saved run** keeps life, weapon, the marks on the floor and its tempo, plus the intermission (shop offers and rerolls, open level-up cards, the boss chest and its cards); saves carry a version, and a damaged or newer one is ignored. Autoplay never touches the player's save.
- **Target difficulty** is a placeholder until the team agrees on numbers (A29, [ML_TODO.md](ML_TODO.md)).

# Architecture – After Hour (Unity)

## Big picture
```
GameRoot (scene)                         Presentation (listens only)
 ├─ Arena  ── Config (GameConfig from JSON)      Art: builds "Visual" child per SimEntity (model or primitive)
 │    ├─ Rng (SimRandom, seeded)                 UI: HUD + screens (uGUI, built from code)
 │    ├─ Events (ArenaEvents)  ───────────────►  Audio: cues → sounds, music clock
 │    ├─ Geometry (ArenaGeometry, 640x360 px)    Camera: fixed angled view, shake on events
 │    ├─ Roster (entities by kind, tick order)
 │    ├─ Run (RunState: wave, marks, xp, items, stats)
 │    ├─ Scheduler (delayed sim actions)
 │    └─ Services (Arena.Register / Arena.Get<T>): ICombat, IVampireFactory, IPickupFactory,
 │        IWaveInfo, IRunFlow, IPlayerInfo …  (+ IArenaSystem ticked after entities)
 └─ Bodies (SimEntity) each with a Brain:
      PlayerBody+IPlayerBrain · PartnerBody+IPartnerBrain · VampireBody+IVampireBrain · BossBody+IBossBrain
```

## Rules
- **Simulation units are the original web pixels** (arena 640 x 360), seconds, px/s. All numbers come from `Assets/_Project/Config/*.json` (`GameConfig`). `Arena.ToWorld()` maps sim (x,y) → world (x*s, h, -y*s), s = `Arena.WorldScale` (0.05 → arena 32 x 18 m).
- **Tick order** (`Arena.Step`, FixedUpdate, 60 Hz, only in `RunPhase.Playing`): all entities by kind (Player, Partner, Vampire, Boss, Projectile, Hazard, Pickup), then systems by `Order` (Scheduler -50, …), then removal of entities flagged with `Remove()`.
- **Time:** use `arena.SimTime` (seconds) for every timer; never `Time.time`. Delays: `arena.Scheduler.After(sec, action, tag)`.
- **Randomness:** only `arena.Rng`. Never `UnityEngine.Random` in simulation code.
- **Tempo:** `arena.Tempo` (1 + (BPM−140)/100) multiplies vampire speed and throw rate only (like the original).
- **Body + brain:** brains return a command struct (`Scripts/Core/Brains.cs`), bodies execute. Only `HumanInputBrain` reads input.
- **Damage:** always through `ICombat` (`Combat.cs`): hero→hostile (`DamageHostile(target, base, HitKind.X, knockAngle)`), enemy→player (`HurtPlayer` → `HeroBody.Hurt`), area (`Blast`). Kills/rewards are handled there (XP, Pfandmarken, ult).
- **Events:** simulation raises `arena.Events.*`; presentation subscribes. Presentation never writes simulation state. UI calls `IRunFlow` methods for player decisions (that is input, not feedback).
- **Art:** every entity exposes `VisualKey`, `VisualColor`, `VisualScale`; the Art layer creates a child named `Visual`. Gameplay never reads it.
- **No statics in simulation**, no `FindObjectOfType`. Several arenas may run at once (`Arena.AutoTick`, separate RNG/Events/Roster).

## Folders
`Assets/_Project/Scripts/<Namespace>/` – Core (orchestrator only), Player, Enemies, Waves, Boss, Partner, Items, UI, Audio, Art, ML (`AFTERHOUR_ML` only, on by default), Editor.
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

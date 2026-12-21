# ML contract (milestone 9, prepared, disabled)

No model is trained or shipped. Everything ML-Agents specific compiles only with the scripting define
`AFTERHOUR_ML`; the observation/action/reward contract and the training arena are define-free so they are
unit-tested (`Tests/EditMode/MLContractTests.cs`).

| Part | Where | Needs define |
|---|---|---|
| Sizes, behaviour names, decision periods | `Scripts/ML/Contract/MLContract.cs` | no |
| `ObservationBuilder`, `ActionDecoder`, `RewardSpec` + `RewardTracker` | `Scripts/ML/Contract/` | no |
| `TrainingArena`, `TrainingConfig` | `Scripts/ML/Contract/TrainingArena.cs` | no |
| `VampireAgent`, `BossAgent`, `PartnerAgent`, `PlayerAgent`, `MLBrainInstaller`, `MLModels` | `Scripts/ML/` | yes |
| Editor helper (create `MLModels` asset) | `Scripts/ML/Editor/` | yes |
| Scene builder + define toggle menu | `Scripts/Editor/TrainingSceneBuilder.cs` | no |

## How it plugs in

Every body has a `Brain` (IPlayerBrain, IVampireBrain, IBossBrain, IPartnerBrain). `MLBrainInstaller`
(`[ArenaInstaller(90)]`) registers an `MLBrainSwapper` in arenas whose `TrainingConfig.UseMl` is true. The swapper
listens to `Events.EntitySpawned` (and re-checks boss/partner every tick) and attaches a `BehaviorParameters`,
a `DecisionRequester` (`TakeActionsBetweenDecisions = false`) and the matching agent to the entity's GameObject;
the agent becomes the entity's `Brain`. The scripted brain it replaced stays as `Fallback`: it is used until the
first decision arrives and **is the Heuristic** (its command is encoded back into the action arrays).
Menus (level-up, shop, chest) are always decided by `BotRunDecider`.

Continuous actions persist between decisions; one-shot actions (throw, boss attack, space, q, swap) are
consumed by the next tick. Aim is a direction scaled to 100 px in front of the body (`AimDistance`).

## Enabling

`Tools/AfterHour/ML/Enable ML define` (or Project Settings > Player > Scripting Define Symbols: `AFTERHOUR_ML`).
Then set `TrainingConfig.UseMl` (menu `Tools/AfterHour/ML/Toggle UseMl in training prefab`). Disable with
`Tools/AfterHour/ML/Disable ML define`. Training instructions: `ml/README.md`.

## Normalisation

- Position `Pos`: `(p - boundsCentre) / (boundsSize / 2)` per axis, range -1..1 (arena 640 x 360 px).
- Relative `Rel`: `clamp(delta / 400 px, -1, 1)`. Distance: `clamp(d / 400, 0, 1)`.
- Velocity `Vel`: `clamp(v / 150 px/s, -1, 1)`. HP: fraction 0..1. Flags: 0 or 1.
- `Tempo`: `Arena.Tempo - 1` (BPM 130..160 gives -0.1..0.2). `Wave`: `wave / 40`.
- Wall rays: 8 rays every 45 degrees starting at +x (screen right, +y is screen down), marched in 10 px steps
  with `ArenaGeometry.IsFree`, length 200 px, value `hit distance / 200` (1 = free).
- Nearest-entity blocks are sorted by distance, zero padded (a present flag or distance > 0 marks a used slot).
- Observations are 0 when the entity is missing.

## Player (`AfterHourPlayer`, 96 floats)

| Index | Meaning |
|---|---|
| 0-1 | self position (Pos) |
| 2-3 | self velocity |
| 4-5 | facing (unit vector) |
| 6 | hp fraction |
| 7-8 | partner relative position |
| 9 | partner hp fraction |
| 10 | partner present and up (1) |
| 11-58 | 6 hostile slots x 8: rel x, rel y, distance, hp, isBoss, isRanged, isTank, isZigzag |
| 59-78 | 4 enemy projectile slots x 5: rel x, rel y, vel x, vel y, present |
| 79-86 | 8 wall rays |
| 87 | wave / 40 |
| 88 | boss wave flag |
| 89 | wave time left / duration |
| 90 | tempo |
| 91 | alive vampires / max alive |
| 92 | Space (dash) cooldown, 0 = ready |
| 93 | Q cooldown, 0 = ready |
| 94 | ult points / ult cost |
| 95 | using katana |

Actions: continuous 4 (move x, move y, aim x, aim y); discrete 4 branches of size 2 (fire, space, q, swap weapon).
Decision period: 4 ticks (12.5 Hz).

Rewards (`RewardSpec`, per decision unless noted): kill +0.10, elite kill +0.30, boss kill +3, damage dealt +0.002/hp,
damage taken -0.01/hp, wave cleared +1 + 0.1 x wave, level up +0.05, mark +0.002, step -0.0002.
Terminal: death -2, win +5, wave goal / time limit 0.

## Partner (`AfterHourPartner`, 127 floats; 99 before partner v6)

Indices 0-91 are identical to the player block (self = partner, "other hero" = player, indices 7-10).
| Index | Meaning |
|---|---|
| 92-95 | player's partner order one-hot (none, follow, hold, focus) |
| 96-97 | focus target relative position |
| 98 | focus target present |
| 99-118 | **v6:** the 4 hostiles closest to the **player** x 5: rel x, rel y (to the partner), distance to the player, line of sight from the partner, present |
| 119-124 | **v6:** line of sight from the partner to its 6 hostile slots (same order as indices 11-58) |
| 125 | **v6:** hostiles within 100 px of the player / 10 |
| 126 | **v6:** attack-slot holders within 100 px of the player / 4 |

Actions: continuous 4 (move x, move y, aim x, aim y); discrete 1 branch of size 2 (fire). Decision period 5.

Rewards (v2, 2026-12-19): own kill +0.1, own damage dealt +0.003/hp, team kill 0 (v1 paid +0.05 for any team kill and the
partner learned to just stand near the player), player damage taken -0.03/hp (protect the player; v2: -0.01), partner downed -0.5, wave cleared +0.5,
proximity to the player +0.0002 within 40..180 px else -0.0002 (v1: ±0.001). Terminal: player died -4 (v2: -2), win +3.
Protection (v4, partner v6): extra +0.01/hp and +0.2 per kill on hostiles within 100 px of the player. v5 (partner v7,
current constants): +0.02/hp, +0.4 per kill, partner downed -1. Proximity v6 (partner v8, current): ±0.002 per decision
within / outside 30..80 px of the player (v7 for v9 tried ±0.005: worse). **Position (partner v10, current shaping):**
+0.003 on the scripted partner's follow point (`PartnerLogic.FollowPoint`: ~50 px behind the player, away from the
nearest vampire), falling linearly to -0.003 at 120 px from it (`RewardSpec.PartnerPosition`, `PartnerAgent.Shaping`).

## Vampire (`AfterHourVampire`, 45 floats)

| Index | Meaning |
|---|---|
| 0-1 | self position |
| 2-3 | self velocity |
| 4 | hp fraction |
| 5-8 | type one-hot: raver, glowstick, tank, thrower |
| 9 | hypnotised |
| 10-15 | player: rel to chase point x, y, distance, hp, alive, hidden (zeros if dead) |
| 16-21 | partner: same 6 values |
| 22-33 | 4 nearest other vampires x 3: rel x, rel y, present |
| 34-41 | 8 wall rays |
| 42 | tempo |
| 43 | wave / 40 |
| 44 | boss wave flag |

Actions: continuous 2 (move x, move y); discrete 1 branch of size 2 (throw a bottle at the nearest hero; only ranged types can). Decision period 10.
At most `TrainingConfig.MaxVampireAgents` vampires per arena are agents; all share one policy.

**Team training (MA-POCA, `trainer_type: poca`).** All vampire agents of one arena are one `SimpleMultiAgentGroup`
(`MLBrainSwapper`). Rewards are split:

| Kind | Terms | Given by |
|---|---|---|
| Group (shared, counted once for the team) | hero damage +0.01/hp, wave cleared -0.5; at episode end player died +1 | `VampireTeamReward` → `AddGroupReward` every tick; `EndGroupEpisode` when the `TrainingArena` episode ends |
| Individual | approaching the nearest hero chase point +0.0005 per px, own death -0.2, step -0.0001 | the agent (`RewardTracker` with `TeamTermsExternal`) |

A vampire that dies does not end its episode (that would end the team's): it adds its last reward and disables
its agent, which unregisters it from the group. Without a group (not used today) the old per-agent rewards apply:
the team terms are added to every vampire and its own death ends its episode.

## Boss (`AfterHourBoss`, 46 floats)

| Index | Meaning |
|---|---|
| 0-1 | position |
| 2-3 | velocity |
| 4 | hp fraction |
| 5-8 | mode one-hot: jumping, fighting, leaving, statue |
| 9-11 | busy, dashing, invulnerable |
| 12 | attack ready (cooldown over) |
| 13-18 | player slot (as the vampire's hero slot) |
| 19-24 | partner slot |
| 25 | alive vampires / max alive |
| 26-34 | 3 nearest vampires x 3: rel x, rel y, present |
| 35-42 | 8 wall rays |
| 43 | wave / 40 |
| 44 | tempo |
| 45 | fight index / 4 |

Actions: continuous 2 (move x, move y, at the configured wander speed); discrete 1 branch of size 5 (attack:
none, discs, scratch, bass, crowd). The body enforces cooldowns and busy; a chosen attack stays pending until the body
accepts it. Decision period 5.

Rewards: hero damage +0.02/hp, own hp lost -1 per fraction, boss defeated -3, step -0.0001. Terminal: player died +2.

## Episodes

`TrainingArena` ends an episode (raises `EpisodeEnded`, all agents add their terminal reward and call `EndEpisode`) and
then starts a new run (`IRunFlow.StartNewRun`, passing through GameOver so every feature resets) when:

| Reason | Condition |
|---|---|
| PlayerDied | phase GameOver |
| Won | phase Win |
| WaveGoal | `EpisodeWaves` waves cleared in this episode (default 3) |
| TimeLimit | `SimTime >= MaxEpisodeSeconds` (default 180 s) |

A vampire (or the boss) additionally ends its own episode when it dies while the run is playing.

## Training scene

`Tools/AfterHour/Build Training Scene` (batch: `-executeMethod AfterHour.Editor.TrainingSceneBuilder.BuildAll`) builds
`Assets/_Project/Prefabs/Training/TrainingArena.prefab` (`Arena` with `AutoTick = true`, `TrainingArena`, `TrainingConfig`,
wired to `GameConfig.asset`) and `Assets/_Project/Scenes/Training.unity`: 8 arenas in a 3-column grid (18 x 11 world
units apart), seeds `1000 + i * 7919`, a top-down camera, no UI, no audio, no visuals (bodies are drawn as gizmos in the Scene
view). Each arena has its own RNG, events and roster, so they run side by side; the same seed reproduces the same run.
Player = `BotPlayerBrain`, menus = `BotRunDecider`, runs loop forever.

## Plugging a trained model back in

Create `Assets/_Project/Resources/ML/MLModels.asset` (`Tools/AfterHour/ML/Create or select ML Models asset`) and assign the
`.onnx` files per role. Roles with a model run `InferenceOnly`; see `ml/README.md`.

# ML speed test (MacBook Air M3, 16 GB)

Run on a throwaway copy of the project (scratchpad clone, temporary editor script); nothing in the game or the
training code was changed.

## Part 1: simulation only (2026-12-19)

One Unity process, batch mode, no graphics. 8 training arenas (`TrainingArena`, bot player, scripted vampires and
partner, default `EpisodeWaves = 3`), 50 Hz ticks, 90 s wall time. Observations were built for every agent at its
decision period (vampires every 10 ticks, at most 12 per arena; partner every 5 ticks), so their cost is included.
No ML-Agents / Python in the loop.

| Measure | Value |
|---|---|
| Arena ticks per second | 9,610 |
| Game speed per arena | ×24 real time |
| Vampire decisions per second | **3,394** |
| Partner decisions per second | **1,922** |
| Average vampires alive | 3.5 (waves 1–3) |
| Episodes finished in 90 s | 127 |

What it means (simulation alone, one process):

| Brain | Steps | Time if only the game counted |
|---|---|---|
| Partner | 5 M | ~45 min |
| Vampire team | 8 M | ~40 min |

The game itself is fast. The real limit will be the Python trainer (network updates and the Unity ↔ Python link),
usually 2–4× slower than the game alone: estimate ~1.5–3 h per brain, so the whole first round fits in one night.
Several Unity processes (`--num-envs`) can raise the game side further; the M3 has 8 cores.

Average vampires alive is only 3.5 because every episode starts at wave 1 and stops after 3 waves: late waves
(and elites, from wave 11) are not trained yet.

## Part 2: with the ML-Agents trainer (2026-12-19)

Standalone training apps of `Training.unity` (8 arenas each, no graphics) built from the throwaway copy, one for the
partner (`MlPartner` only) and one for the vampires (`MlVampires` only, up to 12 agents per arena); the player is the
bot. Trainer: `mlagents-learn` with the repo's PPO configs (`ml/config/partner.yaml`, `vampire.yaml`), only
`max_steps` lowered for the test. Speed is measured between the first and the last summary line.

| Run | Game copies (`--num-envs`) | Steps | Steps per second |
|---|---|---|---|
| Partner | 1 | 200 k | 1,170 |
| Partner | 3 | 400 k | **2,700** |
| Vampires | 1 | 200 k | 1,680 |
| Vampires | 3 | 500 k | **3,580** |

Three game copies run ~2.2× faster than one; that is the setting to use (the M3 has 4 performance + 4 efficiency cores).

### Time estimate (3 game copies)

| Brain | Steps needed (estimate) | Time |
|---|---|---|
| Partner (PPO) | 3–5 M | 20–30 min |
| Vampire team (MA-POCA, ~1.3–1.5× slower than PPO) | 5–10 M | 30–70 min |
| **One full round** | **8–15 M** | **~1–1.5 h** (+~30 % if the fanless Air throttles: **~1.5–2 h**) |

So one night has room for 3–4 complete rounds (reward fixes, retries, late-wave curriculum). The step counts are
the uncertain part: if the team behaviour needs 20–30 M steps it is still only ~3–4 h.

### Problems found (both fixed on 2026-12-19)

1. **`TrainingConfig` is not saved in the prefab.** It is declared inside `TrainingArena.cs`; Unity only serializes a
   MonoBehaviour from a file with its own name, so the prefab holds a missing script (`m_Script: {fileID: 0}`) and
   `TrainingArena.Begin` adds a fresh one with `UseMl = false`. In the copy it was moved to `TrainingConfig.cs`.
2. **The agents get no data.** Every decision logs `Fewer observations (0) made than vector observation size (99)`,
   the partner never completes an episode and the vampires' mean reward stays exactly 0. The training loop runs
   (so the speed numbers hold: same network size, same simulation), but nothing would be learned yet.
   Cause: `MLBrainInstaller.Attach` added the `DecisionRequester` before the agent; its `[RequireComponent(typeof(Agent))]`
   made Unity add a plain base `Agent`, which received every decision while ours was never asked.

### Check after the fixes (3 game copies, 300 k steps each)

| Run | Steps per second | Result |
|---|---|---|
| Partner | 2,770 | episodes end, mean reward +4 to +6 per episode, 0 observation warnings |
| Vampires | 3,040 | mean reward about -0.045 per vampire life, 0 observation warnings |

The speed is the same as before, so the time estimate above stands. Exporting the `.onnx` works with `torch==2.4.1`.

### Python setup that worked

See `ml/README.md` (Python 3.10, `mlagents==1.1.0`, override `grpcio==1.62.2`, `setuptools<70`, `torch==2.4.1`,
`protobuf==3.20.3`). The speed numbers above were measured with PyTorch 2.14.1; 2.4.1 is what exports the model.

## Part 3: vampires with MA-POCA (2026-12-19)

Same vampire app and 3 game copies, `ml/config/vampire.yaml` with `trainer_type: poca` (team group), 200 k steps.

| Vampire trainer | Steps per second |
|---|---|
| PPO (part 2, after the fixes) | 3,030 |
| **MA-POCA (team)** | **1,020** (about 3× slower) |

MA-POCA trains an extra team critic that looks at all team members at once, so each step costs more. That is more
than the 1.3–1.5× guessed above. Updated estimate for one full round (3 game copies):

| Brain | Steps needed (estimate) | Time |
|---|---|---|
| Partner (PPO) | 3–5 M | 20–30 min |
| Vampire team (MA-POCA) | 5–10 M | 1.4–2.7 h |
| **One full round** | **8–15 M** | **~2–3 h** (+~30 % if the Air throttles: **~2.5–4 h**) |

One night still fits a full round, but only 2–3 rounds instead of 3–4. Later waves (more vampires per team) will
make each MA-POCA step somewhat slower again; this was measured at waves 1–3 (about 3.5 vampires alive).

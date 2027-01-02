# After Hour ML training

The vampires and the AI partner of the game are neural nets. Training happens in two stages:

1. **Imitation** (minutes): the scripted brain is the teacher. We record what it would do in every situation, also in situations
   the network itself gets into, and train the network on that (`clone.py`, supervised learning / DAgger).
2. **Reinforcement learning** (hours): Unity ML-Agents continues from the imitated network and improves it by trial and error with
   the rewards of `RewardSpec.cs` (vampires as a team with MA-POCA, partner with PPO).

`evaluate.sh` decides about a network, never its training reward. The two networks in the game are the exception to "only if it plays better": they match the
scripts and do not beat them (the partner even makes about a fifth fewer kills). A new network has to play better than what is in the game.

- Results, method and mistakes: **`docs/ML_RESULTS.md`**. Interface (observations, actions, rewards): `docs/ML_CONTRACT.md`.
- All 22 training runs and what each one brought: `docs/archive/ML_HISTORY.md` (detailed logs: `docs/archive/ML_TRAINING_RUN.md`, `docs/archive/ML_TRAINING_RUN_2.md`; charts: `tools/ml/plot_charts.py`). Speed: `docs/archive/ML_BENCHMARK.md`. Open work: `docs/ML_TODO.md`.

**New on 30 December:** a simulator that plays and trains without Unity (`tools/headless`). It is on the branch
[`claude/project-thread-ycbs68`](https://github.com/mohamadbachrouche/after-hour/tree/claude/project-thread-ycbs68/tools/headless), not merged yet; commands are in its README. The goal is now a balanced game, and the final verdict on a
network stays `evaluate.sh`. Results: `docs/ML_RESULTS.md`, "Next goal: a balanced game".

## Commands (from the repo root)

```
PY=~/.afterhour-ml/venv/bin/python
tools/ml/setup_env.sh                          # once: Python env in ~/.afterhour-ml/venv
tools/ml/build_training.sh                     # after every code/config change: Builds/Training/AfterHourTraining.app

# 1. imitation, partner (with random F/G/H orders)
tools/ml/record_teacher.sh partner logs/p0 90               # the script plays and is recorded
$PY tools/ml/clone.py partner partner_c0 logs/p0 --obs 130 --steps 15000
$PY tools/ml/export_policy.py partner partner_c0            # into the game; then build_training.sh
tools/ml/record_teacher.sh partner logs/p1 90 --network     # the network plays, the script says what it would have done
$PY tools/ml/clone.py partner partner_c1 logs/p0 logs/p1 --obs 130 --steps 25000 --init partner_c0
#    the same for the vampires: role vampire, --obs 53

# 2. reinforcement learning from there
AH_ORDERS=1 AH_CONFIG=ml/config/partner_rl.yaml tools/ml/train.sh partner partner_r1 --init=partner_c1
AH_CONFIG=ml/config/vampire_rl.yaml tools/ml/train.sh vampire vampire_r1 --init=vampire_c1

# 3. does it really play better? (no new build needed)
$PY tools/ml/export_policy.py partner partner_r1 --out /tmp/new
AH_POLICY_DIR=/tmp/new tools/ml/evaluate.sh 240             # compare with the same command without AH_POLICY_DIR
$PY tools/ml/export_policy.py partner partner_r1            # yes: into the game
```

## How the game plays a network

`PolicyNet.cs` runs the exported weights (`Assets/_Project/Resources/ML/AfterHour<Role>.bytes`) with plain C#: no ML package at play
time, works in the browser. `NeuralBrains.cs` plugs it into the bodies (settings "AI vampires" / "AI partner", on by default).
`PolicyNetTests` checks that it gives the same answers as the ML-Agents `.onnx`. The define `AFTERHOUR_ML` (on for desktop
builds) is only needed for training and for "Record my play".

## Options

| Where | Option | Meaning |
|---|---|---|
| `train.sh` | 2nd argument | run id; `--resume` continues it, `--init=<run>` starts from another run's weights, `--check` = 20k-step setup test |
| `train.sh` | `AH_CONFIG`, `AH_MAX_STEPS` | trainer config / step limit |
| `train.sh` | `AH_NUM_ENVS`, `AH_BASE_PORT`, `AH_APP` | game copies (default 3); port and app for a second training at the same time |
| `train.sh` | `AH_START_WAVES` | default 1-30: episodes start at a random wave with a matching build, boss waves skipped |
| `train.sh` | `AH_INFER`, `AH_INFER_SHARE` | roles played by their network while another trains, in that share of the arenas (the rest scripted) |
| `train.sh` | `AH_ORDERS=1`, `AH_MAX_VAMPIRES` | random partner orders; neural vampires per arena (default 60 = all) |
| `evaluate.sh` | `AH_SEEDS`, `AH_SETUPS`, `AH_JOBS`, `AH_POLICY_DIR` | seeds, setups, runs at a time, other networks |
| training app | `-afterhour...` | see `TrainingConfig.ApplyCommandLine` |

Results: `ml/results/<run-id>/` (git-ignored). TensorBoard: `~/.afterhour-ml/venv/bin/tensorboard --logdir ml/results`.

## Lessons (each one cost us a night)

- **ML-Agents divides continuous outputs by 3** before they reach the game, but its `behavioral_cloning` compares the undivided output
  with the recorded action. Agents imitated that way move at a third of the speed with noise as loud as the signal. `clone.py`
  trains on 3 x the action.
- **Rules belong in the body.** A cooldown that only the scripted brain respected let the first vampire networks throw 4-5 times
  too many bottles; it looked like brilliant teamwork.
- **Evaluate only what you changed.** The old evaluation also wrapped the bot player in an ML agent, which alone raised the deaths.
- **Time restarts at 0 with every run.** Timers in long-living brains must be reset (`IRunResettable`); the bot slowly stopped
  dodging and the evaluation drifted.
- **Train the situation you play.** Vampires trained as 12 networks among scripted ones were useless when all were networks.
- **Say what "better" means first.** We trained for more kills and fewer deaths; what we want is a balanced game.
- **Check what the reward really pays.** The partner earned about 18 points per game for kills close to the player and lost only 4 when the player died.
- **Training reward is not the goal.** Look at `evaluate.sh`, with several seeds.

## Recording human play

Settings > "Record my play" with a profile (Philipp / Mohamad / Khan): the human keeps full control and a `DemonstrationRecorder`
writes `demos/<profile>/Play<date>.demo` under `Application.persistentDataPath` (`~/Library/Application Support/de.htw.afterhour/`).

## One-time setup by hand (what setup_env.sh does)

Python 3.10, ML-Agents 1.1.0 (Release 22/23, matches the Unity package `com.unity.ml-agents` 4.0):

```
uv venv --python 3.10 mlenv && export VIRTUAL_ENV=$PWD/mlenv
echo "grpcio==1.62.2" > overrides.txt          # the pinned grpcio 1.48.2 has no arm64 wheel and does not build
uv pip install --override overrides.txt mlagents==1.1.0 "torch==2.4.1" "setuptools<70" "protobuf==3.20.3" "onnx==1.15.0"
```

`setuptools<70`: mlagents imports `pkg_resources`. `torch==2.4.1`: newer PyTorch needs `onnxscript` to export the
`.onnx`, and onnxscript needs a protobuf that breaks mlagents. Do not install onnxscript.

## Pitfalls we hit (fixed)

- A `MonoBehaviour` / `ScriptableObject` must live in a file with its own name, or Unity saves a missing script
  (`TrainingConfig`, `MLModels`).
- Add the `Agent` before the `DecisionRequester` (its `RequireComponent(Agent)` otherwise adds a plain base Agent
  that takes every decision: 0 observations, no rewards).
- Behaviour cloning: set `samples_per_update`, or every update goes through the whole demo buffer (5x slower).
- Rewards: paying the partner for *team* kills made it stand next to the player (v1). Pay what the agent itself does.

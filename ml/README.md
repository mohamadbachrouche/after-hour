# After Hour ML training

Trains the vampires (as a team) and the AI partner with Unity ML-Agents. The game itself stays in Unity; a
Python trainer (`mlagents-learn`) connects to a headless training build and trains the networks. The ML code
compiles only with the scripting define `AFTERHOUR_ML`, which is switched on **only in a copy of the project**
(`~/.afterhour-ml/project`), so this repo and the normal game stay define-free and play with the scripted brains.

- Results so far: **`docs/ML_RESULTS.md`** (charts, numbers, what worked and what did not).
- Interface (observations, actions, rewards): `docs/ML_CONTRACT.md`. Speed on a MacBook Air M3: `docs/ML_BENCHMARK.md`.
- Log of every training run: `docs/ML_TRAINING_RUN.md`. Open work: `docs/ML_TODO.md`.

## Commands (from the repo root)

```
tools/ml/setup_env.sh                          # once: Python env in ~/.afterhour-ml/venv
tools/ml/build_training.sh                     # after every code/config/model change: Builds/Training/AfterHourTraining.app
tools/ml/train.sh partner --check              # optional ~1 min setup check (temp folder, nothing kept)
tools/ml/train.sh partner [run-id]             # partner learns (PPO), vampires scripted, start waves 1-30
tools/ml/train.sh vampire [run-id]             # vampire team learns (MA-POCA), partner scripted, start waves 8-30
tools/ml/record_demos.sh partner 180           # record the scripted partner (behaviour cloning demos, ml/demos/)
tools/ml/evaluate.sh 400                       # scripted vs trained, 4 setups, table in ml/results/eval_*/summary.md
uv run --with matplotlib python tools/ml/plot_results.py <eval folder> [<eval folder 2>]   # charts in docs/ml/
```

How the best models were made:

```
# partner v3: copy the scripted partner first (behaviour cloning), then RL
tools/ml/record_demos.sh partner 180
AH_CONFIG=ml/config/partner_bc.yaml tools/ml/train.sh partner partner_v3          # 15 M (+10 M with --resume, AH_MAX_STEPS=25000000)
# partner v4: fine-tune v3, protect the player more, half the arenas with the trained vampires
AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 tools/ml/train.sh partner partner_v4 --init=partner_v3
# vampire team against a trained partner
AH_INFER=partner AH_MAX_STEPS=8000000 tools/ml/train.sh vampire vampire_main
```

## Options

| Where | Option | Meaning |
|---|---|---|
| `train.sh` | 2nd argument | run id (default `<role>_<date>_<time>`); `--resume` continues it, `--init=<run>` starts from another run's weights |
| `train.sh` | `AH_NUM_ENVS` | game copies (default 3, the sweet spot on the M3 Air) |
| `train.sh` | `AH_START_WAVES` | e.g. `12-35`: episodes start at a random wave in that range (boss waves skipped), with a matching build |
| `train.sh` | `AH_INFER` | roles a trained model plays while another role trains (e.g. `partner`); models come from `Assets/_Project/ML/Models` |
| `train.sh` | `AH_INFER_SHARE` | e.g. `0.5`: the `AH_INFER` roles use their model in only half the arenas, scripted in the rest |
| `train.sh` | `AH_CONFIG`, `AH_MAX_STEPS` | another trainer config / step limit |
| training app | `-afterhourTrain`, `-afterhourInfer`, `-afterhourInferShare`, `-afterhourStartWaves`, `-afterhourEpisodeWaves`, `-afterhourMaxVampireAgents`, `-afterhourRecordDemos`, `-afterhourQuitAfter`, `-afterhourLogEpisodes`, `-afterhourTimeScale` | what the scripts pass; see `TrainingConfig.ApplyCommandLine` |

- Results and models: `ml/results/<run-id>/` (git-ignored). TensorBoard: `~/.afterhour-ml/venv/bin/tensorboard --logdir ml/results`.
- The Mac stays awake while it trains (`caffeinate`). Times on the M3 Air: partner ~1,800-2,000 steps/s
  (~45 min per 5 M), with behaviour cloning ~900; vampire team ~1,050 (~2 h 15 per 8 M).
- Each episode lasts 3 waves. Start later than wave 1: from wave 1 the bot player was almost never hit, so the
  vampire team got no reward at all.

## AI build of the game and play recordings

`tools/ml/build_game_ai.sh` builds the game with the ML define (`Builds/MacAI/AfterHour AI.app`, see `docs/PLAYING.md` E):
settings **AI vampires (trained)**, **AI partner (trained)** and **Record my play** with a profile (Philipp / Mohamad /
Khan). In the game the `MLBrainSwapper` runs in *game mode* (`TrainingConfig.GameMode`): it reads the settings at every
run start; the player is only observed (`PlayerAgent.ObserveOnly`, the human keeps full control) and a
`DemonstrationRecorder` writes `demos/<profile>/Play<date>.demo` under `Application.persistentDataPath`
(`~/Library/Application Support/de.htw.afterhour/` on the Mac). These demos fit behaviour cloning / GAIL for the player
role (`behavioral_cloning.demo_path`), one profile at a time. `MLGameHooks` switches the trainer link off when no
trainer started the app.

## Trained models in the repo

`Assets/_Project/ML/Models/AfterHourPartner.onnx` and `AfterHourVampire.onnx` (see `docs/ML_RESULTS.md` for which
version). `build_training.sh` puts them into the `MLModels` asset of the training app (`MLModelsMenu.AssignModels`).
A role only uses its model when it is not the role being trained (`TrainingConfig.UseModelFor`).

The models are **not used in the game**. To try them there, the game scene would need a `TrainingConfig`
(UseMl on, the roles) next to its `Arena` and a build with the `AFTERHOUR_ML` define.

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

# After Hour ML training

Nothing is trained or shipped; this folder only prepares it. The ML code is compiled only when the
scripting define `AFTERHOUR_ML` is set, so the normal game is unaffected. Interface details (vectors,
actions, rewards): `docs/ML_CONTRACT.md`.

## Quick start (ready, not started yet)

Everything below runs from the repo root. ML stays off in the game and in this repo: the define is only
switched on in a copy of the project (`~/.afterhour-ml/project`), and the training app plays scripted until
`mlagents-learn` starts it with `-afterhourTrain <role>`.

```
tools/ml/setup_env.sh                # once: Python env in ~/.afterhour-ml/venv
tools/ml/build_training.sh           # after every code/config change: Builds/Training/AfterHourTraining.app
tools/ml/train.sh partner --check    # optional 20k-step setup check in a temp folder (~1 min)
tools/ml/train.sh partner            # 1st: partner learns (PPO), vampires scripted, start waves 1-30
tools/ml/train.sh vampire            # 2nd: vampire team learns (MA-POCA), partner scripted, start waves 8-30
```

- Run ids default to `<role>_<date>_<time>`; pass a name as 2nd argument, `--resume` to continue.
- Results and models: `ml/results/<run-id>/` (git-ignored). TensorBoard: `tensorboard --logdir ml/results`
  (`~/.afterhour-ml/venv/bin/tensorboard`).
- `AH_NUM_ENVS` (default 3 game copies) and `AH_START_WAVES` (e.g. `12-35`) override the defaults.
- The Mac stays awake while it trains (`caffeinate`). Expected time: partner ~20-30 min, vampire team ~1.5-3 h
  (`docs/ML_BENCHMARK.md`).
- Each episode starts at a random wave in the range (boss waves skipped) with a matching build and lasts
  3 waves. Starting later matters: from wave 1 the bot player was almost never hit, so the vampire team got
  no reward at all; with 8-30 the team reward is about +1 to +2 per episode.

## One-time setup (manual, what setup_env.sh does)

1. Python 3.10.x venv, then install ML-Agents 1.1.0 (Release 22/23, matches the Unity package
   `com.unity.ml-agents` 4.0). Tested on a MacBook Air M3 (2026-12-19), outside the repo:
   ```
   uv venv --python 3.10 mlenv && export VIRTUAL_ENV=$PWD/mlenv
   echo "grpcio==1.62.2" > overrides.txt          # the pinned grpcio 1.48.2 has no arm64 wheel and does not build
   uv pip install --override overrides.txt mlagents==1.1.0 "torch==2.4.1" "setuptools<70" "protobuf==3.20.3"
   ```
   `setuptools<70`: mlagents imports `pkg_resources`. `torch==2.4.1`: newer PyTorch needs `onnxscript` to export
   the `.onnx`, and onnxscript needs a protobuf that breaks mlagents. Do not install onnxscript.
2. In Unity: `Tools > AfterHour > ML > Enable ML define` (adds `AFTERHOUR_ML` to Standalone, scripts recompile).
3. `Tools > AfterHour > Build Training Scene` (creates `Assets/_Project/Scenes/Training.unity`, 8 arenas)
   and `Tools > AfterHour > ML > Toggle UseMl in training prefab` (turns `TrainingConfig.UseMl` on in
   `Assets/_Project/Prefabs/Training/TrainingArena.prefab`; the scene instances follow the prefab).

## Train a behaviour

One policy per run. In `TrainingConfig` switch off the roles you do not train (`MlPlayer`, `MlPartner`,
`MlVampires`, `MlBoss`): the others stay scripted, which is the baseline opponent.

| Role | Behaviour name | Config | Notes |
|---|---|---|---|
| Player | `AfterHourPlayer` | `ml/config/player.yaml` | scripted vampires/partner; menus by `BotRunDecider` |
| Partner | `AfterHourPartner` | `ml/config/partner.yaml` | scripted bot is the player |
| Vampire | `AfterHourVampire` | `ml/config/vampire.yaml` | up to `MaxVampireAgents` per arena share one policy |
| Boss | `AfterHourBoss` | `ml/config/boss.yaml` | only exists on boss waves; set `EpisodeWaves` above the first boss wave (`Waves.bossEvery`) |

```
mlagents-learn ml/config/player.yaml --run-id=player_01
```
Then open `Training.unity` and press Play (the trainer connects on port 5004). Add `--resume` / `--force`
to continue / overwrite a run. For faster training build a standalone player of the Training scene
and use `--env=<build> --num-envs=3 --no-graphics` (3 copies were the sweet spot on the M3 Air, see
`docs/ML_BENCHMARK.md`). TensorBoard: `tensorboard --logdir results`.
Results land in `results/<run-id>/<BehaviorName>.onnx`.

## Plug a trained model back in

1. Copy `results/<run-id>/AfterHourPlayer.onnx` (etc.) into `Assets/_Project/ML/Models/`.
2. `Tools > AfterHour > ML > Create or select ML Models asset`, drag the model into the matching field
   (Vampire / Boss / Partner / Player). The asset lives at `Assets/_Project/Resources/ML/MLModels.asset`.
3. Roles with a model run in InferenceOnly mode in every arena with `UseMl` on. To play the real game
   with ML brains, add `TrainingConfig` (UseMl on) and `TrainingArena` next to the `Arena` of the game
   scene. Roles without a model keep the trainable / heuristic behaviour.

Heuristic mode: set `BehaviorType = HeuristicOnly` on a `BehaviorParameters` (or run without a trainer
and without a model): each agent replays the scripted brain it replaced.

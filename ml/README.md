# After Hour ML training

Nothing is trained or shipped; this folder only prepares it. The ML code is compiled only when the
scripting define `AFTERHOUR_ML` is set, so the normal game is unaffected. Interface details (vectors,
actions, rewards): `docs/ML_CONTRACT.md`.

## One-time setup

1. Python 3.10.x venv, then `pip install mlagents==1.1.0` (ML-Agents Release 22/23, matches the Unity
   package `com.unity.ml-agents` 4.0). If pip pulls a newer protobuf/torch combination that breaks, pin
   `protobuf==3.20.3`.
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
and use `--env=<build> --num-envs=4 --no-graphics`. TensorBoard: `tensorboard --logdir results`.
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

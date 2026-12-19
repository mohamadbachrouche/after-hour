# Training run 2026-12-19 (target: done by midnight)

Status file for the first end-to-end training. The check loop (every ~15 min) reads this, checks the
processes and logs, does the next open step and updates this file. Times are local (CET).

## Plan

| # | Step | Status |
|---|---|---|
| 1 | Partner training (PPO, 5 M steps, start waves 1–30, vampires scripted): `tools/ml/train.sh partner partner_main`, log `ml/results/partner_main.out` | running since 19:17 |
| 2 | Code: a trained model can play a role that is not being trained (`-afterhourInfer partner`); evaluation script `tools/ml/evaluate.sh` | done 19:25 |
| 3 | Partner model: `mkdir -p Assets/_Project/ML/Models && cp ml/results/partner_main/AfterHourPartner.onnx Assets/_Project/ML/Models/`, then `tools/ml/build_training.sh` (puts it into the MLModels asset of the app) | open |
| 4 | Vampire team training (MA-POCA, 8 M steps, start waves 8–30, trained partner in inference): `AH_INFER=partner AH_MAX_STEPS=8000000 nohup tools/ml/train.sh vampire vampire_main > ml/results/vampire_main.out 2>&1 &` | open |
| 5 | `cp ml/results/vampire_main/AfterHourVampire.onnx Assets/_Project/ML/Models/`, `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 240` (~16 min), results + reward curves below, commit (models + docs) + push | open |

## How to check (for the loop)

- Running? `pgrep -fl mlagents-learn` and `tail -3 ml/results/<run>.out`.
- Finished when the log shows `Exported .../<Behavior>.onnx` and the process is gone; the model is at
  `ml/results/<run>/<Behavior>.onnx`.
- Crashed (process gone, no export): restart the same run with `--resume`
  (`nohup tools/ml/train.sh <role> <run> --resume > ml/results/<run>.out 2>&1 &`).
- Running late (vampires not done by ~23:30): stop with `pkill -INT -f mlagents-learn`; ML-Agents saves and exports
  the model at the last checkpoint.

## Log

- 19:17 partner training started (~2,000 steps/s → ~20:00).
- 19:25 step 2 done (inference roles, AssignModels, evaluate.sh tested on a separate build: 35 episodes in 40 s).

## Results

(filled in at the end)

# Training run 2026-12-19 (target: done by midnight)

Status file for the first end-to-end training. The check loop (every ~15 min) reads this, checks the
processes and logs, does the next open step and updates this file. Times are local (CET).

## Plan

| # | Step | Status |
|---|---|---|
| 1 | Partner training (PPO, 5 M steps, start waves 1–30, vampires scripted): `tools/ml/train.sh partner partner_main`, log `ml/results/partner_main.out` | done 20:00 (5 M steps, mean reward ~2.9 → ~5) |
| 2 | Code: a trained model can play a role that is not being trained (`-afterhourInfer partner`); evaluation script `tools/ml/evaluate.sh` | done 19:25 |
| 3 | Partner model: `mkdir -p Assets/_Project/ML/Models && cp ml/results/partner_main/AfterHourPartner.onnx Assets/_Project/ML/Models/`, then `tools/ml/build_training.sh` (puts it into the MLModels asset of the app) | done 20:04 |
| 4 | Vampire team training (MA-POCA, 8 M steps, start waves 8–30, trained partner in inference): `AH_INFER=partner AH_MAX_STEPS=8000000 nohup tools/ml/train.sh vampire vampire_main > ml/results/vampire_main.out 2>&1 &` | running since 20:04 |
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
- 19:28 check: partner running, 1.23 M / 5 M steps, mean reward 6.3 (rising), ~1,900 steps/s → done ~20:01.
- 19:43 check: partner running, 3.03 M / 5 M steps, mean reward 3.4 (noisy, 3–6), ~2,000 steps/s → done ~20:00.
- 19:58 check: partner at 4.79 M / 5 M, reward ~5 → done ~20:00.
- 20:00 partner done, model exported (`ml/results/partner_main/AfterHourPartner.onnx`).
- 20:02 first vampire start failed: the trainer saw AfterHourPartner as a learning behaviour. Cause: `MLModels` sat in
  `MLBrainInstaller.cs`, so the MLModels asset lost its script and the app had no model. Moved to `MLModels.cs`, rebuilt.
- 20:04 vampire team training started (MA-POCA, 8 M steps, trained partner in inference), ~1,050 steps/s → ~22:10.
  Group reward +0.3 to +2.2 per team episode in the first minute.

## Results

(filled in at the end)

> **Historical log of the runs v1-v11 (19-21 December 2026).** Several conclusions in it turned out to be wrong (the vampires' 88 % came from
> a missing bottle cooldown, the evaluation was unfair, behaviour cloning trained at a third of the speed). Corrected results:
> `docs/ML_RESULTS.md`. Log of the 9 runs after it: `docs/archive/ML_TRAINING_RUN_2.md`.

# Training run 2026-12-19 (target: done by midnight)

Status file for the first end-to-end training. The check loop (every ~15 min) reads this, checks the
processes and logs, does the next open step and updates this file. Times are local (CET).

## Plan

| # | Step | Status |
|---|---|---|
| 1 | Partner training (PPO, 5 M steps, start waves 1–30, vampires scripted): `tools/ml/train.sh partner partner_main`, log `ml/results/partner_main.out` | done 20:00 (5 M steps, mean reward ~2.9 → ~5) |
| 2 | Code: a trained model can play a role that is not being trained (`-afterhourInfer partner`); evaluation script `tools/ml/evaluate.sh` | done 19:25 |
| 3 | Partner model: `mkdir -p Assets/_Project/ML/Models && cp ml/results/partner_main/AfterHourPartner.onnx Assets/_Project/ML/Models/`, then `tools/ml/build_training.sh` (puts it into the MLModels asset of the app) | done 20:04 |
| 4 | Vampire team training (MA-POCA, 8 M steps, start waves 8–30, trained partner in inference): `AH_INFER=partner AH_MAX_STEPS=8000000 nohup tools/ml/train.sh vampire vampire_main > ml/results/vampire_main.out 2>&1 &` | done 22:18 (8 M steps) |
| 5 | `cp ml/results/vampire_main/AfterHourVampire.onnx Assets/_Project/ML/Models/`, `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 240` (~16 min), results + reward curves below, commit (models + docs) + push | done 22:40 |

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
- 20:13 check: vampires running, 0.55 M / 8 M, group reward ~1.3, ~1,060 steps/s → done ~22:10.
- 20:28 check: vampires 1.49 M / 8 M, group reward 0.8 (noisy), ~1,050 steps/s → done ~22:12.
- 20:43 check: vampires 2.4 M / 8 M, group reward 1.9, ~1,010 steps/s → done ~22:15.
- 20:57 check: vampires 3.29 M / 8 M, group reward 2.150, running.
- 21:12 check: vampires 4.17 M / 8 M, group reward 1.495, running.
- 21:27 check: vampires 5.06 M / 8 M, group reward 1.896, running.
- 21:42 check: vampires 5.94 M / 8 M, group reward 2.426, running.
- 21:57 check: vampires 6.81 M / 8 M, group reward 1.959, running.
- 22:12 check: vampires 7.69 M / 8 M, group reward 2.166, running.
- 22:18 vampires done, model exported; 22:19 both models in the app, evaluation running (~16 min).
- 22:29 check: evaluation running (step 5).
- 22:35 evaluation done (`ml/results/eval_20261219_2219`, not in git); results below; committed and pushed.

## Run 2: partner with the fixed reward (v2)

| # | Step | Status |
|---|---|---|
| 6 | Partner v2 (own kills +0.1, own damage +0.003/hp, team kills 0, proximity ±0.0002): `tools/ml/train.sh partner partner_v2`, log `ml/results/partner_v2.out` | done 23:26 (5 M steps, reward -0.87 → +1.8) |
| 7 | `cp ml/results/partner_v2/AfterHourPartner.onnx Assets/_Project/ML/Models/`, `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 150` (~10 min), results below, commit + push | done 23:40 |

- 22:44 partner v2 started (~2,100 steps/s → ~23:25).
- 22:59 check: partner v2 1.80 M / 5 M, mean reward 0.815, running.
- 23:14 check: partner v2 3.57 M / 5 M, mean reward 1.633, running.
- 23:26 partner v2 done, model in the app; 23:27 evaluation running (step 7).
- 23:29 check: evaluation still running.
- 23:37 evaluation done (`ml/results/eval_20261219_2327`, not in git); results below; committed and pushed.

## Results

Models: `Assets/_Project/ML/Models/AfterHourPartner.onnx` (PPO, 5 M steps, 43 min) and `AfterHourVampire.onnx`
(MA-POCA team, 8 M steps, 2 h 14 min, trained against the trained partner). ML stays off in the game.

### Learning curves (average per fifth of the run)

| Run | 1st fifth | 2nd | 3rd | 4th | last fifth |
|---|---|---|---|---|---|
| Partner, mean reward per episode | 3.25 | 4.84 | 5.22 | 6.13 | **6.20** |
| Vampire team, group reward per team episode | 1.43 | 1.33 | 1.47 | 1.57 | **1.53** |

### Evaluation (`tools/ml/evaluate.sh 240`: 8 arenas, ~4 min wall at 20×, start waves 8–30, bot player)

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode | Episode length |
|---|---|---|---|---|---|
| Scripted (baseline) | 278 | 119 (43 %) | 109.9 | 26.4 | 133 s |
| Trained partner | 235 | 173 (74 %) | 128.9 | **3.4** | 102 s |
| Trained vampires | 261 | 232 (**89 %**) | 133.6 | 13.5 | 75 s |
| Both trained | 211 | 153 (73 %) | 122.0 | 3.0 | 106 s |

### What it means

- **The vampire team works:** against the scripted partner the player dies in 89 % of the episodes instead of 43 %, and
  twice as fast (75 s instead of 133 s). Most of this was learned early; the group reward curve stayed flat after ~1.5 M.
- **The partner learned the wrong thing (reward hacking):** its reward doubled, but it kills 8× less than the scripted
  partner and the player dies more often (74 % instead of 43 %). Its reward pays for *any* team kill and for staying
  40–180 px from the player every decision, so standing near the player is enough; nothing pays for its own kills.
  **Do not use this partner model.** Fix the reward first (own kills / own damage dealt, smaller proximity bonus) and
  retrain (~45 min).
- The vampires were trained with this weak partner, so they should be retrained against the fixed one too.


### Run 2: partner v2 (fixed reward), evaluation `tools/ml/evaluate.sh 150`

Learning curve (mean reward per episode): -0.87 → -0.20 → +0.04 → +0.40 → +0.99 → +1.46 → +1.8, still rising at 5 M.

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| Scripted (baseline) | 172 | 71 (41 %) | 108.5 | 26.7 |
| Trained partner v2 | 131 | 86 (66 %) | 125.1 | **6.1** (v1: 3.4) |
| Trained vampires | 156 | 144 (**92 %**) | 140.7 | 15.4 |
| Both trained (partner v2) | 136 | 109 (80 %) | 133.1 | 5.5 |

- **Partner v2 is better than v1** (kills 3.4 → 6.1, player deaths 74 % → 66 %) **but still clearly worse than the scripted
  partner** (26.7 kills, 41 % deaths). The scripted partner stays the one to use.
- The trained vampires are confirmed: 92 % player deaths (scripted 41 %), episodes twice as short.
- Next for the partner: its curve was still rising, so (a) start from the scripted partner instead of random weights
  (record its play, behaviour cloning / GAIL, then RL), which skips the long "learn to shoot at all" phase, and/or
  (b) train longer (10-20 M). Then retrain the vampires against the better partner.

## Run 3 (overnight 2026-12-19/20): partner v3 starts from the scripted partner

Partner v1/v2 learned from scratch and stayed far below the script. v3 first copies the scripted partner
(behaviour cloning from recorded demos, fading out over 4 M steps) and then improves with RL (reward v2).

| # | Step | Status |
|---|---|---|
| 8 | Demo recording (`-afterhourRecordDemos`, `tools/ml/record_demos.sh partner 180`): 8 files, 127 MB in `ml/demos/partner` (git-ignored). Replayed script plays like the real one (27.2 partner kills / episode vs 26.7) | done 23:55 |
| 9 | Partner v3: `AH_CONFIG=ml/config/partner_bc.yaml nohup tools/ml/train.sh partner partner_v3 > ml/results/partner_v3.out 2>&1 &` (15 M steps, ~900 steps/s) | done 03:02 (15 M steps, reward → ~7) |
| 10 | When 9 is done: `cp ml/results/partner_v3/AfterHourPartner.onnx Assets/_Project/ML/Models/`, `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 150 > ml/results/eval_v3.out`, results below | done 03:13: v3 does **not** beat the script (21.3 vs 26.3 kills, 61 % vs 40 % deaths) |
| 10b | v3 still rising (+7 at 15 M): continue it to 25 M: `AH_CONFIG=ml/config/partner_bc.yaml AH_MAX_STEPS=25000000 nohup tools/ml/train.sh partner partner_v3 --resume > ml/results/partner_v3b.out 2>&1 &`, then step 10 again (copy, build, `evaluate.sh 150 > ml/results/eval_v3b.out`) | done ~04:40 (25 M steps) |
| 11 | skipped 05:26: v3 does not beat the script (see below). **Only if v3 (after 10b) beats the scripted partner** (more partner kills and fewer player deaths than `scripted`): vampires v2 against it: `AH_INFER=partner AH_MAX_STEPS=8000000 nohup tools/ml/train.sh vampire vampire_v2 > ml/results/vampire_v2.out 2>&1 &` (~2.2 h), then copy `AfterHourVampire.onnx`, build, `evaluate.sh 150`. If v3 does not beat it: skip, write why. | open |
| 12 | Results + morning summary below, `docs/ML_TODO.md`, commit (models only if better) + push | done 05:30 |

Note: the first v3 start ran at ~450 steps/s because behaviour cloning used the whole demo buffer on every update
(`samples_per_update` default 0); now 8192 samples per update, ~900 steps/s.

### Run 3 log

- 00:02 partner v3 started (15 M steps → ~04:45).
- 00:28 check: partner v3 1.33 M / 15 M, mean reward 0.658, running.
- 00:58 check: partner v3 2.87 M / 15 M, mean reward 2.054, running.
- 01:28 check: partner v3 4.86 M / 15 M, mean reward 4.421, running.
- 01:58 check: partner v3 8.14 M / 15 M, mean reward 5.776, running.
- 02:28 check: partner v3 11.44 M / 15 M, mean reward 5.903, running.
- 02:58 check: partner v3 14.67 M / 15 M, mean reward 6.980, running.
- 03:02 partner v3 done, model in the app; evaluation running (step 10).
- 03:13 evaluation v3: scripted 40 % deaths / 26.3 partner kills; v3 61 % / 21.3 (v2: 66 % / 6.1); trained vampires +
  scripted partner 91 %, + v3 partner 61 % (v3 protects better than the script against the trained vampires).
  v3 does not beat the script → step 11 skipped for now; continuing v3 to 25 M (step 10b).
- 03:28 check: partner v3 (10b) 16.56 M / 25 M, mean reward 5.723, running.
- 03:58 check: partner v3 (10b) 19.81 M / 25 M, mean reward 8.231, running.
- 04:28 check: partner v3 (10b) running.
- 04:40 partner v3 at 25 M done, model in the app; evaluation running (step 10 again).
- 04:58 check: evaluation of v3 (25 M) running.
- 04:59 evaluation v3 at 25 M (150 s per setup): scripted 41 % deaths / 108.5 damage / 26.7 partner kills;
  v3 47 % / 109.3 / **27.2** (team kills 162 vs 130). About level with the script, not clearly better (the 6 points
  of deaths are within the noise of ~110 episodes). Longer evaluation (400 s per setup) to decide step 11.
- 05:26 long evaluation (400 s per setup, ~300-460 episodes each): v3 does not beat the script → step 11 skipped.
- 05:30 results + summary written, committed and pushed; check loop stopped.

### Run 3 results: partner v3 (behaviour cloning from the script, then RL, 25 M steps)

Long evaluation `tools/ml/evaluate.sh 400` (start waves 8-30, bot player, ± = one standard error):

| Setup | Episodes | Player deaths | Damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| Scripted (baseline) | 464 | 43 % ±2 | 109.5 | 25.7 |
| Partner v3 (25 M) | 322 | 58 % ±3 | 121.7 | 25.0 |
| Trained vampires | 409 | 89 % ±2 | 134.8 | 14.8 |
| Both trained | 296 | 66 % ±3 | 122.7 | 16.4 |

Player deaths by start wave (scripted vs v3 partner): waves 8-15 14 % vs 24 %, 16-23 55 % vs 65 %, 24-30 65 % vs 83 %.

All partner versions (150 s evaluations unless noted):

| Partner | How | Partner kills / episode | Player deaths |
|---|---|---|---|
| Scripted | - | 26.7 | 41 % |
| v1 | RL from scratch, reward paid any team kill | 3.4 | 74 % |
| v2 | RL from scratch, own kills / damage (5 M) | 6.1 | 66 % |
| v3 at 15 M | copy the script, then RL | 21.3 | 61 % |
| v3 at 25 M | same, 10 M more | 27.2 (long eval: 25.0) | 47 % (long eval: 58 %) |

## Morning summary (2026-12-20)

- **Vampire team (MA-POCA): works.** With trained vampires the bot player dies in ~89 % of episodes instead of ~43 %,
  in about half the time. Model: `Assets/_Project/ML/Models/AfterHourVampire.onnx` (trained against partner v1).
- **Partner: much better, not yet better than the script.** Copying the script first (behaviour cloning) was the
  big step: kills 6 → 25-27 per episode. But the player still dies more often with it (58 % vs 43 %): it kills as
  much as the script but protects the player less. Model in the repo: v3 at 25 M (the best so far).
- **Against the trained vampires, v3 helps more than the script** (66 % vs 89 % player deaths), so it is not useless:
  it handles smarter vampires better.
- Not done (on purpose): retraining the vampires against v3, because v3 is not better than the script.
- ML is still off in the game; the game plays with the scripted brains.

### Ideas for the next partner round
1. Weigh protecting the player higher: player damage -0.01 → -0.03 per HP, player death -2 → -4; continue v3 from 25 M.
2. Train the partner against a mix of scripted and trained vampires (it already does better against trained ones).
3. Keep some imitation during RL (GAIL with the demos) so it does not drift away from the script's positioning.

## Run 4 (2026-12-20 day): partner v4 + polished results

| # | Step | Status |
|---|---|---|
| 13 | Partner v4 = v3 fine-tuned with reward v3 (player damage -0.03/hp, player death -4) against scripted + trained vampires (half the arenas each): `AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 nohup tools/ml/train.sh partner partner_v4 --init=partner_v3 > ml/results/partner_v4.out 2>&1 &` (10 M) | done ~11:35 (10 M) |
| 14 | Evaluate v4: copy `ml/results/partner_v4/AfterHourPartner.onnx` to `Assets/_Project/ML/Models/` (keep v3 as `ml/results/partner_v3/AfterHourPartner.onnx`), `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 400 > ml/results/eval_v4.out` | done 12:03 |
| 15 | skipped 12:03: v4 at the script's level, not clearly better; v4 (better than v3) kept in the repo. If v4 beats the script (fewer player deaths, kills at least ~25): vampires v2 against v4 (`AH_INFER=partner AH_MAX_STEPS=8000000 ... train.sh vampire vampire_v2`), evaluate. Otherwise keep the better partner model (v3 or v4) in the repo. | open |
| 16 | Polish: `tools/ml/plot_results.py` charts, `docs/ML_RESULTS.md`, `ml/README.md`, REPORT section + PDF, ML_TODO; tests; commit + push | done |

### Run 4 log

- 09:52 partner v4 started from v3 (~1,750 steps/s → ~11:30).
- 10:23 check: partner v4 3.16 M / 10 M, mean reward 1.355, running.
- 10:53 check: partner v4 6.10 M / 10 M, mean reward 0.631, running.
- 11:23 check: partner v4 8.94 M / 10 M, mean reward 2.617, running.
- 11:36 partner v4 done, model in the app; long evaluation running (step 14).
- 11:53 check: long evaluation of v4 running (step 14).
- 12:03 long evaluation v4 (`ml/results/eval_20261220_1136`): scripted 43 % ±2 player deaths / 25.7 partner kills,
  v4 47 % ±3 / 27.9 (damage taken 109.7 vs 109.5), trained vampires 89 %, both trained 64 %. v4 is at the script's
  level, not clearly better → step 15 skipped; v4 kept as the partner model.
- Polish: `docs/ML_RESULTS.md` (charts `docs/ml/`), `ml/README.md`, REPORT section 9 + PDF, ML_TODO. Committed and pushed.

## Run 5 (2026-12-20 afternoon): finish the to-do

| # | Step | Status |
|---|---|---|
| 17 | Partner v5 = v4 + GAIL (strength 0.05, script demos), mixed opponents, slots per hero: `AH_CONFIG=ml/config/partner_gail.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 nohup tools/ml/train.sh partner partner_v5 --init=partner_v4 > ml/results/partner_v5.out 2>&1 &` (10 M) | done ~16:00 (10 M) |
| 18 | Evaluate v5: keep `Assets/_Project/ML/Models/AfterHourPartner.onnx` (v4) as `ml/results/partner_v4/AfterHourPartner.onnx`; copy v5 in, `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 400 > ml/results/eval_v5.out`. Keep whichever of v4/v5 has fewer player deaths. | done 16:30: **v4 kept** (v5 worse) |
| 19 | Vampires v2 (attack slots on, against the best partner; **3 M steps**: the first team plateaued after ~1.5 M): `AH_INFER=partner AH_MAX_STEPS=3000000 nohup tools/ml/train.sh vampire vampire_v2 > ml/results/vampire_v2.out 2>&1 &`, then copy `AfterHourVampire.onnx`, build, `evaluate.sh 400 > ml/results/eval_vamp_v2.out` | done 17:47 |
| 20 | Charts (`plot_results.py`), ML_RESULTS, REPORT section 9 + PDF, ML_TODO, AI build rebuilt, tests, commit + push | done |

### Run 5 log

- 14:01 partner v5 started from v4 (~1,250 steps/s → ~16:15). Meanwhile: slots per hero, AI build, play recording (committed).
- 14:23 check: partner v5 1.82 M / 10 M, mean reward 1.315, running.
- 14:53 check: partner v5 4.25 M / 10 M, mean reward 0.846, running.
- 15:23 check: partner v5 6.89 M / 10 M, mean reward -0.239, running.
- 15:30 plan change (Mohamad: the later rounds only oscillate): no more 'train longer' rounds; v5 finishes and is evaluated once, vampires v2 with 3 M steps instead of 8 M (they plateaued after ~1.5 M). Further gains need changes to observations / rewards / self-play.
- 15:53 check: partner v5 9.59 M / 10 M, mean reward -0.830, running.
- 16:00 partner v5 done; evaluation of v5 (evaluate.sh 300) and v4 in the same build (attack slots per hero on) running.
- 16:23 check: evaluation of v5 / v4 running (step 18).
- 16:30 evaluation in the same build (attack slots per hero on; `eval_20261220_1600`, v4: `eval_v4_slots`):
  scripted 36 % ±3 player deaths / 26.2 partner kills; **v4 41 % ±3 / 28.3** (damage 101.3 vs 106.1);
  **v5 48 % / 13.9** (worse: GAIL + more steps did not help); trained vampires 89 %, both trained (v5) 68 %.
  v4 stays the partner model. Note: with per-hero slots the scripted baseline is 36 % (shared slots: 28 %, no slots: 44 %).
- 16:31 vampires v2 started (3 M, attack slots on, partner v4 in inference).
- 16:53 check: vampires v2 1.46 M / 3 M, group reward 0.278, running.
- 17:17 vampires v2 done; final evaluation (evaluate.sh 400, partner v4 + vampires v2) running.
- 17:23 check: final evaluation running (step 19).
- 17:47 final evaluation (`eval_20261220_1720`, partner v4 + vampires v2, slots per hero): scripted 33 % ±2 player deaths /
  26.7 partner kills; AI partner v4 50 % ±3 / 25.1; AI vampires v2 88 % ±2; both AI 60 % ±3. Vampires v2 kept
  (trained under the current rules). Charts, ML_RESULTS, REPORT section 9 + PDF, ML_TODO updated; AI build rebuilt
  with partner v4 + vampires v2; committed and pushed.

## Run 6 (night 2026-12-20/21): a partner that beats the script

Why the partner failed so far: the scripted partner sees all vampires, knows which one threatens the player and checks
walls; the network only saw the 6 vampires nearest to itself. v6 gets those inputs (+28: threats to the player, line of
sight, crowding) and a protection reward (+0.01/hp, +0.2 per kill on vampires within 100 px of the player).
**Goal: fewer player deaths than the script in the same build** (final evaluation: script 33 % ±2).

| # | Step | Status |
|---|---|---|
| 21 | Demos of the script with the new inputs: `ml/demos/partner_v6` (8 files, 160 MB) | done 18:08 |
| 22 | Partner v6: `AH_CONFIG=ml/config/partner_v6.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 nohup tools/ml/train.sh partner partner_v6 > ml/results/partner_v6.out 2>&1 &` (BC 4 M, 20 M total) | done 22:25 (20 M) |
| 23 | Evaluate v6: keep v4 (`ml/results/partner_v4/AfterHourPartner.onnx`); copy `ml/results/partner_v6/AfterHourPartner.onnx` into `Assets/_Project/ML/Models/`, `tools/ml/build_training.sh`, `tools/ml/evaluate.sh 400 > ml/results/eval_v6.out` | done 22:53: v6 does **not** beat the script vs scripted vampires (50 % vs 33 %), but vs trained vampires 45 % (script 87 %, v4 60 %) |
| 24 | done 00:33: v7 not better (50 % / AI vampires 57 %); **changed:** against scripted vampires only (no AH_INFER), because that is the game where the partner must beat the script and v6 already handles the trained ones. **Only if v6 does not beat the script:** round 2 = reward v5 in `RewardSpec` (PartnerThreatDamage 0.02, PartnerThreatKill 0.4, PartnerDown -1.0), tests, `tools/ml/build_training.sh`, `AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 AH_MAX_STEPS=8000000 nohup tools/ml/train.sh partner partner_v7 --init=partner_v6 > ml/results/partner_v7.out 2>&1 &`, then evaluate like 23 (`eval_v7.out`). | open |
| 25 | Keep the best partner (v4 / v6 / v7) in `Assets/_Project/ML/Models/` (back to v4 if none is better), charts (`plot_results.py <eval>` with v6/v7 curves), ML_RESULTS, ML_CONTRACT (partner inputs), REPORT 9 + PDF, ML_TODO, AI build, tests, commit + push | done: **v6 kept** |

### Run 6 log

- 18:08 partner v6 started (~700 steps/s during behaviour cloning, faster after 4 M → ~22:40).
- 18:24 check: partner v6 0.70 M / 20 M, mean reward -3.065, running.
- 18:54 check: partner v6 2.11 M / 20 M, mean reward -3.003, running.
- 19:24 check: partner v6 3.51 M / 20 M, mean reward 1.708, running.
- 19:54 check: partner v6 5.89 M / 20 M, mean reward 0.538, running.
- 20:24 check: partner v6 8.74 M / 20 M, mean reward 2.416, running.
- 20:54 check: partner v6 11.55 M / 20 M, mean reward 5.380, running.
- 21:24 check: partner v6 14.33 M / 20 M, mean reward 7.039, running.
- 21:54 check: partner v6 17.15 M / 20 M, mean reward 5.937, running.
- 22:24 check: partner v6 19.95 M / 20 M (2 M averages rising in every block: -2.9 → +5.3), finishing.
- 22:26 partner v6 done; model in the app; evaluation running (step 23).
- 22:53 evaluation v6 (`eval_20261220_2226`): scripted 33 % ±2 / 26.7 kills; v6 50 % ±3 / 20.8; trained vampires +
  scripted partner 87 %; trained vampires + v6 **45 %** (v4: 60 %). Not better than the script in the default game →
  round 2 (v7): reward v5 (threat damage 0.02, threat kill 0.4, partner down -1), from v6, 8 M, scripted vampires only.
- 22:56 check: partner v7 0.24 M / 8 M, mean reward 8.448, running.
- 23:24 check: partner v7 3.43 M / 8 M, mean reward 13.441, running.
- 00:00 partner v7 done (8 M); model in the app; evaluation running.
- 00:23 check: evaluation of v7 running.
- 00:28 check: v7 evaluation on its last setup (both trained), ~5 min left.
- 00:33 evaluation v7 (`eval_20261221_0006`): scripted 33 % ±2; v7 50 % ±3 / 21.9 kills; trained vampires 83 %; both 57 %.
  No partner beats the script in the normal game; **v6 kept** (same 50 % there, best against the AI vampires: 45 %).
  All trained partners stop at ~50 %: next is to find that ceiling (ML_RESULTS → partner, ML_TODO). Docs, charts,
  AI build updated; committed and pushed.

## Run 7 (night 2026-12-21): the ~50 % ceiling

Suspicion: a vampire holding a *partner* attack slot also hurts the player when it touches him, so a partner that stays
close to the player brings extra attackers. New: `slotOwnerOnly` (enemies.json; `-afterhourSlotOwnerOnly`), per-episode
partner–player distance and hits from partner-slot vampires (`tools/ml/probe_partner.sh`).

| # | Step | Status |
|---|---|---|
| 26 | Probe: script vs v6, rule off/on (`tools/ml/probe_partner.sh 300 > ml/results/probe_partner.out`) | done 01:22: **suspicion wrong** (hits from partner slots 1–6 %, rule changes nothing); real gap: distance (script 49 px, v6 109 px) |
| 27 | skipped (not confirmed; `slotOwnerOnly` stays false). If hits from partner slots are a real share: set `"slotOwnerOnly": true` in `Assets/_Project/Config/enemies.json` (+ GameConfig default), tests, `tools/ml/build_training.sh`. If v6 then beats the script (fewer player deaths): skip 28. | open |
| 28 | **changed:** reward v6 = proximity band 30–80 px at ±0.002 (was 40–180 px at ±0.0002), retrain from v6 (current rules) — done 03:13: **v8 42 %** (v6 50 %, script 33 %), 96 px from the player. Original plan: retrain from v6 under the new rule: `AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 AH_MAX_STEPS=8000000 nohup tools/ml/train.sh partner partner_v8 --init=partner_v6 > ml/results/partner_v8.out 2>&1 &`, copy model, build, `evaluate.sh 400 > ml/results/eval_v8.out`; keep the best partner (v6 back if v8 is not better) | open |
| 28b | v9: proximity ±0.005 (reward v7), from v8, 8 M: `AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 AH_MAX_STEPS=8000000 nohup tools/ml/train.sh partner partner_v9 --init=partner_v8 > ml/results/partner_v9.out 2>&1 &`, copy, build, `evaluate.sh 400 > ml/results/eval_v9.out`; keep the partner with the fewest player deaths against scripted vampires (v8 if v9 is not better) | done 05:03: v9 47 % (68 px), **v8 kept** |
| 29 | Results in ML_RESULTS / balance_probe / ASSUMPTIONS A27 / ML_TODO / REPORT 9 + PDF, AI build, tests, commit + push | done |

### Run 7 log

- 01:10 probe started (script vs v6 x rule off/on, 5 min each).
- 01:22 probe (`probe_partner_20261221_0102`): script 35 % / 49 px from the player / 6 % of hits from partner-slot vampires;
  v6 53 % / 109 px / 1 %; owner-only rule: script 41 %, v6 52 % (no effect) → suspicion wrong, rule not adopted.
  The real gap is distance: v6 fights twice as far from the player. Reward v6: proximity band 30–80 px, ±0.002.
- 01:38 check: partner v8 1.53 M / 8 M, mean reward 4.363, running.
- 02:08 check: partner v8 4.47 M / 8 M, mean reward 6.744, running.
- 02:38 check: partner v8 7.38 M / 8 M, mean reward 9.931, running.
- 02:46 partner v8 done (8 M, reward +1.6 → ~+10); model in the app; evaluation running.
- 03:08 check: evaluation of v8 running.
- 03:13 evaluation v8 (`eval_20261221_0246`): scripted 33 % ±2 / 48 px; **v8 42 % ±3 / 96 px**, damage 106.0 (script
  103.6), kills 23.6; trained vampires 89 %; both 55 % (v6: 45 %). Best partner in the normal game so far; still
  twice as far from the player as the script → v9 with a stronger pull (±0.005).
- 03:38 check: partner v9 2.46 M / 8 M, mean reward 9.505, running.
- 04:08 check: partner v9 5.43 M / 8 M, mean reward 7.381, running.
- 04:36 partner v9 done (8 M); model in the app; evaluation running.
- 04:38 check: evaluation of v9 running.
- 05:03 evaluation v9 (`eval_20261221_0435`): v9 47 % ±3 / 68 px / 19.3 kills – closer but fighting less. **v8 kept**
  (42 %); reward constants back to v6 (proximity ±0.002). Results written, AI build rebuilt, committed and pushed.

### Run 7b: partner v10 (reward the script's position)

| # | Step | Status |
|---|---|---|
| 30 | Partner v10: shaping = `RewardSpec.PartnerPosition` (distance to `PartnerLogic.FollowPoint`, ±0.003, range 60 px) instead of the distance band; from v8, 8 M: `AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 AH_MAX_STEPS=8000000 nohup tools/ml/train.sh partner partner_v10 --init=partner_v8 > ml/results/partner_v10.out 2>&1 &` | done ~06:30 (8 M) |
| 31 | Copy v10 in, build, `evaluate.sh 400 > ml/results/eval_v10.out`; keep v10 only if fewer player deaths than v8 (42 %), else v8 back (and the v8 shaping back in `PartnerAgent.Shaping`); docs, AI build, tests, commit + push | done 06:56: **v10 37 % ±3** (script 33 % ±2) → kept |
- 05:08 check: partner v10 0.18 M / 8 M, mean reward 4.397, running (step 30; the loop stays until step 31 is pushed).
- 05:38 check: partner v10 3.17 M / 8 M, mean reward 9.247, running.
- 06:08 check: partner v10 6.09 M / 8 M, mean reward 1.601, running.
- 06:31 partner v10 done; model in the app; evaluation running (step 31).
- 06:38 check: evaluation of v10 running.
- 06:56 evaluation v10 (`eval_20261221_0629`): scripted 33 % ±2 / 103.6 damage / 26.7 kills / 48 px; **v10 37 % ±3 / 101.2 /
  24.3 / 88 px** – level with the script within the noise, best partner so far; trained vampires 87 %; both 54 %.
  v10 kept. Its curve was still rising (+4.8 → +8.7 per 1 M) → v11 = v10 + 8 M, same reward; keep the better one.
- 06:58 partner v11 started (`AH_CONFIG=ml/config/partner_finetune.yaml AH_INFER=vampire AH_INFER_SHARE=0.5 AH_MAX_STEPS=8000000 tools/ml/train.sh partner partner_v11 --init=partner_v10`); then copy, build, `evaluate.sh 400 > ml/results/eval_v11.out`, keep the partner with fewer player deaths (v10 if equal), docs, AI build, tests, push.
- 07:08 check: partner v11 1.25 M / 8 M, mean reward 7.550, running.
- 07:38 check: partner v11 4.25 M / 8 M, mean reward 18.724, running.
- 08:08 check: partner v11 7.18 M / 8 M, mean reward 13.443, running.
- 08:16 partner v11 done (8 M); model in the app; evaluation running.
- 08:38 check: evaluation of v11 running.
- 08:45 evaluation v11 (`eval_20261221_0818`): v11 55 % ±3 / 20.9 kills / 81 px – much worse than v10 although its
  training reward stayed at v10's level (averages 5.3 → 7.2; single summaries of +13…+18 were noise) – correction 09:10. **v10 stays the partner.** Final docs,
  charts, REPORT + PDF, AI build, tests; committed and pushed; night loop stopped.

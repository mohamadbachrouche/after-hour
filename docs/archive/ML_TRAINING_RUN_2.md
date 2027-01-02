# Training log of the 9 runs after the review (24-25 December 2026)

Continues `docs/archive/ML_TRAINING_RUN.md` (runs v1-v11). What the runs mean: `docs/archive/ML_HISTORY.md`. Curves: `docs/ml/learning_curves.png`,
raw data in `docs/ml/data/` (`learning_curves.csv`, `runs.csv`). Collected on 29 December 2026 from `ml/results/` on Hamoudi's Mac.
Times are local (CET). Every number is read from the named source file; where nothing survives it says **no log**. The output of the four copying runs and of the
tests was not saved as files; it was recovered from the console record of that night: `docs/ml/data/late_runs_recovered.md` (**recovered**). "Documented" means it
comes from the repository, not from a log of the run.

## The night in short

| Time | What happened |
|---|---|
| 24 Dec 22:35 | `vampire_v3` and `partner_v12` start side by side: rules now enforced, ML-Agents imitation, then trial and error |
| 25 Dec 00:25 | `vampire_v3` finishes (4 M steps). In the test, a game with only neural vampires is far too easy |
| 00:37 | `vampire_v4` starts: every vampire neural, own hits paid, copying the script for the whole run |
| 00:50 | The factor-3 error in the ML-Agents imitation has been found by now: the first copies made with our own `clone.py`, `vampire_c0` and `partner_c0`, are saved |
| 00:51 | `vampire_v4` (0.2 M steps) and `partner_v12` (4.55 M steps) are stopped |
| 01:00-01:01 | Second round with samples from the networks' own games: `vampire_c1` and `partner_c1`, the two networks in the game |
| 01:06 | `partner_r1` and `vampire_r1` start: trial and error on top of c1. Their reward does not rise |
| 02:26 | `partner_r1` finishes (3 M steps) |
| 02:38 | `vampire_r1` is stopped after 1.35 M steps. The final test starts and ends at 02:54 |

## What exists

| Run | Trainer log (.out) | Player logs | Event file | configuration.yaml | Checkpoints (.pt) | clone.py output | Test logs |
|---|---|---|---|---|---|---|---|
| `vampire_v3` | yes | 3 | yes | yes | 10 | - | recovered |
| `vampire_v4` | yes | 3 | yes | no | 0 | - | not tested |
| `partner_v12` | yes | 2 | yes | no | 10 | - | recovered |
| `partner_c0` | no | 0 | no | no | 1 | recovered | recovered |
| `vampire_c0` | no | 0 | no | no | 1 | recovered | recovered |
| `partner_c1` | no | 0 | no | no | 1 | recovered | `eval_final` |
| `vampire_c1` | no | 0 | no | no | 1 | recovered | `eval_final` |
| `partner_r1` | yes | 2 | yes | yes | 11 | - | recovered |
| `vampire_r1` | yes | 3 | yes | no | 6 | - | recovered |

"Recovered": no log file, but the console output was found, see below and `docs/ml/data/late_runs_recovered.md`.
The teacher recordings themselves (`.bin`) are gone. `ml/results/eval_final.out` is **not** the output of `eval_final`: it belongs to `eval_20261220_1720`.

## vampire_v3

- Command (`vampire_v3/run_logs/timers.json`): `~/.afterhour-ml/venv/bin/mlagents-learn ml/config/vampire_v3.yaml --env=Builds/Training/AfterHourTraining.app --no-graphics --num-envs=3 --run-id=vampire_v3 --results-dir=ml/results --env-args -afterhourTrain vampire -afterhourStartWaves 1-30`
- Start line (`vampire_v3.out`): `Training vampire: run vampire_v3, start waves 1-30, infer none, 3 game copies, results in ml/results`
- Documented command (`git show 2a138eb:ml/config/vampire_v3.yaml`): `AH_CONFIG=ml/config/vampire_v3.yaml tools/ml/train.sh vampire vampire_v3`
- Settings (`vampire_v3.out`): poca, learning rate 0.0003, batch 1024, buffer 10240, beta 0.005, epsilon 0.2, max steps 4,000,000, ML-Agents imitation: `ml/demos/vampire`, 1,500,000 steps, strength 0.5
- Weights from: none, started from zero (`init_path: None` in `vampire_v3.out`)
- First event 24 Dec 22:35:22, last logged step 25 Dec 00:25:45 (event file). Last step 4,000,000 after 6,628 s = 604 steps/s on average (`vampire_v3.out`).

Reward (event file, single 50,000-step summaries, not smoothed):

| Time | Step | Mean reward | Group reward |
|---|---|---|---|
| 24 Dec 22:36:21 | 50,000 | -0.036 | 1.299 |
| 24 Dec 22:46:51 | 500,000 | -0.017 | 0.465 |
| 24 Dec 23:01:48 | 950,000 | -0.006 | 0.775 |
| 24 Dec 23:11:34 | 1,350,000 | -0.009 | 0.402 |
| 24 Dec 23:28:12 | 1,800,000 | -0.021 | 0.753 |
| 24 Dec 23:40:47 | 2,250,000 | -0.016 | 0.461 |
| 24 Dec 23:53:04 | 2,700,000 | -0.022 | 1.271 |
| 25 Dec 00:04:16 | 3,100,000 | -0.019 | 1.440 |
| 25 Dec 00:15:13 | 3,550,000 | -0.007 | 0.554 |
| 25 Dec 00:25:45 | 4,000,000 | -0.012 | 0.980 |

- Checkpoints written (`vampire_v3.out`): 499,992, 999,940, 1,499,942, 1,999,909, 2,499,996, 2,999,947, 3,499,913, 3,999,977, 4,000,105.
- End: finished, final model exported. No crash and resume in the log. `vampire_v3.out` last written 25 Dec 00:25:46.
- After the training ended, the shell script itself reported `tools/ml/train.sh: line 52: syntax error near unexpected token `('`. The model was already exported.
- Exceptions in the game logs (`vampire_v3/run_logs/Player-*.log`): none.
- Test (recovered; seeds 1 and 2, 200 s, every vampire neural): player dies in 3 % ±2 (72 games), script 46 % ±3 (376 games). A quick check with only 16 games gave 6 %. With 12 neural vampires among scripted ones, as in training: 45 % (40 games).

## vampire_v4

- Exact command: **no log** (`timers.json` is only written when a run finishes).
- Start line (`vampire_v4.out`): `Training vampire: run vampire_v4, start waves 1-30, infer none, 3 game copies, results in ml/results`
- Documented command (`git show bd4ed02:ml/config/vampire_v4.yaml`): `AH_CONFIG=ml/config/vampire_v4.yaml tools/ml/train.sh vampire vampire_v4`
- Settings (`vampire_v4.out`): poca, learning rate 0.0003, batch 1024, buffer 10240, beta 0.001, epsilon 0.2, max steps 5,000,000, ML-Agents imitation: `ml/demos/vampire`, 8,000,000 steps, strength 1.0
- Weights from: none, started from zero (`init_path: None` in `vampire_v4.out`)
- First event 25 Dec 00:37:04, last logged step 25 Dec 00:50:54 (event file). Last step 200,000 after 837 s = 239 steps/s on average (`vampire_v4.out`).

Reward (event file, single 50,000-step summaries, not smoothed):

| Time | Step | Mean reward | Group reward |
|---|---|---|---|
| 25 Dec 00:39:47 | 50,000 | -0.013 | not logged |
| 25 Dec 00:44:00 | 100,000 | -0.047 | 0.009 |
| 25 Dec 00:47:10 | 150,000 | -0.063 | 0.015 |
| 25 Dec 00:50:54 | 200,000 | -0.048 | 0.053 |

- Checkpoints written (`vampire_v4.out`): none.
- End: stopped from outside before the step limit (`Terminated: 15`); the `EOFError` / `BrokenPipeError` lines of the game copies follow from that. No crash and resume in the log. `vampire_v4.out` last written 25 Dec 00:51:07.
- Exceptions in the game logs (`vampire_v4/run_logs/Player-*.log`): none.
- Test: none, it was stopped before the first checkpoint.

## partner_v12

- Exact command: **no log** (`timers.json` is only written when a run finishes).
- Start line (`partner_v12.out`): `Training partner: run partner_v12, start waves 1-30, infer none, 2 game copies, results in ml/results`
- Documented command (`git show 2a138eb:ml/config/partner_orders.yaml`): `AH_ORDERS=1 AH_CONFIG=ml/config/partner_orders.yaml tools/ml/train.sh partner partner_v12`
- Settings (`partner_v12.out`): ppo, learning rate 0.0003, batch 1024, buffer 10240, beta 0.005, epsilon 0.2, max steps 8,000,000, ML-Agents imitation: `ml/demos/partner_orders`, 10,000,000 steps, strength 0.5
- Weights from: none, started from zero (`init_path: None` in `partner_v12.out`)
- First event 24 Dec 22:37:12, last logged step 25 Dec 00:50:48 (event file). Last step 4,550,000 after 8,019 s = 567 steps/s on average (`partner_v12.out`).

Reward (event file, single 50,000-step summaries, not smoothed):

| Time | Step | Mean reward |
|---|---|---|
| 24 Dec 22:39:31 | 50,000 | -6.148 |
| 24 Dec 22:55:05 | 550,000 | -4.259 |
| 24 Dec 23:07:23 | 1,050,000 | -2.321 |
| 24 Dec 23:21:40 | 1,550,000 | -2.942 |
| 24 Dec 23:39:20 | 2,050,000 | -1.661 |
| 24 Dec 23:55:11 | 2,550,000 | -0.858 |
| 25 Dec 00:09:21 | 3,050,000 | -2.388 |
| 25 Dec 00:22:10 | 3,550,000 | -1.016 |
| 25 Dec 00:35:11 | 4,050,000 | -0.862 |
| 25 Dec 00:50:48 | 4,550,000 | 0.186 |

- Checkpoints written (`partner_v12.out`): 499,987, 999,991, 1,499,995, 1,999,990, 2,499,990, 2,999,934, 3,499,989, 3,999,875, 4,499,873.
- End: stopped from outside before the step limit (`Terminated: 15`); the `EOFError` / `BrokenPipeError` lines of the game copies follow from that. No crash and resume in the log. `partner_v12.out` last written 25 Dec 00:51:07.
- Exceptions in the game logs (`partner_v12/run_logs/Player-*.log`): none.
- Test at 4 M steps (recovered; seed 1, 200 s): player dies in 57 % ±4 (144 games), script 49 % ±4. With orders 54 % ±4, script 38 % ±4. 6 kills per game (script 31), 173 px from the player, 22 px from the spot it should hold.

## partner_c0

- Command (recovered): `clone.py partner partner_c0 <teach>/p0 --obs 130 --minutes 3`, run together with `vampire_c0`, 25 Dec 00:47:51 to 00:50:57.
- Samples: 80 s of the scripted partner with random orders, three seeds. The number of samples is **missing** (output cut off).
- Error on unseen samples: 0.433 after 48 s, 0.393 after 98 s, 0.385 after 148 s, 0.384 after 179 s.
- On samples it never saw: walking direction off by 11.9 degrees (median), speed 0.75 instead of 1.00, trigger right in 98.5 %, aim off by 3.3 degrees while shooting.
- Test (seed 1, 200 s): player dies in 40 % ±4 (168 games), script 44 % ±4 (200 games). With orders 43 % ±4, script 39 % ±4.

## vampire_c0

- Command (recovered): `clone.py vampire vampire_c0 <teach>/v0 --obs 53 --minutes 2.5`, same time as `partner_c0`.
- 120,444 samples. Error on unseen samples: 0.057 after 41 s, 0.049 after 84 s, 0.047 after 128 s.
- On samples it never saw: walking direction off by 1.0 degree (median), speed 0.97 instead of 1.00, throw button right in 100.0 % (pressed 1.2 %).
- Test (seed 1, 200 s): player dies in 38 % ±6 (56 games), script 44 % ±4. With both networks 23 % ±6 (48 games).

## partner_c1

- Command (recovered): `clone.py partner partner_c1 <teach>/p0 <teach>/p1 <teach>/b1 --obs 130 --minutes 5 --init partner_c0`. Recording round 2 and training: 25 Dec 00:55:07 to 01:01:40.
- 543,583 samples. The error over time is **missing** (the output was filtered), so there is no curve.
- On samples it never saw: walking direction off by 9.7 degrees (median), speed 0.80 instead of 1.00, trigger right in 98.7 %, aim off by 3.9 degrees while shooting.
- First test (seed 2, 240 s): player dies in 42 % ±3 (200 games), script 44 % ±3 (232 games). With orders 45 % ±4, script 45 % ±3.
- Final test: `eval_final`, 25 Dec 02:38-02:54, `AH_SEEDS="31 32 33 34" AH_JOBS=6 tools/ml/evaluate.sh 230`, table below.

## vampire_c1

- Command (recovered): `clone.py vampire vampire_c1 <teach>/v0 <teach>/v1 <teach>/b1 --obs 53 --minutes 4 --init vampire_c0`, same time as `partner_c1`.
- 1,029,499 samples. The error over time is **missing**, as for `partner_c1`.
- On samples it never saw: walking direction off by 0.6 degrees (median), speed 0.98 instead of 1.00, throw button right in 100.0 % (pressed 1.1 %).
- First test (seed 2, 240 s): player dies in 42 % ±6 (64 games), script 44 % ±3. With both networks 28 % ±5 (72 games).
- Final test: `eval_final`, see `partner_c1`.

## partner_r1

- Command (`partner_r1/run_logs/timers.json`): `~/.afterhour-ml/venv/bin/mlagents-learn ml/config/partner_rl.yaml --env=<temp>/t7b/Train.app --no-graphics --num-envs=2 --run-id=partner_r1 --results-dir=ml/results --base-port=5105 --initialize-from=partner_c1 --env-args -afterhourTrain partner -afterhourStartWaves 1-30 -afterhourInfer vampire -afterhourInferShare 0.5 -afterhourOrders`
- Start line (`partner_r1.out`): `Training partner: run partner_r1, start waves 1-30, infer vampire, 2 game copies, results in ml/results`
- Settings (`partner_r1.out`): ppo, learning rate 0.0001, batch 1024, buffer 10240, beta 0.001, epsilon 0.1, max steps 3,000,000, ML-Agents imitation: none
- Weights from: `partner_c1` (`partner_r1.out`)
- First event 25 Dec 01:06:29, last logged step 25 Dec 02:26:27 (event file). Last step 3,000,000 after 4,802 s = 625 steps/s on average (`partner_r1.out`).

Reward (event file, single 50,000-step summaries, not smoothed):

| Time | Step | Mean reward |
|---|---|---|
| 25 Dec 01:07:33 | 50,000 | 13.007 |
| 25 Dec 01:20:09 | 400,000 | 13.262 |
| 25 Dec 01:28:43 | 700,000 | 12.142 |
| 25 Dec 01:38:28 | 1,050,000 | 14.491 |
| 25 Dec 01:48:20 | 1,350,000 | 11.027 |
| 25 Dec 01:56:55 | 1,700,000 | 12.639 |
| 25 Dec 02:03:50 | 2,000,000 | 12.639 |
| 25 Dec 02:11:47 | 2,350,000 | 12.083 |
| 25 Dec 02:18:27 | 2,650,000 | 11.892 |
| 25 Dec 02:26:27 | 3,000,000 | 12.498 |

- Checkpoints written (`partner_r1.out`): 249,914, 499,944, 749,996, 999,908, 1,249,920, 1,499,998, 1,749,994, 1,999,923, 2,249,939, 2,499,979, 2,749,966, 2,999,938, 3,000,322. Still on disk: 999,908, 1,249,920, 1,499,998, 1,749,994, 1,999,923, 2,249,939, 2,499,979, 2,749,966, 2,999,938, 3,000,322.
- End: finished, final model exported. No crash and resume in the log. `partner_r1.out` last written 25 Dec 02:26:27.
- Warnings: `Failed to load for module Optimizer:critic. Initializing`; `Failed to load for module Optimizer:value_optimizer. Initializing`.
- Exceptions in the game logs (`partner_r1/run_logs/Player-*.log`): none.
- Tests against `partner_c1` (recovered). At 0.75 M steps, seed 3: 39 % ±5, c1 45 % ±4. Seed 11, 144 games each: c1 49 % ±4, half-way (1.5 M) 47 % ±4, final 49 % ±4. With orders, 152 games each: 41 %, 50 %, 40 %.

## vampire_r1

- Exact command: **no log** (`timers.json` is only written when a run finishes).
- Start line (`vampire_r1.out`): `Training vampire: run vampire_r1, start waves 1-30, infer partner, 3 game copies, results in ml/results`
- Documented command (`ml/README.md`): `AH_CONFIG=ml/config/vampire_rl.yaml tools/ml/train.sh vampire vampire_r1 --init=vampire_c1`
- Settings (`vampire_r1.out`): poca, learning rate 0.0001, batch 1024, buffer 10240, beta 0.001, epsilon 0.1, max steps 2,500,000, ML-Agents imitation: none
- Weights from: `vampire_c1` (`vampire_r1.out`)
- First event 25 Dec 01:06:28, last logged step 25 Dec 02:35:31 (event file). Last step 1,350,000 after 5,346 s = 253 steps/s on average (`vampire_r1.out`).

Reward (event file, single 50,000-step summaries, not smoothed):

| Time | Step | Mean reward | Group reward |
|---|---|---|---|
| 25 Dec 01:08:52 | 50,000 | 0.026 | 0.000 |
| 25 Dec 01:23:38 | 200,000 | 0.031 | 1.085 |
| 25 Dec 01:32:39 | 350,000 | 0.040 | 0.983 |
| 25 Dec 01:46:52 | 500,000 | 0.033 | 0.089 |
| 25 Dec 01:55:55 | 650,000 | 0.036 | 1.370 |
| 25 Dec 02:01:14 | 750,000 | 0.037 | 1.337 |
| 25 Dec 02:08:46 | 900,000 | 0.046 | 1.011 |
| 25 Dec 02:16:23 | 1,050,000 | 0.042 | 0.763 |
| 25 Dec 02:24:19 | 1,200,000 | 0.043 | 0.047 |
| 25 Dec 02:35:31 | 1,350,000 | 0.050 | 1.563 |

- Checkpoints written (`vampire_r1.out`): 249,921, 499,975, 749,983, 999,926, 1,249,923.
- End: stopped from outside before the step limit (`Terminated: 15`); the `EOFError` / `BrokenPipeError` lines of the game copies follow from that. No crash and resume in the log. `vampire_r1.out` last written 25 Dec 02:38:23.
- Warnings: `Failed to load for module Optimizer:adam. Initializing`; `Failed to load for module Optimizer:critic. Initializing`.
- Exceptions in the game logs (`vampire_r1/run_logs/Player-*.log`): none.
- Tests against `vampire_c1` (recovered). At 0.25 M steps, seed 3, 32 games each: 53 % ±9, c1 69 % ±8. At 1.25 M steps, seed 12: 41 % ±5 (88 games), c1 35 % ±5 (80 games). With `partner_c1` as partner: 32 % ±5, c1 36 % ±5.

## Test `eval_final` (partner_c1, vampire_c1)

Source: `ml/results/eval_final/*.log`, table by `tools/ml/eval_summary.py`.

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 832 | 39 % ±2 | – | 0 % | 11 % | 72 % | 88 % | 89 | 31.2 | 55 px | – | – |
| AI partner | 696 | 43 % ±2 | +1.5 | 0 % | 19 % | 74 % | 88 % | 94 | 25.5 | 57 px | – | – |
| AI vampires | 168 | 37 % ±4 | -0.5 | 0 % | 7 % | 72 % | 74 % | 90 | 32.5 | 57 px | – | – |
| Both AI | 160 | 44 % ±4 | +1.1 | 0 % | 15 % | 74 % | 94 % | 95 | 25.2 | 60 px | – | – |
| Orders: scripted partner | 832 | 45 % ±2 | – | 0 % | 20 % | 72 % | 87 % | 96 | 30.8 | 75 px | 10 px | 65 % |
| Orders: AI partner | 688 | 44 % ±2 | -0.3 | 0 % | 19 % | 73 % | 81 % | 98 | 24.1 | 80 px | 12 px | 54 % |

- Seeds 31, 32, 33, 34 (file names). The six setups of a seed ran at the same time (`AH_JOBS=6`, from the file time stamps).
- 230 s per run (recovered command).
- That the app contained `partner_c1` and `vampire_c1` is documented (`docs/archive/ML_HISTORY.md`); the logs do not name the network.

## Compared with docs/archive/ML_HISTORY.md

The logs and the recovered output confirm the steps, durations, sample counts and test results of all 9 runs. What they add:

1. `vampire_v3`: 3 % (72 games) is the proper test, the 6 % in an older note came from 16 games.
2. `partner_r1` trained with random F/G/H orders and with neural vampires in half of the arenas.
3. In the two early tests with **both** networks the player died less often than with the scripts (23 % ±6 and 28 % ±5 against 44 %), in 48 and 72 games.
   The larger `eval_final` did not show this (44 % ±4 against 39 % ±2).
4. Still missing: the number of samples of `partner_c0` and the error over time of the two c1 runs.

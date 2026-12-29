# Training log of the 9 runs after the review (24-25 December 2026)

Continues `docs/ML_TRAINING_RUN.md` (runs v1-v11). What the runs mean: `docs/ML_HISTORY.md`. Curves: `docs/ml/learning_curves.png`,
raw data in `docs/ml/data/` (`learning_curves.csv`, `runs.csv`). Collected on 29 December 2026 from `ml/results/` on Hamoudi's Mac.
Times are local (CET). Every number is read from the named source file; where nothing survives it says **no log**. "Documented" means it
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
| `vampire_v3` | yes | 3 | yes | yes | 10 | - | no log |
| `vampire_v4` | yes | 3 | yes | no | 0 | - | no log |
| `partner_v12` | yes | 2 | yes | no | 10 | - | no log |
| `partner_c0` | no | 0 | no | no | 1 | no log | no log |
| `vampire_c0` | no | 0 | no | no | 1 | no log | no log |
| `partner_c1` | no | 0 | no | no | 1 | no log | `eval_final` |
| `vampire_c1` | no | 0 | no | no | 1 | no log | `eval_final` |
| `partner_r1` | yes | 2 | yes | yes | 11 | - | no log |
| `vampire_r1` | yes | 3 | yes | no | 6 | - | no log |

- `clone.py` prints to the console only. Searched for its output: `After_Hour/ml`, `After_Hour/logs`, `After_Hour_bench`, `~/.afterhour-ml`, `/tmp`. Nothing found,
  so there is no `imitation_curves.csv`.
- The teacher recordings of the clone runs (`.bin` files of `record_teacher.sh`) were not found in these places either.
- `ml/results/eval_final.out` is **not** the output of `eval_final`: it is from 20 December and belongs to `eval_20261220_1720` (vampires v2).
- The only test folder from after 24 December is `eval_final`. The test numbers of v3, v12, c0, r1 and the first c1 test in `docs/ML_HISTORY.md` cannot be
  checked against a log.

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
- Test of this run or of a checkpoint: **no log**.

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
- Test of this run or of a checkpoint: **no log**.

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
- Test of this run or of a checkpoint: **no log**.

## partner_c0

- Command, start time, duration, number of samples, train/validation loss, move and aim error, button accuracy: **no log**.
- Files written: `checkpoint.pt` 25 Dec 00:50:57, `AfterHourPartner.onnx` 25 Dec 00:50:57 (time stamps of `partner_c0/AfterHourPartner/checkpoint.pt` and `partner_c0/AfterHourPartner.onnx`). This is the end of the run.
- Documented only (`ml/README.md`, general recipe, not a log of this run): `clone.py partner partner_c0 ... --minutes 3`.
- Test: **no log**.

## vampire_c0

- Command, start time, duration, number of samples, train/validation loss, move and aim error, button accuracy: **no log**.
- Files written: `checkpoint.pt` 25 Dec 00:50:26, `AfterHourVampire.onnx` 25 Dec 00:50:27 (time stamps of `vampire_c0/AfterHourVampire/checkpoint.pt` and `vampire_c0/AfterHourVampire.onnx`). This is the end of the run.
- Documented only (`ml/README.md`, general recipe, not a log of this run): `clone.py vampire vampire_c0 ... --minutes 3`.
- Test: **no log**.

## partner_c1

- Command, start time, duration, number of samples, train/validation loss, move and aim error, button accuracy: **no log**.
- Files written: `checkpoint.pt` 25 Dec 01:01:40, `AfterHourPartner.onnx` 25 Dec 01:01:40 (time stamps of `partner_c1/AfterHourPartner/checkpoint.pt` and `partner_c1/AfterHourPartner.onnx`). This is the end of the run.
- Documented only (`ml/README.md`, general recipe, not a log of this run): `clone.py partner partner_c1 ... --minutes 5 --init partner_c0`.

Test: `eval_final`, 25 Dec 2026, 02:38-02:54, seeds 31 32 33 34, six runs at a time, table below.

## vampire_c1

- Command, start time, duration, number of samples, train/validation loss, move and aim error, button accuracy: **no log**.
- Files written: `checkpoint.pt` 25 Dec 01:00:40, `AfterHourVampire.onnx` 25 Dec 01:00:40 (time stamps of `vampire_c1/AfterHourVampire/checkpoint.pt` and `vampire_c1/AfterHourVampire.onnx`). This is the end of the run.
- Documented only (`ml/README.md`, general recipe, not a log of this run): `clone.py vampire vampire_c1 ... --minutes 5 --init vampire_c0`.

Test: `eval_final`, 25 Dec 2026, 02:38-02:54, seeds 31 32 33 34, six runs at a time, table below.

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
- Test of this run or of a checkpoint: **no log**.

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
- Test of this run or of a checkpoint: **no log**.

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
- Seconds: the command was not logged. Each log spans 231-233 s from creation to the last write, so about 230 s per run (**inferred**).
- That the app contained `partner_c1` and `vampire_c1` is documented (`docs/ML_HISTORY.md`); the logs do not name the network.

## Compared with docs/ML_HISTORY.md

Confirmed by the logs: the steps and end of `vampire_v3` (4 M, 110 min), `vampire_v4` (stopped at 0.2 M), `partner_v12` (stopped at 4.55 M, "4.6 M"),
`partner_r1` (3 M, 80 min) and `vampire_r1` (stopped at 1.35 M); the checkpoints named in the tests (4 M of v12, 1.25 M of `vampire_r1`) exist; `eval_final` has
3,376 counted games and the documented percentages.

Contradictions and open points:

1. **`vampire_v3`, player dies when every vampire is neural:** `docs/ML_HISTORY.md` says 3 % ±2, `docs/ML_RESULTS.md` and the comment in
   `bd4ed02:ml/config/vampire_v4.yaml` say 6 %. No test log survives, so it cannot be decided here.
2. **`vampire_c0`, duration:** `docs/ML_HISTORY.md` says 2.5 min, the recipe in `ml/README.md` uses `--minutes 3`. No log.
3. **`vampire_c1`, duration:** `docs/ML_HISTORY.md` says 4 min, the recipe in `ml/README.md` uses `--minutes 5`. No log.
4. **Not checkable (no log):** all test results of v3, v12, c0 and r1, the first c1 test (42 %), the sample counts (0.54 M, 1.03 M) and the
   accuracy figures in `docs/ML_RESULTS.md` (direction within 1 degree, aim within 4 degrees).
5. **Not mentioned in `docs/ML_HISTORY.md`:** `partner_r1` trained with random F/G/H orders and with neural vampires in half of the arenas (its command line).

# All training runs (December 2026)

22 runs: 13 before the review of 24 December, 9 after it. Two of them are in the game: `partner_c1` and `vampire_c1`. Result and
method: `docs/ML_RESULTS.md`. Detailed logs: `docs/archive/ML_TRAINING_RUN.md` (first 13), `docs/archive/ML_TRAINING_RUN_2.md` (last 9).
Training went on in a simulator on 30 December, see [section 5](#5-after-the-22-runs-training-in-the-simulator-30-december). Those networks are not in the game.

![All 22 training runs](../ml/timeline.png)

**How to read the numbers.** "Player dies" = share of test games with a bot player. Compare a run only with the script in the *same* test
(in brackets): the tests changed. ± is one standard error.

## 1. Before the review (19-21 December, 126 M steps)

Old test: start waves 8-30, always the same seed, the bot player was changed too and its timers drifted. **The numbers are rough**, and the
imitation in v3-v11 trained at a third of the right speed (ML-Agents divides outputs by 3).

| Run | Approach | Steps | Player dies (script) | Partner kills / game | Verdict |
|---|---|---|---|---|---|
| Partner v1 | trial and error from zero, paid for any kill of the team | 5 M | 74 % (43 %) | 3.4 | stood next to the player and did nothing |
| Partner v2 | paid for its own kills and damage | 5 M | 66 % (41 %) | 6.1 | a little better |
| Partner v3 | copies the script first (ML-Agents imitation), then trial and error | 25 M | 58 % (43 %) | 25.0 | big step |
| Partner v4 | v3, protecting the player weighs more | 10 M | 47 % (43 %) | 27.9 | better |
| Partner v5 | v4, extra imitation reward (GAIL) | 10 M | 48 % (36 %) | 13.9 | worse |
| Partner v6 | new inputs: who threatens the player, line of sight | 20 M | 50 % (33 %) | 20.8 | better only against neural vampires |
| Partner v7 | v6, stronger protection reward | 8 M | 50 % (33 %) | 21.9 | no change |
| Partner v8 | v6, paid for staying close to the player | 8 M | 42 % (33 %) | 23.6 | better |
| Partner v9 | v8, pulled closer still | 8 M | 47 % (33 %) | 19.3 | worse |
| Partner v10 | v8, paid for standing where the script stands | 8 M | 37 % (33 %) | 24.3 | looked level; **fair test: 57 % ±3 (42 % ±3)** |
| Partner v11 | v10, more steps | 8 M | 55 % (33 %) | 20.9 | worse |
| Vampires v1 | team training (MA-POCA) | 8 M | 89 % (43 %) | – | exploited the missing bottle cooldown |
| Vampires v2 | the same with attack slots | 3 M | 88 % (33 %) | – | same bug; **with the cooldown: 21 % ±3 (42 % ±3)** |

The fair test of v10 and v2: three fresh seeds, only the tested role swapped, 144-288 games per row.

## 2. After the review (24-25 December)

New test (`tools/ml/evaluate.sh`): start waves 1-30, fresh seeds, only the tested role swapped, timers fixed, rules enforced in the bodies.

| Run (`ml/results/`) | Approach | Size | Player dies (script) | Verdict |
|---|---|---|---|---|
| `vampire_v3` | ML-Agents imitation + team training, rules enforced, from wave 1, 12 neural vampires per game | 4 M steps, 1 h 50 | 3 % ±2 (46 % ±3) | useless when every vampire is neural |
| `vampire_v4` | every vampire neural, own hits paid | stopped at 0.2 M | – | stopped when the factor-3 error was found |
| `partner_v12` | ML-Agents imitation + trial and error, with follow / hold / focus orders | stopped at 4.6 M | at 4 M: 57 % ±4 (49 % ±4) | obeyed "hold" (22 px) but only 6 kills (script 31), 173 px from the player |
| `partner_c0` | **own imitation with the correct scale** (`clone.py`) | 3 min | 40 % ±4 (44 % ±4) | **breakthrough** |
| `vampire_c0` | the same | 2.5 min | 38 % ±6 (44 % ±4) | **breakthrough** |
| **`partner_c1`** | c0 + samples from its own games (DAgger), 0.54 M samples | 5 min | 42 % ±3 (44 % ±3) | **in the game** |
| **`vampire_c1`** | the same, 1.03 M samples | 4 min | 42 % ±6 (44 % ±3) | **in the game** |
| `partner_r1` | trial and error (PPO) on top of c1 | 3 M steps, 1 h 20 | 49 % ±4 (c1 in the same test: 49 % ±4) | no difference, not used |
| `vampire_r1` | team training (MA-POCA) on top of c1 | stopped at 1.35 M | at 1.25 M: 41 % ±5 (c1: 35 % ±5) | no difference, not used |

**Final test of the two networks in the game** (25 December, four other seeds, 3,376 games in all setups): partner 43 % ±2, vampires 37 % ±4, both 44 % ±4,
all scripted 39 % ±2. **Repeated on 29/30 December** with the game after the code review fixes (ten seeds, 8,216 games): partner 43 % ±2, vampires 38 % ±2,
both 41 % ±2, all scripted 41 % ±1. No measurable difference to the script in either test.

## 3. Learning curves

![Reward during training](../ml/learning_curves.png)

18 of the 22 runs. The four copying runs (c0, c1) learn from samples and have no reward, see below.

- **A rising reward does not mean a better partner.** v11 continued v10 with the same reward rules: its average reward rose from 5.3 to 7.1 during the run, and in the test
  the player died more often (55 % instead of 37 %). This is why only test games decide.
- **v5** is the only partner whose reward clearly fell during most of the run (extra imitation reward). The dip of **v3** at 15 M steps is where it was stopped and continued.
- **Vampires v1 and v2** are flat almost from the start. Probably they found the missing bottle cooldown early and had little more to gain.
- **r1** (both roles) starts high, because it continues a good copy, and stays there: trial and error added nothing.

**The copying runs** (`clone.py`). Error of the first copies; for the two c1 runs only the end result survives:

![Error of the first copies](../ml/imitation.png)

| Run | Samples | Walking direction, median error | Speed (script = 1) | Shoot / throw right | Aim, median error |
|---|---|---|---|---|---|
| `partner_c0` | not recorded | 11.9° | 0.75 | 98.5 % | 3.3° |
| **`partner_c1`** | 543,583 | 9.7° | 0.80 | 98.7 % | 3.9° |
| `vampire_c0` | 120,444 | 1.0° | 0.97 | 100.0 % | – |
| **`vampire_c1`** | 1,029,499 | 0.6° | 0.98 | 100.0 % | – |

Measured on samples the network never saw. The c1 samples are harder: they include the situations the networks got themselves into. The partner is clearly
harder to copy than a vampire, above all where it should walk.

## 4. What the 22 runs say

- Trial and error never beat the script, neither from zero nor on top of a good copy.
- Copying the script was the right idea from v3 on; it only worked once the scale was right.
- More steps of the same setup rarely helped. The gains came from a new method or a fixed bug.
- The networks in the game are the first that match the script in a fair test. None is better than the script.
- Only 4.35 M of the 139 M steps (`partner_r1`, `vampire_r1`) could have made a good copy better. The rest ran with a known fault. Why the networks do not beat the
  script: `docs/ML_RESULTS.md`.

## 5. After the 22 runs: training in the simulator (30 December)

Not Unity and not ML-Agents: the real game rules run in a small C# program, the learning (PPO) in Python. It ran in the cloud, not on the Mac. The goal is new too: a
**balanced game** instead of more kills or more deaths. **All numbers come from the simulator with a bot player; none of these networks is in the game.** Code and networks:
branch [`claude/project-thread-ycbs68`](https://github.com/mohamadbachrouche/after-hour/tree/claude/project-thread-ycbs68/tools/headless), not merged yet.

| Run | Approach | Size | Result | Verdict |
|---|---|---|---|---|
| Partner, stick control | the network steers the partner directly | 6,500 games | no progress | dropped: random moves cancel out within a few pixels, so it never tried another position |
| **`partner_tactics`** | copies the script, then decides only where to stand and whom to shoot | 27,136 games | 42.7 kills per game (script 31.3), player dies in 42 % ±1 (script 42 % ±1) | **first network that clearly beats the script in kills**; no effect on deaths |
| Vampires, first tries | one network for all vampires with a difficulty input from 0 to 1 | several short runs | easy and hard played almost the same, later like a switch | two mistakes: hits were only 2 % of the reward; the difficulty input was scaled wrongly |
| **`vampire_team`** | the same with both mistakes fixed | about 8,500 games | deaths 4 points from the placeholder target on average, script 22 | **difficulty can be set per wave**; not stronger than the script |

Steps are not listed because they cannot be compared: here a game counts, not the steps of every single vampire. The numbers per wave: `docs/ML_RESULTS.md`, "Next goal: a balanced game".

## Where the material is

- Trainer settings of the removed runs: git history, `git show 2a138eb:ml/config/vampire_v3.yaml`, `2a138eb:ml/config/partner_orders.yaml` (v12),
  `bd4ed02:ml/config/vampire_v4.yaml`, `33101a2:ml/config/` (v3-v11).
- Checkpoints, training logs and raw test logs: `ml/results/` on Mohamad's Mac only (git-ignored, ~500 MB). In git: the two networks of the
  game, the detailed logs and the exported data in `docs/ml/data/`: `learning_curves.csv`, `runs.csv` (start, end, duration), `run_results.csv` (this page as a table),
  `old_evaluations.md` (all test tables that survive).
- Console output of the copying runs and of the tests after the review, recovered later: `late_runs_recovered.md` in the same folder.
- Test games of the vampire network in the simulator: `balance_simulator.csv` in the same folder.
- Charts: `uv run --with matplotlib python tools/ml/plot_charts.py`.

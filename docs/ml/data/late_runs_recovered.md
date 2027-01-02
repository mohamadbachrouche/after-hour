# Recovered output of the late runs

**Recovered from the console output of 24/25 December 2026.** The log files of these runs and tests were in a temporary folder and are gone, but the
commands and their output were still in the record of the working session on the Mac. Copied literally on 30 December 2026; only paths are shortened
(`<temp>` = the temporary folder). Times are local (CET) and are those of the whole command, which often did more than one thing. ± is one standard error.

It completes `docs/archive/ML_TRAINING_RUN_2.md` ("no log"). Learning curves of the two c0 runs: `imitation_curves.csv`.

## Teacher recordings

The recordings were made with a small helper around the training app (8 arenas, 20x speed, start waves 1-30), the forerunner of
`tools/ml/record_teacher.sh`. Columns: folder, who plays, seeds, seconds.

| Folder | Who plays | Seeds | Seconds each |
|---|---|---|---|
| `p0` | scripted partner, random orders | 101 102 103 | 80 |
| `v0` | scripted vampires | 104, later also 206 | 40, 85 |
| `p1` | `partner_c0`, random orders | 201 202 203 | 85 |
| `b1` | `partner_c0` and `vampire_c0`, random orders | 204 | 85 |
| `v1` | `vampire_c0` | 205 | 85 |

Sizes after round 1 (25 Dec 00:45:40 to 25 Dec 00:47:47):

```
136M	<temp>/teach/p0
 28M	<temp>/teach/v0
```

Sizes after round 2 (`v0` had grown by the second recording):

```
 89M	<temp>/teach/b1
136M	<temp>/teach/p0
160M	<temp>/teach/p1
101M	<temp>/teach/v0
 69M	<temp>/teach/v1
```

## partner_c0

- Command: `$PY tools/ml/clone.py partner partner_c0 <temp>/teach/p0 --obs 130 --minutes 3`
- Ran at the same time as `vampire_c0`, 25 Dec 00:47:51 to 25 Dec 00:50:57, while `partner_v12` and `vampire_v4` were still training.
- The output was cut to its last 8 lines, so the **number of samples is missing**. All loss lines are there.

```
    48 s step 3000 train 0.3734 val 0.4329
    98 s step 6000 train 0.3334 val 0.3933
   148 s step 9000 train 0.2731 val 0.3854
   179 s step 12000 train 0.2780 val 0.3842
held-out: move error 11.9 deg (median), speed 0.75 vs 1.00
button right in 98.5 % (pressed 58.5 %)
aim error while shooting 3.3 deg (median)
```

Test 25 Dec 00:51:06 to 25 Dec 00:54:58, together with `vampire_c0`: seed 1, 200 s, six runs at a time (`AH_SEEDS="1" AH_JOBS=6 tools/ml/evaluate.sh 200`).

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 200 | 44 % ±4 | – | 0 % | 26 % | 76 % | 80 % | 95 | 31.2 | 54 px | – | – |
| AI partner | 168 | 40 % ±4 | -0.7 | 0 % | 29 % | 76 % | 89 % | 85 | 22.6 | 63 px | – | – |
| AI vampires | 56 | 38 % ±6 | -0.9 | 0 % | 8 % | 53 % | 80 % | 94 | 34.8 | 54 px | – | – |
| Both AI | 48 | 23 % ±6 | -2.7 | 0 % | 0 % | 50 % | 44 % | 87 | 26.2 | 65 px | – | – |
| Orders: scripted partner | 184 | 39 % ±4 | – | 0 % | 17 % | 65 % | 78 % | 95 | 32.8 | 75 px | 8 px | 65 % |
| Orders: AI partner | 168 | 43 % ±4 | +0.8 | 0 % | 14 % | 75 % | 86 % | 97 | 21.1 | 90 px | 21 px | 48 % |

## vampire_c0

- Command: `$PY tools/ml/clone.py vampire vampire_c0 <temp>/teach/v0 --obs 53 --minutes 2.5`
- Time: see `partner_c0`. Complete output:

```
120444 samples, 53 inputs
    41 s step 3000 train 0.0551 val 0.0566
    84 s step 6000 train 0.0453 val 0.0485
   128 s step 9000 train 0.0367 val 0.0468
held-out: move error 1.0 deg (median), speed 0.97 vs 1.00
button right in 100.0 % (pressed 1.2 %)
```

Test: table above.

## partner_c1

- Command: `$PY tools/ml/clone.py partner partner_c1 <temp>/teach/p0 <temp>/teach/p1 <temp>/teach/b1 --obs 130 --minutes 5 --init partner_c0`
- Ran at the same time as `vampire_c1`. The command, including the recordings of round 2, ran 25 Dec 00:55:07 to 25 Dec 01:01:40.
- The output was filtered to the lines below, so the **loss lines are missing**: there is no curve for the c1 runs.
- The two runs printed into one output. The lines are assigned by their content: 130 inputs and an aim error only exist for the partner.

```
543583 samples, 130 inputs
held-out: move error 9.7 deg (median), speed 0.80 vs 1.00
button right in 98.7 % (pressed 60.4 %)
aim error while shooting 3.9 deg (median)
```

First test, built and run from 25 Dec 00:55:09, together with `vampire_c1`: seed 2, 240 s, six runs at a time (`AH_SEEDS="2" AH_JOBS=6 tools/ml/evaluate.sh 240`).

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 232 | 44 % ±3 | – | 0 % | 9 % | 71 % | 89 % | 94 | 31.1 | 56 px | – | – |
| AI partner | 200 | 42 % ±3 | -0.3 | 0 % | 23 % | 70 % | 95 % | 88 | 25.1 | 57 px | – | – |
| AI vampires | 64 | 42 % ±6 | -0.3 | 0 % | 29 % | 71 % | 76 % | 95 | 33.6 | 51 px | – | – |
| Both AI | 72 | 28 % ±5 | -2.4 | 0 % | 12 % | 50 % | 71 % | 79 | 25.6 | 57 px | – | – |
| Orders: scripted partner | 224 | 45 % ±3 | – | 0 % | 12 % | 73 % | 93 % | 98 | 32.4 | 76 px | 9 px | 65 % |
| Orders: AI partner | 200 | 45 % ±4 | +0.1 | 0 % | 19 % | 71 % | 90 % | 92 | 23.0 | 80 px | 13 px | 57 % |

## vampire_c1

- Command: `$PY tools/ml/clone.py vampire vampire_c1 <temp>/teach/v0 <temp>/teach/v1 <temp>/teach/b1 --obs 53 --minutes 4 --init vampire_c0`

```
1029499 samples, 53 inputs
held-out: move error 0.6 deg (median), speed 0.98 vs 1.00
button right in 100.0 % (pressed 1.1 %)
```

First test: table above. `docs/archive/ML_HISTORY.md` does not mention the "Both AI" rows of the c0 and c1 tests: the player died clearly **less** often than with the
scripts there (23 % against 44 %, 28 % against 44 %). The larger final test did not show this (44 % ±4 against 39 % ±2).

## vampire_v3: 3 % or 6 %?

Both numbers are real, from two different tests of the same network with every vampire neural.

**3 %** is the proper test (25 Dec 00:26:09 to 25 Dec 00:30:12): seeds 1 and 2, 200 s, start waves 1-30, 72 games (`AH_SETUPS="scripted vampires" AH_SEEDS="1 2" tools/ml/evaluate.sh 200`).

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 376 | 46 % ±3 | – | 0 % | 19 % | 77 % | 87 % | 96 | 31.0 | 56 px | – | – |
| AI vampires | 72 | 3 % ±2 | -6.9 | 0 % | 0 % | 10 % | 0 % | 44 | 28.7 | 49 px | – | – |

**6 %** is a quick look at the cause (25 Dec 00:32:14 to 25 Dec 00:33:56): seed 5, 100 s, start waves 8-30, only 16 games, so 1 death. `nn12` = at most 12 neural
vampires per game, the rest scripted (as in training); `nn200` = all neural; `script` = scripted; `wrap200` = scripted vampires driven through the network's
interface.

```
nn12.log         n= 40 died  45% dmg 116 contact 4.8 kills 166 simT 130 kills/min 76 waves 1.43 {'PlayerDied': 18, 'WaveGoal': 15, 'TimeLimit': 7}
nn200.log        n= 16 died   6% dmg 63 contact 1.9 kills 201 simT 165 kills/min 73 waves 1.94 {'WaveGoal': 7, 'TimeLimit': 8, 'PlayerDied': 1}
script.log       n= 87 died  56% dmg 128 contact 5.8 kills 148 simT 110 kills/min 80 waves 1.22 {'PlayerDied': 49, 'WaveGoal': 31, 'TimeLimit': 7}
wrap200.log      n= 23 died  57% dmg 134 contact 6.2 kills 184 simT 120 kills/min 92 waves 1.26 {'PlayerDied': 13, 'WaveGoal': 6, 'TimeLimit': 4}
```

A repeat with 90 s (25 Dec 00:34:24 to 25 Dec 00:36:39) shows how much 14-16 games scatter. `det200` = always the best action, `sto200` = with random exploration:

```
det200.log       n= 16 died   0% dmg 44 contact 1.8 kills 164 simT 174 kills/min 57 waves 1.56 {'WaveGoal': 6, 'TimeLimit': 10}
sto200.log       n= 14 died  21% dmg 88 contact 2.4 kills 205 simT 158 kills/min 78 waves 1.93 {'WaveGoal': 5, 'PlayerDied': 3, 'TimeLimit': 6}
```

Use 3 % ±2 (72 games).

## partner_v12 at 4 M steps

25 Dec 00:40:27 to 25 Dec 00:44:32, checkpoint `AfterHourPartner-3999875`, seed 1, 200 s, four runs at a time (`AH_SETUPS="scripted partner orders_scripted orders_partner" AH_SEEDS="1" AH_JOBS=4 tools/ml/evaluate.sh 200`).

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 168 | 49 % ±4 | – | 0 % | 31 % | 76 % | 86 % | 100 | 30.6 | 54 px | – | – |
| AI partner | 144 | 57 % ±4 | +1.4 | 0 % | 42 % | 89 % | 90 % | 106 | 6.1 | 173 px | – | – |
| Orders: scripted partner | 144 | 38 % ±4 | – | 0 % | 20 % | 65 % | 75 % | 94 | 33.3 | 77 px | 7 px | 66 % |
| Orders: AI partner | 136 | 54 % ±4 | +2.7 | 0 % | 39 % | 69 % | 97 % | 105 | 5.5 | 174 px | 22 px | 17 % |

## partner_r1

Early checkpoint (749,996 steps, "r1") against `partner_c1`, 25 Dec 01:33:36 to 25 Dec 01:37:42: seed 3, 200 s, two times two runs at once. The same test compared `vampire_r1` at 249,921 steps
with `vampire_c1`. Only 32 games per vampire row.

c1:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| AI partner | 136 | 45 % ±4 | – | 0 % | 21 % | 73 % | 85 % | 98 | 23.6 | 59 px | – | – |
| AI vampires | 32 | 69 % ±8 | – | 0 % | 33 % | 100 % | 92 % | 117 | 27.6 | 55 px | – | – |

r1:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| AI partner | 112 | 39 % ±5 | – | 0 % | 19 % | 65 % | 79 % | 97 | 24.5 | 61 px | – | – |
| AI vampires | 32 | 53 % ±9 | – | 0 % | 29 % | 78 % | 89 % | 103 | 32.2 | 52 px | – | – |

Half-way (1,499,998 steps) and final (3,000,322 steps) against `partner_c1`, 25 Dec 02:26:54 to 25 Dec 02:31:03: seed 11, 240 s, the three networks at the same time.

| Network | Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| c1 | AI partner | 144 | 49 % ±4 | – | 0 % | 22 % | 80 % | 87 % | 103 | 24.8 | 59 px | – | – |
| c1 | Orders: AI partner | 152 | 41 % ±4 | – | 0 % | 21 % | 85 % | 80 % | 85 | 23.3 | 82 px | 11 px | 50 % |
| r1 half-way | AI partner | 144 | 47 % ±4 | – | 0 % | 25 % | 62 % | 84 % | 103 | 23.6 | 57 px | – | – |
| r1 half-way | Orders: AI partner | 152 | 50 % ±4 | – | 0 % | 13 % | 76 % | 90 % | 105 | 22.8 | 79 px | 14 px | 54 % |
| r1 final | AI partner | 144 | 49 % ±4 | – | 0 % | 24 % | 61 % | 95 % | 108 | 26.1 | 56 px | – | – |
| r1 final | Orders: AI partner | 152 | 40 % ±4 | – | 0 % | 21 % | 69 % | 87 % | 91 | 23.6 | 77 px | 13 px | 57 % |

## vampire_r1

At 1,249,923 steps against `vampire_c1`, 25 Dec 02:31:09 to 25 Dec 02:38:16: seed 12, 420 s, both networks at the same time. "Both AI" uses `partner_c1`.

| Network | Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| c1 | AI vampires | 80 | 35 % ±5 | – | 0 % | 5 % | 61 % | 89 % | 90 | 33.7 | 52 px | – | – |
| c1 | Both AI | 80 | 36 % ±5 | – | 0 % | 22 % | 65 % | 73 % | 88 | 26.6 | 56 px | – | – |
| r1 | AI vampires | 88 | 41 % ±5 | – | 0 % | 15 % | 84 % | 89 % | 89 | 33.5 | 52 px | – | – |
| r1 | Both AI | 72 | 32 % ±5 | – | 0 % | 9 % | 88 % | 60 % | 81 | 27.4 | 59 px | – | – |

## Fair test of the old networks (partner_v10, vampire_v2)

24 December, result printed 24 Dec 22:00:26. A test copy of the game, start waves 8-30, seeds 11 12 13, only the tested role swapped.
`script` = all scripted, `V` = vampires v2, `VR` = vampires v2 with the bottle cooldown enforced, `P` = partner v10. In brackets: waves 8-15, 16-23, 24-30.
"fair" = equal number of games per arena (the figure to use). "all" and everything after it, the brackets included, counts every finished game.

```
script     fair n=288 died  42% ±3 | all n=348  43% ±3 [  9%  57%  62%] dmg 115 contact 4.6 bottle 10.4 thr/s 0.19 kills 139 pK 27.1 dist 50
V          fair n=208 died  88% ±2 | all n=268  88% ±2 [ 84%  90%  91%] dmg 137 contact 1.9 bottle 21.1 thr/s 0.80 kills 93 pK 17.2 dist 49
VR         fair n=144 died  21% ±3 | all n=157  23% ±3 [ 10%  19%  47%] dmg 90 contact 2.2 bottle 10.5 thr/s 0.15 kills 131 pK 25.0 dist 49
P          fair n=280 died  57% ±3 | all n=325  59% ±3 [ 28%  75%  70%] dmg 127 contact 5.0 bottle 10.3 thr/s 0.18 kills 151 pK 20.9 dist 88
```

## eval_final

The exact command was `AH_SEEDS="31 32 33 34" AH_JOBS=6 tools/ml/evaluate.sh 230`, started 25 Dec 02:38:22. Before it, the
networks in the test were compared with the repository: "repo has the imitated networks". This confirms the 230 s that `old_evaluations.md` could only infer.

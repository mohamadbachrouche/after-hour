# Test games after the bug fixes

Same test as `eval_final` of 25 December, repeated with the game as of 29 December 2026. Nothing was trained or tuned. One row per game:
`eval_after_fixes.csv` (all finished games; `counted` = used in the tables). Raw logs: `ml/results/` of the work copy on the Mac (git-ignored).

- Tested code: `ce622d4`, game code identical to `main` at `b7699af`. Training app built on 29 Dec 2026 with `tools/ml/build_training.sh`, Unity 6000.0.66f1.
- Networks: `partner_c1` and `vampire_c1`. Checked: the weight files in `Resources/ML` equal an export of the two checkpoints and are inside the built app.
- Start waves 1-30, 20x speed, 8 arenas per run, `AH_JOBS=6`. No exceptions in the logs, finished games in every arena.

## Same seeds as `eval_final`

29 Dec 2026 23:52 to 30 Dec 2026 00:07, seeds 31 32 33 34, `tools/ml/evaluate.sh 230`.

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 864 | 39 % ±2 | – | 0 % | 12 % | 72 % | 88 % | 89 | 31.3 | 55 px | – | – |
| AI partner | 720 | 43 % ±2 | +1.6 | 0 % | 20 % | 74 % | 88 % | 93 | 25.3 | 57 px | – | – |
| AI vampires | 184 | 36 % ±4 | -0.6 | 0 % | 7 % | 69 % | 76 % | 89 | 32.6 | 57 px | – | – |
| Both AI | 176 | 45 % ±4 | +1.5 | 0 % | 16 % | 75 % | 95 % | 96 | 25.0 | 60 px | – | – |
| Orders: scripted partner | 840 | 44 % ±2 | – | 0 % | 18 % | 73 % | 87 % | 95 | 31.0 | 75 px | 10 px | 65 % |
| Orders: AI partner | 704 | 44 % ±2 | -0.0 | 0 % | 18 % | 74 % | 81 % | 98 | 24.1 | 80 px | 12 px | 55 % |

**This is mostly a replay, not a second opinion.** The simulation is repeatable, so the same seed gives the same games unless the code changes them.
Compared game by game (same setup, seed, arena and position), 3,463 of 3,742 games (93 %) have exactly the same log line as on 25 December. That
shows that the bug fixes hardly touch these test games. It does not confirm the percentages again, and the two tests must not be added together.
A few more games were finished than on 25 December, because every run stops after a fixed real time.

## Fresh seeds

30 Dec 2026 00:08 to 30 Dec 2026 00:38, seeds 41 42 43 44 45 46, `AH_SETUPS="scripted vampires both" tools/ml/evaluate.sh 600` (longer runs, for more games with neural vampires).
These games are new, so this is the independent result.

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 3272 | 41 % ±1 | – | 0 % | 13 % | 73 % | 86 % | 92 | 31.5 | 54 px | – | – |
| AI vampires | 728 | 38 % ±2 | -1.4 | 0 % | 13 % | 67 % | 78 % | 94 | 33.1 | 55 px | – | – |
| Both AI | 728 | 41 % ±2 | -0.4 | 0 % | 18 % | 70 % | 86 % | 94 | 25.7 | 56 px | – | – |

± is one standard error; |z| above 2 means a real difference to the scripted game.

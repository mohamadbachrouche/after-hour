# Old test logs

Every `eval_*` folder in the git-ignored `ml/results/` on the Mac, exported on 29 December 2026. "Equal count" is `tools/ml/eval_summary.py` (only the first k
games of every arena, k = the arena with the fewest). "As printed then" is the `summary.md` in the folder, which counted every finished game.

**Tests before 24 December** (all folders except `eval_final`): start waves 8-30, one run per setup, one after the other, 8 arenas, 20x speed. The script passed no
seed, so every test used the built-in one. These tests were unfair and drifted (`docs/ML_RESULTS.md`); the equal count does not repair that. The logs of the
first days have no "distance to player" field.

## eval_20261219_2219

- 19 Dec 2026 22:19 to 19 Dec 2026 22:35, seconds per setup: no log, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 224 | 43 % ±3 | – | – | 14 % | 55 % | 65 % | 111 | 26.4 | not logged | – | – |
| AI partner | 176 | 75 % ±3 | +6.4 | – | 44 % | 95 % | 91 % | 131 | 3.2 | not logged | – | – |
| AI vampires | 224 | 88 % ±2 | +10.1 | – | 88 % | 89 % | 88 % | 134 | 13.7 | not logged | – | – |
| Both AI | 160 | 71 % ±4 | +5.5 | – | 71 % | 76 % | 68 % | 121 | 3.0 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 278 | 119 (43 %) | 109.9 | 26.4 |
| partner_trained | 235 | 173 (74 %) | 128.9 | 3.4 |
| vampires_trained | 261 | 232 (89 %) | 133.6 | 13.5 |
| both_trained | 211 | 153 (73 %) | 122.0 | 3.0 |

## eval_20261219_2327

- 19 Dec 2026 23:27 to 19 Dec 2026 23:37, 150 s per setup, console output `eval_v2.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 144 | 41 % ±4 | – | – | 14 % | 57 % | 55 % | 109 | 26.3 | not logged | – | – |
| AI partner | 96 | 68 % ±5 | +4.1 | – | 41 % | 87 % | 88 % | 125 | 6.4 | not logged | – | – |
| AI vampires | 128 | 91 % ±3 | +8.5 | – | 91 % | 94 % | 86 % | 141 | 16.4 | not logged | – | – |
| Both AI | 112 | 80 % ±4 | +6.3 | – | 82 % | 90 % | 69 % | 135 | 5.8 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 172 | 71 (41 %) | 108.5 | 26.7 |
| partner_trained | 131 | 86 (66 %) | 125.1 | 6.1 |
| vampires_trained | 156 | 144 (92 %) | 140.7 | 15.4 |
| both_trained | 136 | 109 (80 %) | 133.1 | 5.5 |

## eval_20261220_0303

- 20 Dec 2026 03:03 to 20 Dec 2026 03:13, 150 s per setup, console output `eval_v3.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 144 | 42 % ±4 | – | – | 16 % | 54 % | 60 % | 109 | 26.3 | not logged | – | – |
| AI partner | 88 | 60 % ±5 | +2.6 | – | 20 % | 62 % | 90 % | 124 | 22.7 | not logged | – | – |
| AI vampires | 120 | 90 % ±3 | +8.0 | – | 93 % | 88 % | 88 % | 131 | 15.2 | not logged | – | – |
| Both AI | 88 | 59 % ±5 | +2.5 | – | 62 % | 46 % | 68 % | 118 | 16.9 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 170 | 68 (40 %) | 107.7 | 26.3 |
| partner_trained | 120 | 73 (61 %) | 124.1 | 21.3 |
| vampires_trained | 163 | 149 (91 %) | 131.9 | 14.0 |
| both_trained | 107 | 65 (61 %) | 117.5 | 16.7 |

## eval_20261220_0448

- 20 Dec 2026 04:48 to 20 Dec 2026 04:58, 150 s per setup, console output `eval_v3b.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 144 | 41 % ±4 | – | – | 14 % | 57 % | 55 % | 109 | 26.3 | not logged | – | – |
| AI partner | 88 | 50 % ±5 | +1.3 | – | 4 % | 56 % | 96 % | 111 | 25.9 | not logged | – | – |
| AI vampires | 120 | 88 % ±3 | +7.8 | – | 91 % | 88 % | 83 % | 136 | 14.3 | not logged | – | – |
| Both AI | 88 | 61 % ±5 | +3.0 | – | 56 % | 59 % | 72 % | 121 | 17.7 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 172 | 71 (41 %) | 108.5 | 26.7 |
| partner_trained | 112 | 53 (47 %) | 109.3 | 27.2 |
| vampires_trained | 159 | 137 (86 %) | 132.5 | 14.1 |
| both_trained | 113 | 73 (65 %) | 120.7 | 17.5 |

## eval_20261220_0459

- 20 Dec 2026 04:59 to 20 Dec 2026 05:25, 400 s per setup, console output `eval_v3c.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 384 | 44 % ±3 | – | – | 15 % | 57 % | 66 % | 111 | 25.8 | not logged | – | – |
| AI partner | 280 | 58 % ±3 | +3.7 | – | 22 % | 68 % | 83 % | 122 | 24.3 | not logged | – | – |
| AI vampires | 392 | 89 % ±2 | +13.3 | – | 86 % | 93 % | 87 % | 135 | 14.7 | not logged | – | – |
| Both AI | 256 | 66 % ±3 | +5.4 | – | 60 % | 56 % | 80 % | 124 | 16.8 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 464 | 198 (43 %) | 109.5 | 25.7 |
| partner_trained | 322 | 187 (58 %) | 121.7 | 25.0 |
| vampires_trained | 409 | 362 (89 %) | 134.8 | 14.8 |
| both_trained | 296 | 194 (66 %) | 122.7 | 16.4 |

## eval_20261220_1136

- 20 Dec 2026 11:36 to 20 Dec 2026 12:02, 400 s per setup, console output `eval_v4.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 384 | 44 % ±3 | – | – | 15 % | 57 % | 66 % | 111 | 25.8 | not logged | – | – |
| AI partner | 240 | 48 % ±3 | +0.9 | – | 24 % | 54 % | 70 % | 110 | 27.7 | not logged | – | – |
| AI vampires | 408 | 89 % ±2 | +13.5 | – | 86 % | 94 % | 87 % | 133 | 13.1 | not logged | – | – |
| Both AI | 280 | 63 % ±3 | +5.0 | – | 47 % | 64 % | 80 % | 122 | 17.7 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 464 | 198 (43 %) | 109.5 | 25.7 |
| partner_trained | 294 | 139 (47 %) | 109.7 | 27.9 |
| vampires_trained | 466 | 417 (89 %) | 133.1 | 12.9 |
| both_trained | 307 | 195 (64 %) | 121.3 | 18.0 |

## eval_20261220_1600

- 20 Dec 2026 16:00 to 20 Dec 2026 16:20, 300 s per setup, console output `eval_v5.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 280 | 37 % ±3 | – | – | 8 % | 45 % | 55 % | 107 | 25.8 | not logged | – | – |
| AI partner | 200 | 48 % ±4 | +2.3 | – | 20 % | 51 % | 92 % | 110 | 14.1 | not logged | – | – |
| AI vampires | 288 | 90 % ±2 | +13.0 | – | 88 % | 91 % | 89 % | 134 | 14.1 | not logged | – | – |
| Both AI | 192 | 66 % ±3 | +6.1 | – | 60 % | 58 % | 77 % | 124 | 11.4 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 319 | 114 (36 %) | 106.1 | 26.2 |
| partner_trained | 248 | 118 (48 %) | 109.4 | 13.9 |
| vampires_trained | 332 | 297 (89 %) | 132.9 | 13.7 |
| both_trained | 224 | 152 (68 %) | 125.4 | 11.2 |

## eval_20261220_1720

- 20 Dec 2026 17:20 to 20 Dec 2026 17:46, 400 s per setup, console output `eval_final.out`, seed: built-in, not logged.  
  This is what `eval_final.out` belongs to, despite its name.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.5 | not logged | – | – |
| AI partner | 272 | 52 % ±3 | +4.9 | – | 19 % | 64 % | 76 % | 113 | 24.8 | not logged | – | – |
| AI vampires | 360 | 87 % ±2 | +15.0 | – | 84 % | 91 % | 86 % | 134 | 16.9 | not logged | – | – |
| Both AI | 248 | 60 % ±3 | +6.8 | – | 52 % | 62 % | 70 % | 124 | 19.6 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 412 | 136 (33 %) | 103.6 | 26.7 |
| partner_trained | 316 | 159 (50 %) | 111.5 | 25.1 |
| vampires_trained | 402 | 354 (88 %) | 134.1 | 16.7 |
| both_trained | 300 | 180 (60 %) | 122.5 | 19.8 |

## eval_20261220_2226

- 20 Dec 2026 22:26 to 20 Dec 2026 22:52, 400 s per setup, console output `eval_v6.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.6 | not logged | – | – |
| AI partner | 240 | 51 % ±3 | +4.4 | – | 18 % | 59 % | 77 % | 112 | 20.9 | not logged | – | – |
| AI vampires | 376 | 87 % ±2 | +15.0 | – | 83 % | 89 % | 89 % | 134 | 16.6 | not logged | – | – |
| Both AI | 240 | 43 % ±3 | +2.5 | – | 33 % | 48 % | 51 % | 112 | 17.9 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 410 | 135 (33 %) | 103.4 | 26.7 |
| partner_trained | 312 | 157 (50 %) | 110.1 | 20.8 |
| vampires_trained | 413 | 358 (87 %) | 133.4 | 16.3 |
| both_trained | 273 | 123 (45 %) | 112.6 | 17.6 |

## eval_20261221_0006

- 21 Dec 2026 00:06 to 21 Dec 2026 00:32, 400 s per setup, console output `eval_v7.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.6 | not logged | – | – |
| AI partner | 256 | 53 % ±3 | +5.1 | – | 13 % | 65 % | 80 % | 113 | 21.8 | not logged | – | – |
| AI vampires | 336 | 84 % ±2 | +13.6 | – | 82 % | 81 % | 88 % | 135 | 16.9 | not logged | – | – |
| Both AI | 264 | 58 % ±3 | +6.3 | – | 40 % | 70 % | 64 % | 120 | 16.5 | not logged | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 411 | 136 (33 %) | 103.6 | 26.7 |
| partner_trained | 317 | 158 (50 %) | 110.7 | 21.9 |
| vampires_trained | 374 | 311 (83 %) | 133.8 | 16.5 |
| both_trained | 285 | 162 (57 %) | 119.3 | 16.6 |

## eval_20261221_0246

- 21 Dec 2026 02:46 to 21 Dec 2026 03:13, 400 s per setup, console output `eval_v8.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.5 | 49 px | – | – |
| AI partner | 248 | 42 % ±3 | +2.5 | – | 13 % | 53 % | 66 % | 106 | 23.5 | 97 px | – | – |
| AI vampires | 392 | 89 % ±2 | +16.0 | – | 81 % | 95 % | 90 % | 138 | 16.9 | 50 px | – | – |
| Both AI | 256 | 54 % ±3 | +5.2 | – | 34 % | 66 % | 60 % | 118 | 16.2 | 99 px | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 412 | 136 (33 %) | 103.6 | 26.7 |
| partner_trained | 285 | 120 (42 %) | 106.0 | 23.6 |
| vampires_trained | 409 | 365 (89 %) | 137.8 | 16.9 |
| both_trained | 293 | 160 (55 %) | 117.8 | 16.4 |

## eval_20261221_0435

- 21 Dec 2026 04:35 to 21 Dec 2026 05:02, 400 s per setup, console output `eval_v9.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.5 | 49 px | – | – |
| AI partner | 256 | 48 % ±3 | +4.0 | – | 18 % | 59 % | 71 % | 109 | 19.0 | 68 px | – | – |
| AI vampires | 352 | 86 % ±2 | +14.4 | – | 83 % | 87 % | 86 % | 134 | 16.0 | 47 px | – | – |
| Both AI | 232 | 55 % ±3 | +5.5 | – | 39 % | 63 % | 63 % | 122 | 16.2 | 72 px | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 412 | 136 (33 %) | 103.6 | 26.7 |
| partner_trained | 311 | 146 (47 %) | 106.1 | 19.3 |
| vampires_trained | 386 | 328 (85 %) | 133.3 | 16.0 |
| both_trained | 286 | 160 (56 %) | 123.7 | 15.9 |

## eval_20261221_0629

- 21 Dec 2026 06:29 to 21 Dec 2026 06:56, 400 s per setup, console output `eval_v10.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.5 | 49 px | – | – |
| AI partner | 248 | 42 % ±3 | +2.3 | – | 12 % | 56 % | 62 % | 105 | 23.7 | 90 px | – | – |
| AI vampires | 328 | 86 % ±2 | +14.3 | – | 86 % | 86 % | 88 % | 135 | 17.1 | 50 px | – | – |
| Both AI | 248 | 53 % ±3 | +5.0 | – | 45 % | 57 % | 57 % | 120 | 17.9 | 94 px | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 412 | 136 (33 %) | 103.6 | 26.7 |
| partner_trained | 283 | 105 (37 %) | 101.2 | 24.3 |
| vampires_trained | 389 | 339 (87 %) | 135.1 | 16.7 |
| both_trained | 280 | 151 (54 %) | 119.8 | 17.6 |

## eval_20261221_0818

- 21 Dec 2026 08:18 to 21 Dec 2026 08:45, 400 s per setup, console output `eval_v11.out`, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 368 | 33 % ±2 | – | – | 7 % | 41 % | 48 % | 104 | 26.5 | 49 px | – | – |
| AI partner | 264 | 58 % ±3 | +6.4 | – | 22 % | 70 % | 88 % | 117 | 20.5 | 81 px | – | – |
| AI vampires | 328 | 84 % ±2 | +13.7 | – | 83 % | 86 % | 82 % | 131 | 15.7 | 50 px | – | – |
| Both AI | 216 | 55 % ±3 | +5.3 | – | 45 % | 58 % | 66 % | 119 | 17.8 | 80 px | – | – |

As printed then:

| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |
|---|---|---|---|---|
| scripted | 412 | 136 (33 %) | 103.6 | 26.7 |
| partner_trained | 323 | 179 (55 %) | 113.5 | 20.9 |
| vampires_trained | 389 | 333 (86 %) | 131.8 | 15.5 |
| both_trained | 270 | 150 (56 %) | 119.3 | 17.8 |

## eval_final

- 25 Dec 2026 02:38 to 25 Dec 2026 02:53, networks `partner_c1` and `vampire_c1`, start waves 1-30, seeds 31 32 33 34, `AH_JOBS=6` (time stamps), about 230 s per run (inferred: each log spans 231-233 s; the command was not logged).

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| All scripted | 832 | 39 % ±2 | – | 0 % | 11 % | 72 % | 88 % | 89 | 31.2 | 55 px | – | – |
| AI partner | 696 | 43 % ±2 | +1.5 | 0 % | 19 % | 74 % | 88 % | 94 | 25.5 | 57 px | – | – |
| AI vampires | 168 | 37 % ±4 | -0.5 | 0 % | 7 % | 72 % | 74 % | 90 | 32.5 | 57 px | – | – |
| Both AI | 160 | 44 % ±4 | +1.1 | 0 % | 15 % | 74 % | 94 % | 95 | 25.2 | 60 px | – | – |
| Orders: scripted partner | 832 | 45 % ±2 | – | 0 % | 20 % | 72 % | 87 % | 96 | 30.8 | 75 px | 10 px | 65 % |
| Orders: AI partner | 688 | 44 % ±2 | -0.3 | 0 % | 19 % | 73 % | 81 % | 98 | 24.1 | 80 px | 12 px | 54 % |

## eval_v4_slots

- 20 Dec 2026 16:26 to 20 Dec 2026 16:31, seconds per setup: no log, seed: built-in, not logged.

Equal count:

| Setup | Episodes | Player dies | z vs scripted | waves 1-7 | waves 8-15 | waves 16-23 | waves 24-30 | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| AI partner | 192 | 40 % ±4 | – | – | 18 % | 54 % | 58 % | 101 | 28.1 | not logged | – | – |

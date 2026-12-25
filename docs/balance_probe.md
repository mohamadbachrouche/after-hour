# Balance probe (bot, god mode, boss waves skipped)

| wave | kills orig | kills new | level orig | level new | marks orig | marks new | maxHp-scaled vampire HP new/orig |
|---|---|---|---|---|---|---|---|
| 1 | 31 | 28 | 2.0 | 2.0 | 8 | 7 | 1.00 |
| 2 | 62 | 59 | 3.0 | 3.0 | 16 | 11 | 1.00 |
| 3 | 93 | 90 | 4.0 | 4.0 | 21 | 16 | 1.00 |
| 4 | 126 | 123 | 5.0 | 5.0 | 29 | 24 | 1.00 |
| 5 | 180 | 174 | 7.0 | 6.7 | 39 | 36 | 1.00 |
| 6 | 237 | 220 | 8.0 | 8.0 | 52 | 62 | 1.15 |
| 7 | 293 | 271 | 9.0 | 9.0 | 64 | 84 | 1.15 |
| 8 | 352 | 324 | 10.0 | 10.7 | 73 | 114 | 1.15 |
| 9 | 411 | 375 | 11.0 | 11.7 | 85 | 135 | 1.15 |
| 11 | 497 | 430 | 12.3 | 12.7 | 114 | 167 | 1.30 |
| 12 | 581 | 486 | 14.0 | 13.7 | 145 | 193 | 1.30 |
| 13 | 674 | 558 | 15.0 | 15.0 | 176 | 223 | 1.30 |
| 14 | 771 | 614 | 16.7 | 16.3 | 221 | 281 | 1.30 |
| 15 | 884 | 677 | 18.0 | 18.0 | 269 | 325 | 1.30 |
| 16 | 995 | 733 | 19.0 | 19.3 | 309 | 421 | 1.45 |
| 17 | 1105 | 800 | 20.7 | 21.0 | 345 | 479 | 1.45 |
| 18 | 1230 | 865 | 22.0 | 22.0 | 389 | 553 | 1.45 |
| 19 | 1359 | 942 | 23.0 | 23.3 | 437 | 621 | 1.45 |
| 21 | 1544 | 1032 | 25.3 | 25.0 | 563 | 734 | 1.60 |
| 22 | 1730 | 1138 | 27.7 | 27.0 | 707 | 850 | 1.60 |
| 23 | 1925 | 1264 | 29.7 | 28.7 | 831 | 982 | 1.60 |
| 24 | 2115 | 1396 | 31.3 | 31.0 | 974 | 1092 | 1.60 |
| 25 | 2308 | 1526 | 33.0 | 32.7 | 1133 | 1205 | 1.60 |
| 26 | 2533 | 1636 | 35.0 | 34.7 | 1310 | 1373 | 1.80 |
| 27 | 2771 | 1762 | 37.0 | 36.7 | 1487 | 1518 | 1.80 |
| 28 | 3036 | 1919 | 39.3 | 38.7 | 1673 | 1683 | 1.80 |
| 29 | 3281 | 2104 | 41.3 | 40.7 | 1885 | 1873 | 1.80 |

**After wave 30:** level original 41.3 vs new 40.7 (-2%), marks earned original 1885 vs new 1873 (-1%).

Config used: xpMul=1.15, marksMul=1.2, rewardMulEarly=0.85, fullFrom=12.

# Attack slots and crowd size (2026-12-20)

> Measured before 24 December with the old test (one fixed seed, bot timers that drifted, see `docs/ML_RESULTS.md`): read the differences as
> rough, not exact. The attack slots have not been measured again since.

Problem (Mohamad): in the late waves the vampires gather around the player and he dies in seconds.
Fix: **attack slots** (ASSUMPTIONS A27, `AttackSlots.cs`, `enemies.json` → `attackSlots`).

## Player deaths with the bot (`tools/ml/probe_attack_slots.sh 300`)

Scripted game, start waves 8–30, 8 arenas, ~300–350 episodes per setting (± one standard error).

| Attack slots | Episodes | Player deaths | waves 8-15 | 16-23 | 24-30 | Damage taken / ep. | Kills / ep. | Episode length |
|---|---|---|---|---|---|---|---|---|
| off | 347 | 44 % ±3 | 15 % | 58 % | 66 % | 110.5 | 131 | 133 s |
| 3 | 319 | 32 % ±3 | 10 % | 44 % | 49 % | 100.9 | 141 | 146 s |
| **4 (default)** | 308 | **28 % ±3** | 8 % | 43 % | **38 %** | 95.0 | 156 | 148 s |
| 6 | 347 | 44 % ±3 | 15 % | 55 % | 65 % | 108.0 | 132 | 134 s |

The player's 0.6 s hurt invulnerability already allowed only one hit per 0.6 s, so the gain is not fewer hits
stacking but **not being walled in**: the waiting vampires circle 70–94 px away and leave a way out.

## How many vampires are there? (bot, 8 arenas per wave, attack slots on)

| Wave | Avg. alive | Peak | Avg. within ~100 px of the player | Avg. within ~60 px | Cap (10 + wave) |
|---|---|---|---|---|---|
| 1 | 3.2 | 11 | 0.3 | 0.0 | 11 |
| 3 | 3.1 | 12 | 0.3 | 0.0 | 13 |
| 5 | 5.6 | 16 | 0.3 | 0.0 | 15 |
| 8 | 7.7 | 23 | 0.3 | 0.0 | 18 |
| 12 | 12.5 | 28 | 1.1 | 0.2 | 22 |
| 15 | 16.0 | 34 | 0.9 | 0.1 | 25 |
| 18 | 17.6 | 36 | 1.6 | 0.1 | 28 |
| 22 | 27.6 | 43 | 4.5 | 0.9 | 32 |
| 25 | 31.3 | 47 | 3.7 | 0.5 | 35 |
| 28 | 35.1 | 57 | 4.2 | 0.8 | 38 |
| 35 | 45.5 | 74 | 8.7 | 1.8 | 45 |

Boss waves (10, 20, 30, 40) are left out (no regular vampires in this probe). Peaks can pass the cap (e.g.
splitters). The attack slots only start to matter from about wave 20, when ~4 vampires are near the player.

## Known limit: the slots are shared

The 4 slots go to the melee vampires **closest to the player**, and a vampire without a slot hurts nobody. So the
partner can only be hurt by those 4: when it fights away from the player it is almost safe. Planned fix: slots per
hero (e.g. 4 for the player, 3 for the partner), each vampire taking a slot from the hero it chases
(`docs/ML_TODO.md`).

## Partner probe: why trained partners let the player die more (2026-12-21)

`tools/ml/probe_partner.sh 300` (scripted vampires, start waves 8–30, 8 arenas). `slotOwnerOnly`: a vampire holding an
attack slot only hurts the hero whose slot it holds.

| Partner | Owner-only rule | Episodes | Player dies | Damage taken / ep. | Partner kills / ep. | Partner–player distance | Hits on player from partner-slot vampires |
|---|---|---|---|---|---|---|---|
| script | off | 324 | 35 % ±3 | 105.2 | 26.0 | 49 px | 6 % |
| v6 | off | 243 | 53 % ±3 | 113.0 | 20.8 | 109 px | 1 % |
| script | on | 335 | 41 % ±3 | 107.2 | 26.4 | 50 px | 0 % |
| v6 | on | 247 | 52 % ±3 | 114.2 | 20.1 | 111 px | 0 % |

Partner-slot vampires cause only 1–6 % of the hits, and the owner-only rule does not help: **`slotOwnerOnly` stays off**
(the switch remains for tests). The real difference is distance: the script fights next to the player, v6 twice as far
away. With a proximity reward partner v8 came to 96 px and 42 % player deaths (`docs/ML_RESULTS.md`).


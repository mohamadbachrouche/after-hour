# Headless simulator

Plays the real game rules (`Scripts/Core`, `Player`, `Enemies`, `Boss`, `Partner`, `Items`, `Waves`, `ML/Contract`, the JSON config and the networks) without Unity:
`UnityShim.cs` replaces the few Unity types the simulation uses. Needs only the .NET 8 SDK. On 4 cloud cores about 3,000x real time.
`train.py` also trains a partner network. The final verdict on a network stays `tools/ml/evaluate.sh`.

```
dotnet build tools/headless -c Release -o tools/headless/out          # run everything from the repo root
SW=1-30 tools/headless/out/AfterHour.Headless base 77001 60 32 > base.txt      # mode, seed, games per arena, arenas
python3 tools/headless/summary.py base.txt
SW=8-23 tools/headless/out/AfterHour.Headless rew neuralpartner 240             # what the partner is paid for
```

Tests of the game rules without Unity: `tools/headless/test.sh` (the project's own EditMode tests, without art, audio and menus).

## Complete runs with a human-like player (January 2027)

`HumanLikePlayerBrain` + `HumanLikeRunDecider` play **whole runs from wave 1 to 40 the way a person would**: shop, items, rerolls, level-ups, chests, pistols and
katana, every Q and Space ability, orders to the partner, all four boss fights. It has human limits: it reacts after 0.18-0.34 s, its aim lags and trembles, it
watches 4-10 enemies, walks in the eight WASD directions and is distracted now and then. A skill from 0 (beginner) to 1 (expert) sets how strong these limits are;
every run draws a new person (average 0.5). **These limits are estimates.** Nobody has measured our real players yet.

```
tools/headless/out/AfterHour.Headless human human 900001 400 script.csv        # vampires, first seed, runs, result file [skill]
tools/headless/out/AfterHour.Headless human human+team:Assets/_Project/Resources/ML/AfterHourVampireTeam.bytes 900001 400 network.csv
python3 tools/headless/balance.py check script.csv network.csv                 # deaths per group against the target, excitement
```

One line per played wave; every run has its own seed, so the same command gives the same file. `AH_DANGER=0,0,0,0,0` plays with the plain numbers,
`AH_STOP_AFTER=23` ends the runs after wave 23.

## Setting how hard the game is

`Assets/_Project/Config/waves.json`, `deathRates`: **change `targetDeathPct`** of a group of waves (of 100 players who reach it, how many should lose there). The game
looks up how dangerous the waves must be on the measured curves, one for scripted vampires and one for the network. One step of danger multiplies
health, damage, speed and number of the vampires (`danger...Mul`). After a change of the rules, items or vampires, measure the curves again:

```
python3 tools/headless/balance.py measure curve.json --vampires network && python3 tools/headless/balance.py write curve.json --vampires network
```

## Repeating everything

`tools/headless/reproduce.sh <out dir>` builds, tests, trains the vampires, measures the curves and plays the final test, all from fixed seeds. Two training runs with the same
seeds gave the identical file.

## Older experiments (December 2026)

They used the simple bot in games of three waves, dropped into a wave without the items a player would have. That made the game look much harder than it is.

Modes: `base`, `neuralpartner`, `neuralvamp`, `nopartner`, `idle`, `nofire`, `dmg:2`, `slots:n`, `pp:<8 numbers>` (partner) and `vp:<8 numbers>` (vampires), see `Variants.cs`.

**Check (30 December 2026).** Same averages as the Unity test, not the same single games: script 41.0 % ±1.1 here, 41 % ±1 in Unity; `partner_c1` 44.3 % ±1.1
here, 43 % ±2 in Unity; partner kills 31.0 and 24.5, in Unity 31.5 and 25.3. Neural vampires have not been checked yet.

## Results (1,920 games each, start waves 1-30, seed 77001)

| Setup | Player dies | Waves 8-15 | 16-23 | Damage to the player per second | Partner kills |
|---|---|---|---|---|---|
| Script | 41.0 % ±1.1 | 14 % | 73 % | 1.103 ±0.028 | 31.0 |
| `partner_c1` | 44.3 % ±1.1 | 19 % | 72 % | 1.176 ±0.029 | 24.5 |
| Partner in front of the player, 120 px (`pp:0.4,6,1,120,3.14,30,0.2,0.6`) | 39.5 % ±1.1 | 11 % | 66 % | 1.039 ±0.026 | 47.4 |
| Partner in front of the player, 45 px (`pp:0.4,6,1,45,3.14,20,0.2,0.6`) | 39.0 % ±1.1 | 10 % | 67 % | 1.069 ±0.027 | 46.1 |
| Bottle throwers move in closer (`vp:0,0,0,0,65,120,0.7,60`) | 43.3 % ±1.1 | 21 % | 76 % | 1.224 ±0.031 | 30.8 |

Smaller test (360 games each, seed 700): script 46 % ±3, no partner at all 55 % ±3, partner that never shoots 61 % ±3, partner with double damage 36 % ±3.

What the partner is paid (rewards of `RewardSpec`, 240 games, waves 8-23): script 20.6 per game, of that 18.4 for hits and kills close to the player; the player's
death costs 4. A lost game still pays 13.6. The partner in front kills more and is paid less (18.5).

## Learning partner (30 December 2026)

`SW=8-23 python tools/headless/train.py partner <out dir> --rounds 100 --lr 3e-4` (Python with `jax`). The network first copies the script, then learns by
trial and error (PPO) with the rewards in `partner_reward.json`. It decides where to stand and whom to shoot, three times a second (`TacticalBrain`);
walking and aiming use the script's helpers. **Not in the game yet.** Direct stick control was tried first: 6,500 games, no progress.

`networks/partner_tactics.bytes`, 27,136 games. Test on new games (2,080 each, seed 99001, start waves 1-30):

| Partner | Kills per game | Player dies | Damage to the player per second |
|---|---|---|---|
| Script | 31.3 | 42.4 % ±1.1 | 1.109 ±0.027 |
| Trained network | 42.7 | 42.1 % ±1.1 | 1.132 ±0.028 |

More kills, but the player dies just as often. Mode: `net:tools/headless/networks/partner_tactics.bytes`.

## Balance

Goal since 30 December: a balanced game instead of more kills and fewer deaths. `balance_target.json` holds the wanted deaths per wave band (**assumed numbers**);
`summary.py` prints the gap. Who can move the difficulty (hand-written vampire tactics, 800 games, seed 66001; script: 2,080 games, seed 99001):

| Vampires | Player dies | Waves 1-7 | 8-15 | 16-23 | 24-30 | Gap to target |
|---|---|---|---|---|---|---|
| Script | 42 % | 0 % | 17 % | 72 % | 86 % | 22 |
| Easier when the player has less than half health (`vadapt:0.5`) | 32 % | 0 % | 6 % | 59 % | 69 % | 17 |
| Always cut off the player's way (`vp:1,0,0,1,110,160,1,60`) | 18 % | 0 % | 5 % | 36 % | 35 % | 8 |

The test player is a bot. Real players will die at other waves, so the target has to be checked with recorded human games.

## Vampire network with a difficulty setting (30 December 2026)

One network steers all vampires (`Vampires.cs`): about three times a second each vampire decides where to go around the player and whether to throw. An extra input sets
the difficulty from 0 (easy) to 1 (hard). `difficulty.json` holds the level per wave, so **changing the balance means editing that file, not training again**.
Train: `python tools/headless/train.py vampire <out dir> --gamma 0.97 --lr 8e-4 --batch 8192 --arenas 48 --per-arena 1` (rewards: `vampire_reward.json`).
Play: `vnet:tools/headless/networks/vampire_team.bytes:tools/headless/difficulty.json`, or a fixed level instead of the file; `vbase` = script with the same measurements.
**Not in the game yet.**

Two mistakes on the way: in the first run hits explained only 2 % of the reward, so easy and hard did not separate; then the difficulty input was scaled too steeply and
worked like a switch (below 0.34 easy, above 0.66 hard). `networks/vampire_team.bytes` has both fixed. It learned from about 8,500 games in total. It is the start for `AfterHourVampireTeam.bytes`, the network in the game.

Fixed levels, start waves 8-30, 256 games each, seed 56001: player dies 3 / 7 / 17 / 34 / 36 % at 0 / 0.25 / 0.5 / 0.75 / 1; script 55 %.

Final test, new games (1,024 each, seeds 120001-123001, start waves 1-30; levels were set on seeds 56001-62001):

| Setup | Waves 1-7 | 8-15 | 16-23 | 24-30 | Gap to target | Vampires around the player (0 = one side, 1 = all sides) |
|---|---|---|---|---|---|---|
| Target (assumed) | 5 % | 15 % | 30 % | 45 % | 0 | |
| Script | 0 % | 18 % ±5 | 69 % ±6 | 87 % ±4 | 22 | 0.37 |
| Vampire network | 0 % | 8 % ±3 | 32 % ±6 | 44 % ±7 | 4 | 0.44 |
| Vampire network + `partner_tactics` | 0 % | 6 % ±3 | 45 % ±6 | 46 % ±6 | 8 | 0.44 |

(± = 95 % range.) Limits: no setting makes waves 1-7 dangerous, and waves 8-15 stay below the target even at full difficulty. The network is not stronger than the script at its hardest;
its advantage is that the difficulty can be set. The test player is a bot.

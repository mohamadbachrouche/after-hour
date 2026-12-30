# Headless simulator (experiment tool)

Plays the real game rules (`Scripts/Core`, `Player`, `Enemies`, `Boss`, `Partner`, `Items`, `Waves`, `ML/Contract`, the JSON config and the networks) without Unity:
`UnityShim.cs` replaces the few Unity types the simulation uses. Needs only the .NET 8 SDK. On 4 cloud cores about 3,000x real time.
`train_partner.py` also trains a partner network. The final verdict on a network stays `tools/ml/evaluate.sh`.

```
dotnet build tools/headless -c Release -o tools/headless/out          # run everything from the repo root
SW=1-30 tools/headless/out/AfterHour.Headless base 77001 60 32 > base.txt      # mode, seed, games per arena, arenas
python3 tools/headless/summary.py base.txt
SW=8-23 tools/headless/out/AfterHour.Headless rew neuralpartner 240             # what the partner is paid for
```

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

`SW=8-23 python tools/headless/train_partner.py <out dir> --minutes 25 --lr 3e-4` (Python with `jax`). The network first copies the script, then learns by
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

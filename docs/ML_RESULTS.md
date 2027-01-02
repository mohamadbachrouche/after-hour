# After Hour – the neural nets (December 2026)

In After Hour every vampire and the AI partner are played by **neural networks** that we trained on a MacBook Air M3. This page
explains how, how well they play, and what went wrong on the way. All 22 training runs: `docs/archive/ML_HISTORY.md`. Commands: `ml/README.md`. Inputs, outputs, rewards:
`docs/ML_CONTRACT.md`.

> **New on 30 December 2026.** Our goal changed: we no longer want the strongest networks, we want a **balanced game**. First networks trained for that work
> in a simulator, but they are **not in the game yet**: [Next goal: a balanced game](#next-goal-a-balanced-game).

> **Correction (25 December 2026).** An earlier version of this page reported vampires that kill the player in 88 % of the games
> and a partner "level with the script". Both were wrong, see [What went wrong](#what-went-wrong). The networks described
> here are new.

## In one minute

| | |
|---|---|
| **What** | Two small networks: one shared by all vampires (53 inputs), one for the partner (130 inputs). Two hidden layers of 256 neurons each. |
| **How** | They first learn by **imitation** from our hand-written AI (minutes), then we tried to improve them by **reinforcement learning** (hours). |
| **Result** | The networks match the scripts and do not beat them. The neural vampires are slightly **less** dangerous than the scripted ones (the player dies in 38 % ±2 of the test games, all scripted: 41 % ±1; compared within the same start waves 4 points less, z = -3.7). The neural partner keeps the player alive about as well as the scripted one (43 % ±2, within the noise; 44 % vs 44 % when it gets orders), with about a fifth fewer kills, and it **obeys orders**: told to hold, it stays within 12 px of the spot (script: 10 px). |
| **Honest limit** | They play *as well as* their teacher, not better: 3 M (partner) and 1.35 M (vampires) more steps of reinforcement learning made no measurable difference ([why](#why-the-networks-in-the-game-do-not-beat-the-script)). The boss is still scripted. |
| **Next** | Networks that keep the game balanced. In the simulator a new vampire network with a difficulty setting comes much closer to a target curve than the script. |

![How often the player dies](ml/evaluation.png)

## Final evaluation

Measured on 29 and 30 December 2026 with the current game (after the code review fixes of 28 December), 8,216 games.

| Setup | Games | Player dies | z | Waves 1-7 | 8-15 | 16-23 | 24-30 | Partner kills / game |
|---|---|---|---|---|---|---|---|---|
| All scripted | 4,136 | 41 % ±1 | – | 0 % | 13 % | 73 % | 86 % | 31.5 |
| Neural partner | 720 | 43 % ±2 | +1.0 | 0 % | 20 % | 74 % | 88 % | 25.3 |
| Neural vampires | 912 | 38 % ±2 | -1.5 | 0 % | 12 % | 67 % | 77 % | 33.0 |
| **Both neural (the game)** | 904 | **41 % ±2** | +0.4 | 0 % | 17 % | 71 % | 88 % | 25.6 |

| With random orders | Games | Player dies | z | Hold: distance to the spot | Focus: damage on the target |
|---|---|---|---|---|---|
| Scripted partner | 840 | 44 % ±2 | – | 10 px | 65 % |
| Neural partner | 704 | 44 % ±2 | 0.0 | 12 px | 55 % |

How to read it: a bot plays the hero. Every test game starts at a random wave from 1 to 30 with a matching build and lasts up to three
waves. Ten random seeds that were never used for choosing a network (four for the neural partner alone and for the orders); only the role under test changes, everything else stays the
same. ± is one standard error; |z| above 2 means a real difference to the scripted game. The z in the table compares plain averages, although every setup drew other
start waves. Compared within the same start waves (Mantel-Haenszel test) the neural vampires are really a bit weaker (-4.0 points, z = -3.7); the neural partner (+2.3, z = +1.9)
and both together (+0.7, z = +0.7) stay within the noise. 599 of the 8,216 games hit the time limit and count as survived. In the "orders" rows
the bot also gives random follow / hold / focus orders: "distance to spot" is how far the partner is from the place it should hold,
"damage on target" how much of its damage hits the enemy it should focus.

Neural and scripted games get dangerous at the same waves:

![Player deaths by start wave](ml/by_wave.png)

**Before and after the code review.** The first final test (25 December, before the fixes) gave nearly the same numbers: scripted 39 % ±2, neural partner
43 % ±2, neural vampires 37 % ±4, both 44 % ±4. With the same four seeds, 93 % of the games ran exactly the same again, so the fixes hardly touch these
test games. That is why we added six new seeds. Tables and every single game: `docs/ml/data/eval_after_fixes.md`, `eval_after_fixes.csv`,
`eval_final_before_fixes.csv`.

## What the networks see and decide

![What the two networks see and decide](ml/network_io.svg)

## How the networks learn

![Imitation, reinforcement learning, test games](ml/training_pipeline.svg)

**1. Imitation (DAgger).** The hand-written AI is the teacher.

1. The teacher plays ~90 s at 20x speed; every decision is recorded as *what the network would see* → *what the teacher does*.
2. The network is trained to give the same answer (supervised learning, 3 minutes).
3. Now the network plays, makes its own mistakes and gets into situations the teacher never does; the teacher is asked what it would
   have done there. With these samples added, the network is trained again (4-5 minutes).

After round 2 the vampires choose the teacher's direction within 1° (median), the partner aims within 4° while shooting. Where to walk is
harder for the partner: 10° off (median) and 20 % slower than the script.

**2. Reinforcement learning.** From there Unity ML-Agents continued by trial and error, the vampires as a team (MA-POCA: shared reward for
hurting the player), the partner with PPO (rewards for protecting the player and following orders). In test games on fresh seeds the
improved versions were not measurably better (partner 49 % / 47 % / 49 % player deaths before / half-way / after; vampires 35 % ±5
vs 41 % ±5), so the game uses the imitated networks.

**In the game** the networks run in our own ~100 lines of C# (`PolicyNet.cs`), checked against the original model. No ML package is
needed to play, and it works in the browser.

## What went wrong

![The December networks, measured fairly](ml/correction.png)

We trained eleven partner versions and two vampire teams (126 M steps) before we looked closely enough. What we found:

| What we believed | What was really going on |
|---|---|
| "The vampire team learned teamwork: the player dies in 88 %." | **They exploited a bug.** The bottle cooldown was only written in the scripted brain, not in the game rules. The network threw 4-5 times as often as allowed. In waves 8-15 the player died in 87 % of the games with only 0.1 touches per game: all bottles. With the rule enforced: 21 %, weaker than the script. |
| "Partner v10 is level with the script (37 % vs 33 %)." | **The test was unfair.** Swapping one role also changed how the bot player was controlled, the test had always used the same random seed, and we had picked the best of eleven versions on that same test. Measured fairly: 57 % vs 42 %, clearly worse. It also ignored the player's orders, which it had never seen in training. |
| "Copying the script only gets us so far, the rest needs better rewards." | **The copying was broken.** ML-Agents divides a network's movement output by 3 before the game sees it, but its built-in imitation does not account for that. Every copied agent moved at a third of the speed. With the correct scale, 3 minutes of imitation beat every earlier version. |
| "The evaluation is stable." | **It drifted.** Game time restarts at 0 in every run, but the bot's timers did not, so it slowly stopped dodging properly. The same bug slowed down the scripted partner in real games after the first run. |
| "Twelve neural vampires per game are enough for training." | **Train what you play.** Trained among scripted vampires, a team looked fine (45 %); when every vampire was neural it collapsed (3 %). |

What we take from it:

- **An agent optimises what you measure, not what you mean.** A surprisingly good result is a reason to look for a bug.
- **Rules belong in the game, not in the player's brain.** All rules now live in the bodies and are tested with a "greedy" brain
  that tries to break them (`VampireRulesTests`).
- **Test one change at a time, on fresh random seeds, with error bars**, and in the real game instead of the training reward.
- **Look at the simplest explanation first.** We tuned rewards for days; the cause was a factor of 3.

## Why the networks in the game do not beat the script

Measured on 30 December. The most important reasons first:

1. **They are copies.** `partner_c1` and `vampire_c1` learned to repeat the script's decisions. A copy gets nothing for finding something new.
2. **Only 3 % of the training could have improved them.** About 135 M of the 139 M steps ran with a known fault (missing bottle cooldown, unfair test,
   broken imitation). Only `partner_r1` (3 M) and `vampire_r1` (1.35 M) improved a good copy under correct rules.
3. **Steps are not games.** Every vampire counts its own steps, so `vampire_r1` saw only about 150 games, `partner_r1` about 2,500.
4. **The partner was paid for the wrong thing.** In waves 8-23 the scripted partner earns about 18 points per game for hits and kills close to the player; the
   player's death costs only 4. It also gets points for standing where the script stands, so a better position pays less.
5. **The test was too small for small progress.** With 80-144 games per network only a difference of about 16-22 points would have shown reliably.

Better play does exist. A hand-written partner that stands **in front of** the player makes 47 kills per game instead of 31, and in waves 8-23 the player dies in
38 % ±2 of the games instead of 44 % ±2 (1,920 simulator games each, ± one standard error).

## Next goal: a balanced game

> **Simulator only.** Everything in this section was measured without Unity, with a bot as the player. None of these networks is in the game. The code is on the
> branch [`claude/project-thread-ycbs68`](https://github.com/mohamadbachrouche/after-hour/tree/claude/project-thread-ycbs68/tools/headless), not merged into `main` yet.

**What "better" means now** (Mohamad, 30 December). If the player dies less and less, the game gets too easy. If the vampires win every time, it is no fun
either. So a better game is a **balanced** game with richer play than the script offers, not the highest number of kills or the fewest deaths. Today it is a cliff:
with the script the bot never dies in waves 1-7, but in about 70 % of the games in waves 16-23 and 87 % in waves 24-30.

**The simulator** (`tools/headless`) runs the real game rules without Unity, about 3,000 times faster than real time. It gives the same averages as the Unity test:
the player dies in 41 % of the games with the script in both, and with the neural partner in 44 % ±1 (simulator) and 43 % ±2 (Unity). Neural vampires were only compared roughly (128 games).

**A vampire network with a difficulty setting.** One network steers all vampires. About three times a second each vampire decides which spot near the player it
walks to and whether it throws. Besides what it saw before, it gets a **difficulty from 0 (easy) to 1 (hard)** and how many vampires are on each side of the
player. It first copied the script, then learned by trial and error in about 8,500 games. The level per wave is in a small file, so **a new target needs no new training**.

![Player deaths by start wave: script, vampire network and target](ml/balance.png)

| Player dies in waves | 1-7 | 8-15 | 16-23 | 24-30 | Mean distance to the target |
|---|---|---|---|---|---|
| Target (**placeholder**, not agreed yet) | 5 % | 15 % | 30 % | 45 % | – |
| Script | 0 % | 18 % ±2 | 69 % ±3 | 87 % ±2 | 22 points |
| Vampire network with difficulty setting | 0 % | 8 % ±2 | 32 % ±3 | 44 % ±3 | 4 points |
| The same + new partner network | 0 % | 6 % ±1 | 45 % ±3 | 46 % ±3 | 8 points |

1,024 new games per setup; ± is one standard error, the lines in the chart are the 95 % range. All games: `docs/ml/data/balance_simulator.csv`.

- **The gain is control, not strength.** In waves 8-30 the setting moves the deaths from 3 % to 36 %. The script stands at 55 %, so even the hardest setting is easier than the script.
- **Early waves stay too easy.** In waves 1-7 nobody dies at any setting. That needs other game numbers, for example more vampires.
- **More creative? Only a hint so far.** The vampires surround the player a little more evenly (0.44 instead of 0.37 on a scale from 0 = one side to 1 = all sides).
- **A network is not the only way.** A simple hand-written tactic (always cut off the player's way) also came closer to the target: 8 points instead of 22 (800 games).

**A new partner network** decides where to stand and whom to shoot. After about 27,000 training games it makes **42.7 kills per game, the script 31.3**
(2,080 new games each). The player dies just as often (42 % ±1 in both). So it plays better, but it hardly changes the balance.

**Two mistakes on the way.** First the hits on the player made up only 2 % of the vampires' reward, so easy and hard did not separate. Then the difficulty input was
scaled wrongly and worked like a switch: easy below 0.34, hard above 0.66.

## All 22 runs

![All 22 training runs and what came after each](ml/timeline.png)

What each run was for, the learning curves and what they show: `docs/archive/ML_HISTORY.md`.

## Open

- **Agree on the target:** how often should the player die in which wave? The numbers above are a placeholder until the three of us decide.
- Put the new networks into the game and confirm them with `tools/ml/evaluate.sh`; make waves 1-7 more dangerous.
- Play tests with real people: the bot is not a human player, people will die at other waves.
- A neural boss. The full list: `docs/ML_TODO.md`.

## Files

| What | Where |
|---|---|
| Networks in the game | `Assets/_Project/Resources/ML/AfterHourVampire.bytes`, `AfterHourPartner.bytes` (same as `.onnx` in `Assets/_Project/ML/Models/`) |
| Playing them | `Scripts/ML/Contract/PolicyNet.cs`, `NeuralBrains.cs` |
| Imitation | `Scripts/ML/TeacherLog.cs`, `tools/ml/record_teacher.sh`, `tools/ml/clone.py` |
| Reinforcement learning | `tools/ml/train.sh`, `ml/config/partner_rl.yaml`, `vampire_rl.yaml`, `Scripts/ML/Contract/RewardSpec.cs` |
| Evaluation, charts | `tools/ml/evaluate.sh`, `eval_summary.py`, `plot_charts.py` |
| Simulator, new networks (branch, not merged) | [`tools/headless`](https://github.com/mohamadbachrouche/after-hour/tree/claude/project-thread-ycbs68/tools/headless) |
| All runs, learning curves | `docs/archive/ML_HISTORY.md`, data in `docs/ml/data/` |
| Detailed logs | `docs/archive/ML_TRAINING_RUN.md` (first 13), `docs/archive/ML_TRAINING_RUN_2.md` (last 9) |

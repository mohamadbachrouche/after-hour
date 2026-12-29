# After Hour – the neural nets (December 2026)

In After Hour every vampire and the AI partner are played by **neural networks** that we trained on a MacBook Air M3. This page
explains how, how well they play, and what went wrong on the way. All 22 training runs: `docs/ML_HISTORY.md`. Commands: `ml/README.md`. Inputs, outputs, rewards:
`docs/ML_CONTRACT.md`.

> **Correction (25 December 2026).** An earlier version of this page reported vampires that kill the player in 88 % of the games
> and a partner "level with the script". Both were wrong, see [What went wrong](#what-went-wrong). The networks described
> here are new.

## In one minute

| | |
|---|---|
| **What** | Two small networks: one shared by all vampires (53 inputs), one for the partner (130 inputs). Two hidden layers of 256 neurons each. |
| **How** | They first learn by **imitation** from our hand-written AI (minutes), then we tried to improve them by **reinforcement learning** (hours). |
| **Result** | The neural vampires are about as dangerous as the scripted ones (the player dies in 38 % ±2 of the test games, all scripted: 41 % ±1). The neural partner keeps the player alive about as well as the scripted one (43 % ±2, within the noise; 44 % vs 44 % when it gets orders), with about a fifth fewer kills, and it **obeys orders**: told to hold, it stays within 12 px of the spot (script: 10 px). |
| **Honest limit** | They play *as well as* their teacher, not better: 3 M (partner) and 1.35 M (vampires) more steps of reinforcement learning made no measurable difference. The boss is still scripted. |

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
same. ± is one standard error; |z| above 2 means a real difference to the scripted game, below that it is noise. In the "orders" rows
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

## All 22 runs

![All 22 training runs and what came after each](ml/timeline.png)

What each run was for, the learning curves and what they show: `docs/ML_HISTORY.md`.

## Open

- Play tests with real people: the bot is not a human player.
- Networks that beat their teacher (`docs/ML_TODO.md`), a neural boss.

## Files

| What | Where |
|---|---|
| Networks in the game | `Assets/_Project/Resources/ML/AfterHourVampire.bytes`, `AfterHourPartner.bytes` (same as `.onnx` in `Assets/_Project/ML/Models/`) |
| Playing them | `Scripts/ML/Contract/PolicyNet.cs`, `NeuralBrains.cs` |
| Imitation | `Scripts/ML/TeacherLog.cs`, `tools/ml/record_teacher.sh`, `tools/ml/clone.py` |
| Reinforcement learning | `tools/ml/train.sh`, `ml/config/partner_rl.yaml`, `vampire_rl.yaml`, `Scripts/ML/Contract/RewardSpec.cs` |
| Evaluation, charts | `tools/ml/evaluate.sh`, `eval_summary.py`, `plot_charts.py` |
| All runs, learning curves | `docs/ML_HISTORY.md`, data in `docs/ml/data/` |
| Detailed logs | `docs/ML_TRAINING_RUN.md` (first 13), `docs/ML_TRAINING_RUN_2.md` (last 9) |

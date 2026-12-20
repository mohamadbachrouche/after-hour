# After Hour – ML results (December 2026)

The vampires and the AI partner were trained with reinforcement learning (Unity ML-Agents) on a MacBook Air M3,
about 96 M steps in total (94 M in the main runs). This page sums up what was trained, how well it plays and what we learned. Commands and
setup: `ml/README.md`. Every run in detail: `docs/ML_TRAINING_RUN.md`.

**The normal game still plays with the scripted brains.** The trained models are in `Assets/_Project/ML/Models/` and
can be switched on in the **AI build** of the game (`tools/ml/build_game_ai.sh`, `docs/PLAYING.md` E): settings
"AI vampires (trained)", "AI partner (trained)" and "Record my play".

## In one minute

| | Result (final evaluation, current rules with attack slots per hero) |
|---|---|
| **AI vampires** (team v2, MA-POCA) | **Much stronger than the script:** the player dies in **88 %** of the episodes instead of **33 %**. Too strong for normal play; good as a "hard" option. |
| **AI partner** (best: v6) | **Not better than the script in the normal game:** the player dies in **50 %** vs **33 %**. Every trained partner (v4, v6, v7) ends at ~50 % there, whatever the inputs or reward. **Against the AI vampires v6 is much better than the script** (45 % vs 87 %). The scripted partner stays the default. |
| What made the difference | Changing **how** we train (reward, copying the script first, team training, starting at later waves) – not training longer. From v4 on, more steps only made the curves oscillate. |

![Player deaths and partner kills per setup](ml/evaluation.png)

## How it is measured

`tools/ml/evaluate.sh 400` runs the training app without a trainer in four setups (scripted, AI partner, AI vampires,
both AI). Each setup plays 8 arenas for ~7 minutes at 20x speed (300–400 episodes); every episode starts at a random
wave from 8 to 30 with a matching build and lasts up to 3 waves. The player is the bot (`BotPlayerBrain`). Measured
per episode: did the player die, damage the player took, partner kills. With 300–400 episodes a death share is
accurate to about ±2–3 points (one standard error).

Final evaluation (`ml/results/eval_20261220_2226`, partner v6, vampires v2, attack slots per hero on):

| Setup | Episodes | Player dies | waves 8-15 | 16-23 | 24-30 | Damage taken / ep. | Partner kills / ep. |
|---|---|---|---|---|---|---|---|
| Scripted (today's game) | 410 | **33 % ±2** | 7 % | 40 % | 48 % | 103.4 | 26.7 |
| AI partner (v6) | 312 | 50 % ±3 | 14 % | 62 % | 77 % | 110.1 | 20.8 |
| AI vampires (v2) | 413 | **87 % ±2** | 81 % | 88 % | 89 % | 133.4 | 16.3 |
| Both AI | 273 | **45 % ±3** | 33 % | 52 % | 52 % | 112.6 | 17.6 |

## The vampire team

All vampires of an arena form one team (`SimpleMultiAgentGroup`) and train with MA-POCA: a shared team reward
(player hurt +, player killed +1, a wave the player survives −) plus small personal terms (closing in +, dying −).

| Team | Trained | Player dies (scripted partner) |
|---|---|---|
| Scripted vampires | – | 33–44 % (depending on the attack-slot rules) |
| Team v1 | 8 M steps, no attack slots, against partner v1 | 89 % |
| **Team v2** | 3 M steps, **attack slots on**, against partner v4 | **88 %** |

Both teams learned their teamwork in the first ~1.5 M steps; after that the team reward stayed flat (see the chart
below). Even with attack slots (only 4 vampires may hit the player at once) the trained team kills the player in
almost 9 of 10 episodes, in ~90 s instead of ~145 s. In the game this is a "hard mode", not a default.

## The AI partner, version by version

![Learning curves](ml/learning_curves.png)

| Version | How it was trained | Partner kills / ep. | Player dies |
|---|---|---|---|
| Script | – | 25.7–26.7 | 33–43 %\* |
| v1 | RL from scratch (5 M), paid for **any** kill of the team | 3.4 | 74 % |
| v2 | RL from scratch (5 M), paid for its **own** kills and damage | 6.1 | 66 % |
| v3 | **copies the script first** (behaviour cloning on recorded demos), then RL (25 M) | 25.0 | 58 % |
| **v4** | v3 + 10 M, **protecting the player weighs 3x more**, half the time against trained vampires | **27.9** | **47 %** |
| v5 | v4 + 10 M with a small imitation reward (GAIL) and attack slots per hero | 13.9 | 48 % |
| **v6** | **new inputs** (the 4 vampires closest to the player, line of sight, crowding) + **protection reward**; copies the script first, then RL (20 M) | 20.8 | 50 % (vs AI vampires **45 %**) |
| v7 | v6 + 8 M with a doubled protection reward, scripted vampires only | 21.9 | 50 % (vs AI vampires 57 %) |

\* The script's own result depends on the rules: 43 % without attack slots, 33–36 % with slots per hero. Versions
v1–v4 were measured without slots, v5 and the final table with slots per hero. In the same build v4 scored 41–50 %
against the script's 33–36 %.

What each step taught us:

- **v1 – reward hacking.** Paid for every team kill and for standing near the player, it learned to stand next to
  the player and do nothing. Pay what the agent itself does.
- **v2 – from scratch is too slow.** It learned to fight, but far too slowly to catch up with the script.
- **v3 – copying first is the big step.** Behaviour cloning on recorded script play lifted kills from 6 to 25.
- **v4 – reward shaping matters more than steps.** Weighting the player's damage and death higher cut player
  deaths from 58 % to 47 %.
- **v5 – more steps stopped helping.** Another 10 M steps with GAIL made it worse; the curves only oscillated.
- **v6 – the missing inputs.** The script sees which vampires threaten the player and checks walls; the network did
  not. With those inputs and a protection reward v6 learned steadily (2 M averages rose in every block, -2.9 → +5.3)
  and became **the best partner against the AI vampires** (45 % player deaths; script 87 %, v4 60 %).
- **v7 – stronger protection reward:** no change in the normal game (50 %), worse against the AI vampires.
- **The ~50 % ceiling.** v4, v6 and v7 all end at ~50 % player deaths against scripted vampires, the script at 33 %,
  although their rewards and inputs differ. Something structural is left. Suspects to check next: (1) contact damage –
  a vampire holding a *partner* slot also hurts the player when it touches him, so a partner that stays close to the
  player adds attackers around him (the script keeps its distance and stands "behind" the player); (2) the bot player
  the partner trained with behaves differently from what the scripted partner was tuned for.

## Game rules changed on the way: attack slots

In the late waves the player was walled in by vampires and died within seconds. Now at most 4 melee vampires may
attack the player at once (3 per partner); the rest circle on a ring and wait. With the bot, player deaths fell from
44 % to 28–36 %, late waves from 66 % to 38–48 % (`docs/balance_probe.md`, ASSUMPTIONS A27).

## What made training work (and what broke it)

- **Start episodes at later waves.** From wave 1 the bot was almost never hit, so the vampires got no reward at all.
- **Team training (MA-POCA)** with a shared team reward counted once per team.
- **Behaviour cloning from the script** for the partner (`tools/ml/record_demos.sh`).
- **Change the method, not the length:** every real improvement came from a change of reward or method; longer
  runs of the same setup oscillated.
- Bugs found on the way (all fixed, `ml/README.md` → Pitfalls): classes in files with other names (saved as missing
  scripts), the `DecisionRequester` added before the agent, behaviour cloning reading the whole demo buffer on every
  update, a test script that could report a stale pass.

## Next steps (`docs/ML_TODO.md`)

1. **A partner that beats the script:** inputs and protection reward are done (v6). Next, check the ~50 % ceiling:
   measure the partner–player distance (script vs v6) and whether partner-slot vampires hurt the player; if so, only
   let a vampire hurt the hero whose slot it holds, then retrain from v6 (~2 h).
2. **Tune the AI vampires as a difficulty option** instead of retraining weaker: mix trained and scripted vampires
   (`-afterhourInferShare` exists for training), or let them decide less often.
3. **Use the recordings:** collect "Record my play" files from Philipp, Mohamad and Khan (one folder each) and test
   the models against each real play style.

## Files

| What | Where |
|---|---|
| Models (current) | `Assets/_Project/ML/Models/AfterHourPartner.onnx` (v6), `AfterHourVampire.onnx` (team v2) |
| Trainer configs | `ml/config/vampire.yaml` (MA-POCA), `partner.yaml`, `partner_bc.yaml` (v3), `partner_finetune.yaml` (v4, v7), `partner_gail.yaml` (v5), `partner_v6.yaml` (v6) |
| Scripts | `tools/ml/` (setup, build, train, record demos, evaluate, plot, attack-slot probe, AI game build) |
| Rewards / observations | `docs/ML_CONTRACT.md`, `Assets/_Project/Scripts/ML/Contract/RewardSpec.cs` |
| Speed / balance | `docs/ML_BENCHMARK.md`, `docs/balance_probe.md` |
| Run log | `docs/ML_TRAINING_RUN.md` |

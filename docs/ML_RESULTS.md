# After Hour – ML results (December 2026)

The vampires and the AI partner were trained with reinforcement learning (Unity ML-Agents) on a MacBook Air M3.
This page sums up what was trained, how well it plays, and what comes next. Commands and setup: `ml/README.md`.
Every run in detail: `docs/ML_TRAINING_RUN.md`. **The game itself still plays with the scripted brains**; the
trained models live in `Assets/_Project/ML/Models/` and are only used by the training app.

## In one minute

| | Result |
|---|---|
| **Vampire team** (MA-POCA, 8 M steps, 2 h 15) | **Works.** With trained vampires the player dies in **89 %** of the episodes instead of **43 %**, in about half the time. |
| **AI partner** (best: v4, 35 M steps in total) | **As good as the script, not better yet.** Kills a bit more (27.9 vs 25.7 per episode), player deaths 47 % vs 43 % (within the measuring noise). Against the trained vampires it protects the player **much better** than the script (64 % vs 89 % player deaths). |
| Training time on the laptop | Partner ~45 min per 5 M steps, vampire team ~2 h 15 per 8 M steps. |

![Player deaths and partner kills per setup](ml/evaluation.png)

## How it is measured

`tools/ml/evaluate.sh 400` runs the training app without a trainer in four setups (scripted, trained partner,
trained vampires, both trained). Each setup plays 8 arenas for ~7 minutes at 20x speed, about 300–460 episodes;
every episode starts at a random wave from 8 to 30 with a matching build and lasts up to 3 waves. The player is
the bot (`BotPlayerBrain`). Measured per episode: did the player die, damage the player took, partner kills.
With ~300–460 episodes a player-death share is accurate to about ±2–3 points (one standard error).

## The vampire team

All vampires of an arena form one team (`SimpleMultiAgentGroup`) and train with MA-POCA: they share a team
reward (player hurt +, player killed +1, wave survived by the player −), each vampire also gets a small reward
for closing in and a penalty for dying. They learned the teamwork early (the shared reward rose in the first
~1 M steps and then stayed flat), and it shows in the game:

| | Player dies | Damage taken / episode | Episode length |
|---|---|---|---|
| Scripted vampires | 43 % | 109.5 | 134 s |
| **Trained vampires** | **89 %** | 133.1 | **~75 s** |

The current model was trained against partner v1 (the weak one) and **before the attack slots** existed
(`docs/balance_probe.md`): with slots on it would have to be retrained. Retraining it against a strong partner is the
obvious next step once a partner beats the script.

## The AI partner, version by version

![Learning curves](ml/learning_curves.png)

| Version | How it was trained | Partner kills / episode | Player dies |
|---|---|---|---|
| Script (today's game) | — | 25.7 | **43 %** |
| v1 | RL from scratch (5 M), paid for **any** kill of the team | 3.4 | 74 % |
| v2 | RL from scratch (5 M), paid for its **own** kills and damage | 6.1 | 66 % |
| v3 | **copies the script first** (behaviour cloning on recorded demos), then RL (25 M) | 25.0 | 58 % |
| **v4** | v3 + 10 M more, **protecting the player weighs 3x more**, half the time against trained vampires | **27.9** | **47 %** |

What each step taught us:

- **v1 – reward hacking.** It was paid for every team kill (the player makes ~130 per episode) and for standing
  near the player, so it learned to stand next to the player and do nothing. Lesson: pay what the agent itself does.
- **v2 – from scratch is too slow.** With the fixed reward it learned to fight, but far too slowly to catch up
  with the script in 5 M steps.
- **v3 – copying first is the big step.** Starting from the recorded script (behaviour cloning) jumped the kills
  from 6 to the script's level. But it protected the player less than the script.
- **v4 – protecting the player.** Higher penalties for player damage and death, and practice against trained
  vampires too: player deaths dropped from 58 % to 47 %, close to the script, with slightly more kills.

Player deaths by start wave (long evaluations):

| Start wave | Script | v3 | v4 |
|---|---|---|---|
| 8–15 | 14 % | 24 % | 22 % |
| 16–23 | 55 % | 65 % | 55 % |
| 24–30 | 65 % | 83 % | 69 % |

v4 is as good as the script from wave 16 on; it still loses a few more players in the early waves.

## What made training work (and what broke it)

- **Start episodes at later waves.** From wave 1 the bot player was almost never hit, so the vampires got no
  reward at all. Episodes now start at a random wave (vampires 8–30, partner 1–30).
- **Team training (MA-POCA) for the vampires**, a shared team reward counted once per team.
- **Behaviour cloning from the script** for the partner (recorded with `tools/ml/record_demos.sh`).
- Bugs found on the way: two classes in files with other names (Unity saved them as missing scripts), the
  `DecisionRequester` added before the agent (an empty agent took every decision), behaviour cloning reading the
  whole demo buffer on every update (5x slower). All fixed; see `ml/README.md` → Pitfalls.

## Next steps

1. **Partner v5:** v4 is at the script's level; to beat it, train longer against a mix of opponents and keep
   some imitation (GAIL) so it does not lose the script's good positioning in the early waves.
2. **Vampires v2:** retrain the team against the best partner (v4 already protects better than the script against
   trained vampires, so the vampires have to get smarter).
3. **In the game:** an optional "AI vampires" / "AI partner" setting that loads the models, once they are
   clearly better (needs the `AFTERHOUR_ML` define in the game build).
4. **Per-player logs** (Philipp, Mohamad, Khan) for testing the models against real play styles (`docs/ML_TODO.md`).

## Files

| What | Where |
|---|---|
| Trained models | `Assets/_Project/ML/Models/AfterHourPartner.onnx` (v4), `AfterHourVampire.onnx` |
| Trainer configs | `ml/config/vampire.yaml` (MA-POCA), `partner.yaml`, `partner_bc.yaml` (v3), `partner_finetune.yaml` (v4) |
| Scripts | `tools/ml/` (setup, build, train, record demos, evaluate, plot) |
| Rewards / observations | `docs/ML_CONTRACT.md`, `Assets/_Project/Scripts/ML/Contract/RewardSpec.cs` |
| Speed | `docs/ML_BENCHMARK.md` |
| Run log | `docs/ML_TRAINING_RUN.md` |

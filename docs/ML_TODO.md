# ML to-do (to split between Mohamad, Philipp and Khan)

Results so far: `docs/ML_RESULTS.md`.

Short list of what comes next for the ML part. Interface details: `docs/ML_CONTRACT.md`, how to run: `ml/README.md`.

## Fix first (found by the speed test, see `docs/ML_BENCHMARK.md`)

- [x] Move `TrainingConfig` into its own file `TrainingConfig.cs` (the prefab lost it, so `UseMl` could never be switched on). Test: `TrainingPrefabKeepsItsConfigAndMlStaysOff`.
- [x] Agents sent 0 observations, no episode ended, reward stayed 0. Cause: `DecisionRequester` was added before the agent, so its
      `[RequireComponent(typeof(Agent))]` added a plain base `Agent` that got every decision. Fixed in `MLBrainInstaller.Attach`.
- [x] `ml/README.md`: Python setup notes (grpcio override, `setuptools<70`, `torch==2.4.1`).

## Training

- [x] **First end-to-end training (2026-12-19)**, see `docs/ML_TRAINING_RUN.md`: vampire team clearly stronger (player deaths
      43 % → 89 %); partner reward-hacked (kills 26 → 3 per episode).
- [x] **Fix the partner reward** (v2: own kills / own damage, no team-kill credit, smaller proximity bonus). Partner v2:
      kills 3.4 → 6.1 per episode, still far below the scripted partner (26.7).
- [x] **Partner: start from the scripted partner** (demos + behaviour cloning, then RL, 25 M steps): v3 kills as much as
      the script (25-27 per episode) but the player dies more often (58 % vs 43 %). See `docs/ML_TRAINING_RUN.md`, run 3.
- [x] **Partner v4: protect the player more** (player damage -0.03, death -4, half the arenas with trained vampires, from
      v3, 10 M): 27.9 kills, 47 % player deaths (script 25.7 / 43 %) – at the script's level, not clearly better.
      Results: `docs/ML_RESULTS.md`.
- [x] **Partner v5** (v4 + GAIL + 10 M, slots per hero): worse than v4 (13.9 kills, 48 % deaths). Longer training stopped helping.
- [x] **New partner setup** (v6: threats to the player + line of sight as inputs, protection reward; v7: stronger reward):
      best partner against the AI vampires (45 % vs 87 %), still 50 % vs 33 % against scripted vampires.
- [x] **Find the ~50 % ceiling:** not partner-slot hits (1–6 %), but distance (script 49 px, v6 109 px). Partner v8 with a
      proximity reward: **42 %** (script 33 %); v9 pulled closer was worse (47 %).
- [x] **Partner v10: reward the script's position** (`PartnerLogic.FollowPoint`): **37 % ±3 vs the script's 33 % ±2** –
      level within the noise, slightly less damage taken.
- [ ] **Confirm with humans:** play-test v10 in the AI build ("AI partner") and a longer evaluation; only then consider it
      as the default partner.
- [x] **Vampires v2** (3 M, attack slots on, against partner v4): player deaths 88 % (script 33 %).
- [ ] **AI vampires as a difficulty option:** mix trained and scripted vampires or let them decide less often (not retrain weaker).
- [x] **Optional "AI vampires / AI partner" setting in the game**: AI build (`tools/ml/build_game_ai.sh`, `docs/PLAYING.md` E).

- [x] **Vampires train as a team: MA-POCA instead of PPO.** `ml/config/vampire.yaml` uses `trainer_type: poca`; all vampire
      agents of one arena are one `SimpleMultiAgentGroup` with a shared team reward (player hurt, player died, minus
      cleared waves), see `docs/ML_CONTRACT.md`. Checked with a 200 k-step run (setup only, no real training).
- [x] **Training must reach the player.** From wave 1 the bot took 0 damage in 37 of 38 episodes (team reward 0). Episodes
      now start at a random wave (`TrainingConfig.StartWaveMin/Max`, `-afterhourStartWaves`, default vampires 8–30):
      team reward about +1 to +2 per episode in the check run.
- [x] **Ready to start:** `tools/ml/setup_env.sh`, `build_training.sh`, `train.sh partner|vampire` (see `ml/README.md`).
      Python env and training app are built; nothing has been trained yet.
- [x] Vampire training with the *trained* partner (`AH_INFER=partner`, models built into the training app).
- [x] **Partner (AI teammate) as a neural network** (v1–v5, `docs/ML_RESULTS.md`).
- [x] **RL from scratch** (partner v1/v2, vampire team), later with imitation for the partner (v3+).
- [x] Late waves: episodes start anywhere in the start-wave range (partner 1–30, vampires 8–30).

## Balance (2026-12-20)

- [x] **Attack slots** (4 melee vampires attack at once): bot player deaths 44 % → 28 %, waves 24–30 66 % → 38 %
      (`docs/balance_probe.md`).
- [x] **Slots per hero**: player 4, each partner 3 (`partnerAttackSlots`).
- [x] **Retrain the vampire team with attack slots on**: team v2 (see above).

## Logs

- [ ] **Collect recordings** from Philipp, Mohamad and Khan (AI build, "Record my play") and test the models against each style.

- [x] **Record play logs per person: 3 profiles (Philipp, Mohamad, Khan)**: AI build → "Record my play", one folder per
      profile (`demos/<profile>/`), the player is only observed. Not used for training yet.
- [x] Philipp's web game has no recorder: decided, logs come from the Unity AI build (his HTML stays untouched).

## Speed test

- [x] **Benchmark how fast training runs on a MacBook Air M3 (16 GB)**, on a separate copy, without touching the game
      or the training code. Part 1 (simulation speed, no Python needed) and part 2 (ML-Agents trainer speed, needs
      `pip install mlagents`). Results: `docs/ML_BENCHMARK.md`.

## Decided

- Elites and traits stay in the game for now (they barely cost training time: episodes stop at wave 3, elites start at wave 11).
  They can be switched off in the training config if needed; removing them from the game is not planned.

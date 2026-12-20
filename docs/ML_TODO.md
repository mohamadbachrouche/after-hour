# ML to-do (to split between Mohamad, Philipp and Khan)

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
- [ ] **Partner v4: protect the player more** (higher penalty for player damage / death, train against scripted + trained
      vampires, maybe GAIL). It must beat the scripted partner before it replaces it; then retrain the vampires against it.

- [x] **Vampires train as a team: MA-POCA instead of PPO.** `ml/config/vampire.yaml` uses `trainer_type: poca`; all vampire
      agents of one arena are one `SimpleMultiAgentGroup` with a shared team reward (player hurt, player died, minus
      cleared waves), see `docs/ML_CONTRACT.md`. Checked with a 200 k-step run (setup only, no real training).
- [x] **Training must reach the player.** From wave 1 the bot took 0 damage in 37 of 38 episodes (team reward 0). Episodes
      now start at a random wave (`TrainingConfig.StartWaveMin/Max`, `-afterhourStartWaves`, default vampires 8–30):
      team reward about +1 to +2 per episode in the check run.
- [x] **Ready to start:** `tools/ml/setup_env.sh`, `build_training.sh`, `train.sh partner|vampire` (see `ml/README.md`).
      Python env and training app are built; nothing has been trained yet.
- [ ] Vampire training with the *trained* partner (today the partner stays scripted while the vampires learn): put the
      partner model into `MLModels` and build it into the training app.
- [ ] **Partner (AI teammate) as a neural network**, trained with RL against the scripted vampires first.
- [ ] **RL from scratch** (no imitation pre-training). Order: partner first (vampires scripted), then the vampire
      team (partner fixed), one side learning at a time.
- [x] Late waves: episodes start anywhere in the start-wave range (partner 1–30, vampires 8–30).

## Logs

- [ ] **Record play logs per person: 3 profiles (Philipp, Mohamad, Khan).** Every log is tagged with its profile,
      never mixed. Not used for training for now (later: testing against each style, or imitation per style).
- [ ] Philipp's web game has no recorder: logs come from the Unity version (or a logger added to the HTML).

## Speed test

- [x] **Benchmark how fast training runs on a MacBook Air M3 (16 GB)**, on a separate copy, without touching the game
      or the training code. Part 1 (simulation speed, no Python needed) and part 2 (ML-Agents trainer speed, needs
      `pip install mlagents`). Results: `docs/ML_BENCHMARK.md`.

## Decided

- Elites and traits stay in the game for now (they barely cost training time: episodes stop at wave 3, elites start at wave 11).
  They can be switched off in the training config if needed; removing them from the game is not planned.

# ML to-do (to split between Mohamad, Philipp and Khan)

Short list of what comes next for the ML part. Interface details: `docs/ML_CONTRACT.md`, how to run: `ml/README.md`.

## Fix first (found by the speed test, see `docs/ML_BENCHMARK.md`)

- [x] Move `TrainingConfig` into its own file `TrainingConfig.cs` (the prefab lost it, so `UseMl` could never be switched on). Test: `TrainingPrefabKeepsItsConfigAndMlStaysOff`.
- [x] Agents sent 0 observations, no episode ended, reward stayed 0. Cause: `DecisionRequester` was added before the agent, so its
      `[RequireComponent(typeof(Agent))]` added a plain base `Agent` that got every decision. Fixed in `MLBrainInstaller.Attach`.
- [x] `ml/README.md`: Python setup notes (grpcio override, `setuptools<70`, `torch==2.4.1`).

## Training

- [ ] **Vampires train as a team: MA-POCA instead of PPO.** Switch `ml/config/vampire.yaml` to `trainer_type: poca`
      and put all vampire agents of one arena into one `SimpleMultiAgentGroup` with a shared team reward
      (player hurt / player died). Goal: they surround, block and flank instead of following the player in a circle.
- [ ] **Partner (AI teammate) as a neural network**, trained with RL against the scripted vampires first.
- [ ] **RL from scratch** (no imitation pre-training). Order: partner first (vampires scripted), then the vampire
      team (partner fixed), one side learning at a time.
- [ ] Late waves: start some training episodes at later waves (today every episode starts at wave 1 and stops after 3 waves).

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

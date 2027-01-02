# To-do (Mohamad, Philipp, Khan)

Results: `docs/ML_RESULTS.md`. How to train: `ml/README.md`. Submission: 19 January 2027.

**Goal since 30 December:** a balanced game with richer play than the script, not the strongest networks (`docs/ML_RESULTS.md`, "Next goal: a balanced game").

## Next

- [ ] **Agree on the target (all three of us).** How often should the player die in which wave? Placeholder until then: 5 % in waves 1-7, 15 % in 8-15,
      30 % in 16-23, 45 % in 24-30. New numbers need no new training, only other levels per wave.
- [ ] **Merge the simulator** (`tools/headless`, branch `claude/project-thread-ycbs68`).
- [ ] **Put the new networks into the game:** the vampires with the difficulty setting and the partner that chooses its position. Then confirm them in
      Unity with `tools/ml/evaluate.sh`. So far they only ran in the simulator.
- [ ] **Make waves 1-7 more dangerous.** No vampire behaviour can do that; it needs other game numbers, for example more vampires.
- [ ] Compare Philipp's own networks with ours in the same test (needs his network files, settings and the version of the game he trained with).
- [ ] **Play it.** Each of us plays a few runs with the neural nets on and off (Settings) and writes down: is it fun, too easy, too
      hard, does the partner feel helpful? The bot cannot answer that.
- [ ] Record our play (Settings > "Record my play", desktop build) and test the networks against each style.

## Game

- [ ] Start the Windows build once on a real Windows PC.
- [ ] Sprites for the partner, elites and traits (`docs/ART_TODO_PHILIPP.md`).
- [ ] Make the crates solid, as in the web game (they are only drawn today).

## Ideas

- [ ] Vampires and partner training against each other, so that each side has to answer the other's new tactics. Accept a network only if
      `tools/ml/evaluate.sh` shows it on several seeds.
- [ ] Measure creativity: how often a network decides differently from the script, from how many sides the vampires attack, short clips.
- [ ] New moves for the vampires, such as a sprint or a feint. Today a network only decides where to walk and when to throw. This changes the game for the script too.
- [ ] Neural boss (inputs, outputs and rewards exist in `docs/ML_CONTRACT.md`; `clone.py` would need the role).
- [ ] A difficulty choice for the player, using the difficulty setting of the vampire network.

## Done (December 2026)

- [x] Simulator without Unity, a partner network with more kills than the script, a vampire network with a difficulty setting (30 December, simulator only).
- [x] All 22 training runs documented with charts (`docs/archive/ML_HISTORY.md`).
- [x] Neural vampires and partner on by default, also in the browser; the partner follows F / G / H.
- [x] Rules in the bodies, fair evaluation, correct imitation (see "What went wrong" in `docs/ML_RESULTS.md`).
- [x] First runs v1-v11 (`docs/archive/ML_TRAINING_RUN.md`).

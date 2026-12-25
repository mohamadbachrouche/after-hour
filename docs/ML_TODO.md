# ML to-do (Mohamad, Philipp, Khan)

Results: `docs/ML_RESULTS.md`. How to train: `ml/README.md`. Submission: 19 January 2027.

## Next

- [ ] **Play it.** Each of us plays a few runs with the neural nets on and off (Settings) and writes down: is it fun, too easy, too
      hard, does the partner feel helpful? The bot cannot answer that.
- [ ] Record our play (Settings > "Record my play", desktop build) and test the networks against each style.

## Ideas

- [ ] Networks better than their teacher: longer reinforcement learning, other rewards, or vampires and partner training against
      each other. Accept one only if `tools/ml/evaluate.sh` shows it on several seeds.
- [ ] Neural boss (inputs, outputs and rewards exist in `docs/ML_CONTRACT.md`; `clone.py` would need the role).
- [ ] Difficulty levels by how often the vampires decide or how many are neural.

## Done (December 2026)

- [x] Neural vampires and partner on by default, also in the browser; the partner follows F / G / H.
- [x] Rules in the bodies, fair evaluation, correct imitation (see "What went wrong" in `docs/ML_RESULTS.md`).
- [x] First runs v1-v11 (`docs/ML_TRAINING_RUN.md`).

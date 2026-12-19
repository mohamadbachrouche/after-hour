# ML speed test (MacBook Air M3, 16 GB)

Run on a throwaway copy of the project (scratchpad clone, temporary editor script); nothing in the game or the
training code was changed.

## Part 1: simulation only (2026-12-19)

One Unity process, batch mode, no graphics. 8 training arenas (`TrainingArena`, bot player, scripted vampires and
partner, default `EpisodeWaves = 3`), 50 Hz ticks, 90 s wall time. Observations were built for every agent at its
decision period (vampires every 10 ticks, at most 12 per arena; partner every 5 ticks), so their cost is included.
No ML-Agents / Python in the loop.

| Measure | Value |
|---|---|
| Arena ticks per second | 9,610 |
| Game speed per arena | ×24 real time |
| Vampire decisions per second | **3,394** |
| Partner decisions per second | **1,922** |
| Average vampires alive | 3.5 (waves 1–3) |
| Episodes finished in 90 s | 127 |

What it means (simulation alone, one process):

| Brain | Steps | Time if only the game counted |
|---|---|---|
| Partner | 5 M | ~45 min |
| Vampire team | 8 M | ~40 min |

The game itself is fast. The real limit will be the Python trainer (network updates and the Unity ↔ Python link),
usually 2–4× slower than the game alone: estimate ~1.5–3 h per brain, so the whole first round fits in one night.
Several Unity processes (`--num-envs`) can raise the game side further; the M3 has 8 cores.

Average vampires alive is only 3.5 because every episode starts at wave 1 and stops after 3 waves: late waves
(and elites, from wave 11) are not trained yet.

## Part 2: with the ML-Agents trainer

Not run yet: needs a Python 3.10 environment with `mlagents==1.1.0` (and PyTorch).

# Assumptions and decisions taken without asking

| # | Decision | Reason |
|---|---|---|
| A1 | Unity project lives at the repo root (`Assets/`, `Packages/`, `ProjectSettings/`), docs in `docs/`, web original in `reference/`. | Simplest layout for git, CI and batch mode. |
| A2 | ML-Agents 4.0.0 (+ Inference Engine 2.4.1) is installed and compiles; our ML code is still guarded by `AFTERHOUR_ML` so it is off by default. | Spec §2 – keeps the default game free of ML dependencies at runtime. |
| A3 | Simulation uses its own lightweight 2D collision (circles vs. circles / axis-aligned boxes) instead of PhysX. | Deterministic per arena, independent of physics scenes, cheap at `timeScale = 20`, several arenas side by side without layer tricks. |
| A4 | Presentation-only services (localization lookup, settings) may be static; simulation code never is. | The "no singletons" rule exists so arenas can run side by side; UI language is per process anyway. |
| A5 | The boss is shown as **"Bvici"** (spec); the web code calls him "Count 909". Name lives in `boss.json` (`displayName`). | Spec §3.1 names him Bvici. |
| A6 | Weapon swap moved from **F** to **R / mouse wheel**, because F/G/H are the partner commands (spec §3.3). | Key conflict. |
| A7 | Simulation keeps the original pixel units (arena 640×360 px); 1 px = 0.05 m in the 3D world (arena 32×18 m). | Every number from the web game can be ported 1:1 and checked against PORT_PLAN. |
| A8 | The arena also ticks during the intermission (player walks to the chest, marks get collected), like the original; vampires do not exist then. | Original behaviour. |
| A9 | Reward compensation for the smaller cap (10+w instead of 20+2w): XP ×1.15 and Pfandmarken ×1.2 per kill, ramped from ×0.85 of that at wave 1 to full at wave 12 (`waves.json`), on top of elites (×3 rewards) and the richer type mix. Calibrated with the balance probe (bot, original vs new rules): after wave 30 −2 % levels, −1 % Pfandmarken (docs/balance_probe.md). A first guess of ×1.6 gave +26 % levels / +60 % marks. | Spec §3.2: same number of level-ups/purchases as the original. Early waves are not cap-limited, late waves are. |
| A10 | Late-game: wave bands (HP/damage/speed multipliers), earlier type unlocks (thrower 6, tank 14, glow 22 instead of 11/21/31), elites from wave 11, traits from wave 11–25, wave events (blackout 7/17/27/37, rush 13/23/33/39, tank wave 16/26/36, glow party 24/34; endless repeats every 10). | Spec §3.2 "upgrades, not just more spawns". |
| A11 | Original "phase 2" of the boss is dead code (never triggered) → not ported. | Faithful port. |
| A12 | Test-mode cheats (password 1234, aim-assist password) are not ported to the player UI; the bot and test hooks replace them. | Debug features of the web build. |
| A13 | 130/140 presets changed from hard house/trance to techno at the user's request (Berlin techno club). All four music loops are now dark warehouse techno (130 deep/hypnotic, 140 peak-time, 150 acid, 160 industrial); arrangement, file names and sidecar format are unchanged. | The game is set in a Berlin techno club; 140 is the default preset and sounded like trance. |

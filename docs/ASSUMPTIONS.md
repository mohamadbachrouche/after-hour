# Assumptions and decisions taken without asking

| # | Decision | Reason |
|---|---|---|
| A1 | Unity project lives at the repo root (`Assets/`, `Packages/`, `ProjectSettings/`), docs in `docs/`, web original in `reference/`. | Simplest layout for git, CI and batch mode. |
| A2 | ML-Agents 4.0.0 (+ Inference Engine 2.4.1) is installed and compiles; our ML code is still guarded by `AFTERHOUR_ML` so it is off by default. | Spec §2 – keeps the default game free of ML dependencies at runtime. |
| A3 | Simulation uses its own lightweight 2D collision (circles vs. circles / axis-aligned boxes) instead of PhysX. | Deterministic per arena, independent of physics scenes, cheap at `timeScale = 20`, several arenas side by side without layer tricks. |
| A4 | Presentation-only services (localization lookup, settings) may be static; simulation code never is. | The "no singletons" rule exists so arenas can run side by side; UI language is per process anyway. |

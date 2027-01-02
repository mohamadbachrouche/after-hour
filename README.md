# After Hour

[![Checks](https://github.com/mohamadbachrouche/after-hour/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/mohamadbachrouche/after-hour/actions/workflows/checks.yml)

A top-down vampire survival game set in a club, built in **Unity 6** from Philipp's web game (`reference/After_Hour.html`, Phaser).
HTW Berlin · Unternehmenssoftware group project.

The vampires and the AI partner are played by neural networks that we trained ourselves. They currently **match our hand-written scripts and do not
beat them** ([details](#how-good-are-the-neural-networks)).

**The game looks, sounds and feels like Philipp's original**: his pixel art (640×360 canvas, scaled up without smoothing), his
HTML-style menus and HUD (Cascadia Mono), his music (four tracks, one per tempo) and his sound effects. On top of that it has the
new features: AI partner, elite vampires with traits, wave events, a 40-wave run with a boss ("Count 909") every 10 waves, English and German,
and your own songs as music. The **Classic** rules preset (plays like the original) lives on branch `classic-rules` (tag `classic-final`).

| Early wave | Late wave (33) |
|---|---|
| ![Early wave](docs/shots/original/en_hud_early_wave3.png) | ![Late wave](docs/shots/original/en_late_wave33.png) |

| Elites and traits | Intermission with next-wave chips |
|---|---|
| ![Elites](docs/shots/original/en_elites_traits.png) | ![Intermission](docs/shots/original/en_intermission_chips.png) |

The full report with side-by-side comparisons against the web game is in **[docs/REPORT.pdf](docs/REPORT.pdf)** (source: [docs/REPORT.md](docs/REPORT.md)).

> **The earlier 3D "Brawl Stars" version** (toon-shaded characters, Neon / Bunker club styles, generated techno) lives on the branch
> `3d-brawl-stars` (tag `3d-final`). See section 7 of the report for how to run it. `main` only contains the Original look.

## How good are the neural networks?

**They currently match our hand-written scripts and do not beat them.** The vampires and the AI partner are played by small neural networks
that we trained ourselves. They learned by copying the scripts, and the extra training by trial and error afterwards brought no measurable
improvement. Our test games, with a bot as the player:

| | Scripts | Neural networks |
|---|---|---|
| Player dies (both roles swapped together) | 41 % | 41 % |
| Player dies when only the vampires are neural | 41 % | 38 %, so the neural vampires are slightly weaker |
| Partner kills per game (only the partner neural) | 31.5 | 25.3, about a fifth fewer |

The boss is always scripted. The networks are on by default; in Settings you can switch each role back to its script. We have not tested with
real players yet.

**Our next goal is a balanced game**, neither too easy nor too hard, that is more entertaining than with the scripts. A first vampire network
with a difficulty setting comes closer to that in our simulator, but it is not in the game yet. Method, results and mistakes:
[docs/ML_RESULTS.md](docs/ML_RESULTS.md). Open work: [docs/ML_TODO.md](docs/ML_TODO.md).

## Just want to play?

**[Play in the browser](https://mohamadbachrouche.github.io/after-hour/)**: nothing to install or download. Use a desktop browser and click once so the music starts.

Prefer a download? You don't need Unity or a clone of this repo. Get a ready-made build from the **[latest release](https://github.com/mohamadbachrouche/after-hour/releases/latest)** (under *Assets*). No GitHub account needed.

- **Mac:** `AfterHour-mac-universal.zip` (57 MB). Unzip it, then right-click the app, choose **Open** and confirm **Open** (first start only; the app is unsigned).
- **Windows:** `AfterHour-windows.zip` (45 MB, 64-bit). **Not tested on a real Windows PC yet**, so please tell us if it works. Unzip the whole folder and start `AfterHour.exe`. If SmartScreen warns, choose **More info**, then **Run anyway**.
- **Any browser, offline:** `AfterHour-webgl.zip` (33 MB). Unzip it, open a terminal in the unzipped `WebGL` folder (the one with `index.html`; Python must be installed), run `python3 -m http.server 8000` (Windows: `py -m http.server 8000`), open <http://localhost:8000> and click once so the music starts. (Own songs are not available in the browser build.)

Details and other options (itch.io hosting, building the Windows .exe): **[docs/PLAYING.md](docs/PLAYING.md)**.

## Set up the project (teammates)

The repo is **public**: anyone can clone it. To push, the owner has to invite you as a collaborator.

1. **Get push access** (only if you want to push). Accept the collaborator invite for `mohamadbachrouche/after-hour`.
2. **Install Git LFS, before cloning.** Images, audio and fonts are stored with Git LFS.
   ```bash
   brew install git-lfs   # Mac; on Windows Git LFS comes with Git for Windows
   git lfs install
   ```
3. **Clone.**
   ```bash
   git clone https://github.com/mohamadbachrouche/after-hour.git
   ```
   If you already cloned without LFS (no sound, pink/missing sprites), run `git lfs pull` in the folder.
4. **Install Unity 6000.0.66f1** via Unity Hub. Use exactly this version; another version will "upgrade" and change project files.
   Add the build modules you need (Mac / Windows / WebGL Build Support).
5. **Open it.** Unity Hub → **Add** → pick the cloned folder. The first import takes a few minutes.
6. **Play.** Open `Assets/_Project/Scenes/Game.unity` and press **Play**.
7. **Build (optional).** Menu **Tools → AfterHour → Build macOS Universal App / Build WebGL / Build Windows**.
   Output goes to `Builds/` (not in git); `tools/package.sh` zips it into `Builds/dist/` for sharing.

Not shared between devices (on purpose): your language, tempo, volumes, best score and saved run.
The game starts in German on a German system and in English everywhere else, on Normal (140 BPM). Everyone picks their own on the title screen or in **Settings** (gear icon or Esc).

Do **not** commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/` or Mixamo files (see `.gitignore`).

## Run the tests

- **On GitHub:** every pull request is checked automatically (`.github/workflows/checks.yml`): the scripts on Linux, macOS and
  Windows, then compile + all Unity tests. Results are on the pull request under *Checks*. If *Unity tests* says "skipped",
  the secrets `UNITY_EMAIL` / `UNITY_PASSWORD` are missing or the pull request comes from a fork.
- **On your computer** (Mac, Linux, or Git Bash on Windows; close the Unity Editor first, Python 3 needed): `tools/compile.sh`,
  `tools/test.sh EditMode`, `tools/test.sh PlayMode`. Builds: `tools/build.sh mac-universal|windows|web`.
  Unity is found in the usual Unity Hub folder; if yours is elsewhere, set `AH_UNITY` to the Unity program.

## Controls

| Key | Action |
|---|---|
| W A S D | move |
| Mouse | aim |
| Left mouse (hold) | attack (pistols / katana) |
| Right mouse | Kick-Drum wave shot (with that item) |
| R / mouse wheel | swap pistols ↔ katana |
| Space | movement ability; in the intermission: next wave |
| Q | attack ability |
| E | open/close the bar (shop) in the intermission |
| F / G / H | partner: follow / hold / focus my target |
| Esc | pause (stats, items, settings) |
| M | music on/off |

## Documentation

| Document | What it answers |
|---|---|
| [docs/PLAYING.md](docs/PLAYING.md) | How do I play or build the game? |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | How is the code structured, and which decisions still apply? |
| [docs/ML_RESULTS.md](docs/ML_RESULTS.md) | How were the neural networks trained, and how well do they play? |
| [docs/ML_TODO.md](docs/ML_TODO.md) | What is still open? |
| [docs/REPORT.pdf](docs/REPORT.pdf) | Full report: web game and Unity side by side, tests, benchmark ([source](docs/REPORT.md)) |

Reference for specific tasks: [ml/README.md](ml/README.md) (training commands), [docs/ML_CONTRACT.md](docs/ML_CONTRACT.md) (network inputs, outputs and
rewards), [docs/ART_TODO_PHILIPP.md](docs/ART_TODO_PHILIPP.md) (sprites still to draw).

Older plans, logs and the original brief are in [docs/archive](docs/archive/README.md). They are kept as history and not updated.

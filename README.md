# After Hour

> **Archived 3D version (Neon/Bunker themes). Active development is on main with Philipp's original pixel-art look.**

A top-down vampire survival game set in a Berlin techno club, rebuilt in **Unity 6** from our original Phaser web game.
HTW Berlin · Unternehmenssoftware group project.

| Bunker style | Neon style |
|---|---|
| ![Bunker](docs/shots/report2/bunker_hud_early_wave3.png) | ![Neon](docs/shots/report2/neon_hud_early_wave3.png) |

40 waves, a boss every 10 waves, an AI partner, a shop between waves, two club styles (Neon / Bunker) with three techno tracks each, English and German.

## Just want to play?

You don't need Unity or this repo. Ask the team for a ready-made build:

- **Mac:** `AfterHour-mac-universal.zip`. Unzip it, then right-click the app, choose **Open** and confirm **Open** (first start only; the app is unsigned).
- **Windows / any browser:** `AfterHour-webgl.zip`. Unzip it, open a terminal in that folder, run `python3 -m http.server 8000` (Windows: `py -m http.server 8000`), open <http://localhost:8000> and click once so the music starts.

Details and other options (itch.io hosting, Windows .exe): **[docs/PLAYING.md](docs/PLAYING.md)**.

## Set up the project (teammates)

Follow these steps exactly and your copy will match everyone else's.

1. **Get access.** The repo is public, so anyone can clone it. To push changes, accept the collaborator invite (or fork and open a pull request).
2. **Install Git LFS, before cloning.** Models, audio and fonts are stored with Git LFS.
   ```bash
   brew install git-lfs   # Mac; on Windows Git LFS comes with Git for Windows
   git lfs install
   ```
3. **Clone.**
   ```bash
   git clone https://github.com/mohamadbachrouche/after-hour.git
   ```
   If you already cloned without LFS (no sound, coloured blocks instead of characters), run `git lfs pull` in the folder.
4. **Install Unity 6000.0.66f1** via Unity Hub. Use exactly this version; another version will "upgrade" and change project files.
   Add the build modules you need (Mac / Windows / WebGL Build Support).
5. **Open it.** Unity Hub → **Add** → pick the cloned folder. The first import takes a few minutes.
6. **Play.** Open `Assets/_Project/Scenes/Game.unity` and press **Play**.
7. **Build (optional).** Menu **Tools → AfterHour → Build macOS Universal App / Build WebGL / Build Windows**.
   Output goes to `Builds/` (not in git); `tools/package.sh` zips it into `Builds/dist/` for sharing.

Not shared between devices (on purpose): your language, club style, track, volume, difficulty, best score and saved run.
Everyone starts on English / Bunker / Normal and picks their own in **Settings**.

Do **not** commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/` or Mixamo files (see `.gitignore` and [docs/MIXAMO.md](docs/MIXAMO.md)).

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

- [docs/REPORT.pdf](docs/REPORT.pdf) – final report (both styles, music, tests, benchmarks, §12 playing on your own device)
- [docs/PLAYING.md](docs/PLAYING.md) – all ways to play or build
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) – how the code is structured
- [docs/SPEC.md](docs/SPEC.md) – the original brief

# Playing After Hour

Pick the way that fits your machine. All are free; none needs an account. Ready-made Mac, Windows and browser zips are in the
[latest release](https://github.com/mohamadbachrouche/after-hour/releases/latest).

## A. Mac app from a shared zip (easiest on a Mac)

1. Get `AfterHour-mac-universal.zip` from the latest release (works on Apple Silicon and Intel Macs).
   A zip named `AfterHour-mac.zip` / a `Builds/Mac` build is **Apple Silicon only**.
2. Double-click the zip, drag `AfterHour.app` to Applications (or anywhere).
3. The app is not signed, so macOS blocks the first start. Either right-click the app > **Open** > **Open**,
   or in Terminal: `xattr -dr com.apple.quarantine /path/to/AfterHour.app`, then open it normally.

## B. In the browser (WebGL; Windows, Mac, Linux, Chromebook)

Use a desktop Chrome, Edge, Firefox or Safari. Click once on the page so the music can start (browser rule).

**Locally:** unzip `AfterHour-webgl.zip`, then
```
cd WebGL               # the unzipped folder
python3 -m http.server 8000
```
and open <http://localhost:8000>. (Double-clicking `index.html` does not work: browsers block it.)
On Windows use `py -m http.server 8000`.

**Hosted:** upload the folder's contents to any static host. Easiest: **itch.io** (new project, kind "HTML", upload the zip,
tick "This file will be played in the browser"). This repo's own copy runs on GitHub Pages: <https://mohamadbachrouche.github.io/after-hour/> (branch `gh-pages`, which holds only the contents of `Builds/WebGL`; to update it, replace those files, without the `._*` files, and push).

Handy URL option: `?autoplay=1` (the bot plays by itself, good for demos).
Frame-rate test: `?autoplay=1&wave=29&bench=30` jumps to wave 29, measures 30 seconds and writes `[AfterHour] Benchmark {...}` to the
browser console (keep the tab visible; the hero cannot die during it).
Your settings and best score are stored in the browser. Own songs are not available in the browser build.

## C. Build it yourself

1. The GitHub repo is **public**: no invite needed to clone it (only to push).
2. Install Git LFS once: `brew install git-lfs` (Mac) / `git lfs install`. Then `git clone <repo-url>` (the images, audio and fonts are LFS files, so clone with LFS installed).
3. Install **Unity Hub** and Unity **6000.0.66f1** (modules: Mac / Windows / WebGL Build Support as needed).
4. Unity Hub > Add > open the cloned folder (first import takes a while).
5. Quick try: open `Assets/_Project/Scenes/Game.unity` and press **Play**.
6. Builds: menu **Tools > AfterHour >** `Build macOS App` (Apple Silicon), `Build macOS Universal App`, `Build WebGL`, `Build Windows`.
   Results land in `Builds/` (not in git). `tools/package.sh` (Mac only) zips the universal Mac app and the WebGL build into `Builds/dist/`; zip the Windows folder by hand.

## D. Windows .exe

Ready-made: `AfterHour-windows.zip` from the latest release (64-bit). It was built on a Mac and **not tested on a real Windows PC yet**.

To build it yourself, on Windows or on a Mac, install
**Windows Build Support (Mono)** in Unity Hub (Installs > gear > Add modules), then run **Tools > AfterHour > Build Windows**
(`BuildTools.BuildWindows`) to get `Builds/Windows/AfterHour.exe`. Without the module it stops with a clear error.
In batch mode: `tools/unity.sh buildwin -quit -buildTarget Win64 -executeMethod AfterHour.Editor.BuildTools.BuildWindows`.
Zip the whole `Builds/Windows` folder to share it (the .exe needs the files next to it). If Windows SmartScreen warns, choose
More info > Run anyway. If you just want to play, the browser build (B) is simpler.

## E. Neural nets: vampires, partner, recording your play

In the normal game (A-D) every vampire and the AI partner is played by a **neural net**. They match our scripts and do not beat them
([ML_RESULTS.md](ML_RESULTS.md)). Three settings (Settings / pause menu;
they apply from the next run):

| Setting | Default | What it does |
|---|---|---|
| AI vampires (trained) | on | off = the scripted vampires |
| AI partner (trained) | on | off = the scripted partner |
| Record my play | off | records your play for the ML team; choose who is playing: **Philipp / Mohamad / Khan** (one folder per person, never mixed) |

The boss is scripted. Recording does not change the controls: the game only watches what you do. Files (ML-Agents
demonstrations, one per session, a new episode per run): `~/Library/Application Support/de.htw.afterhour/demos/<player>/Play<date>.demo`.
Send that folder to Mohamad.

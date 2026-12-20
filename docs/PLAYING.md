# Playing After Hour

Pick the way that fits your machine. All three are free; none needs an account.

## A. Mac app from a shared zip (easiest on a Mac)

1. Get `AfterHour-mac-universal.zip` from whoever built it (works on Apple Silicon and Intel Macs).
   A zip named `AfterHour-mac.zip` / a `Builds/Mac` build is **Apple Silicon only**.
2. Double-click the zip, drag `AfterHour.app` to Applications (or anywhere).
3. The app is not signed, so macOS blocks the first start. Either right-click the app > **Open** > **Open**,
   or in Terminal: `xattr -dr com.apple.quarantine /path/to/AfterHour.app`, then open it normally.

## B. In the browser (WebGL; Windows, Mac, Linux, Chromebook)

Use a desktop Chrome, Edge, Firefox or Safari. Click once on the page so the music can start (browser rule).

**Locally:** unzip `AfterHour-webgl.zip`, then
```
cd Builds/WebGL        # the unzipped folder
python3 -m http.server 8000
```
and open <http://localhost:8000>. (Double-clicking `index.html` does not work: browsers block it.)
On Windows use `py -m http.server 8000`.

**Hosted:** upload the folder's contents to any static host. Easiest: **itch.io** (new project, kind "HTML", upload the zip,
tick "This file will be played in the browser"). GitHub Pages for this repo no longer applies (the repo is private again and Pages on private repos needs a paid plan): use itch.io, or a separate public repo that only contains the WebGL files.

Handy URL option: `?autoplay=1` (the bot plays by itself, good for demos).
Your settings and best score are stored in the browser. Own songs are not available in the browser build.

## C. Build it yourself

1. Get access to the **private** GitHub repo: it has no public access, so the owner must invite you as a collaborator first.
2. Install Git LFS once: `brew install git-lfs` (Mac) / `git lfs install`. Then `git clone <repo-url>` (the images, audio and fonts are LFS files, so clone with LFS installed).
3. Install **Unity Hub** and Unity **6000.0.66f1** (modules: Mac / Windows / WebGL Build Support as needed).
4. Unity Hub > Add > open the cloned folder (first import takes a while).
5. Quick try: open `Assets/_Project/Scenes/Game.unity` and press **Play**.
6. Builds: menu **Tools > AfterHour >** `Build macOS App` (Apple Silicon), `Build macOS Universal App`, `Build WebGL`, `Build Windows`.
   Results land in `Builds/` (not in git). `tools/package.sh` zips them into `Builds/dist/`.

## D. Windows .exe

Not possible from a Mac build. On a Windows PC (or a Mac whose Unity has the module) install
**Windows Build Support (Mono)** in Unity Hub (Installs > gear > Add modules), then run **Tools > AfterHour > Build Windows**
(`BuildTools.BuildWindows`) to get `Builds/Windows/AfterHour.exe`. Without the module it stops with a clear error.
Zip the whole `Builds/Windows` folder to share it (the .exe needs the files next to it). If Windows SmartScreen warns, choose
More info > Run anyway. If you just want to play, the browser build (B) is simpler.

## E. AI build (trained vampires / partner, recording your play)

`tools/ml/build_game_ai.sh` builds `Builds/MacAI/AfterHour AI.app`: the normal game plus three settings
(Settings / pause menu; they apply from the next run):

| Setting | What it does |
|---|---|
| AI vampires (trained) | the vampires are played by the trained team model (much harder, see `docs/ML_RESULTS.md`) |
| AI partner (trained) | the partner is played by the trained partner model |
| Record my play | records your play for the ML team; choose who is playing: **Philipp / Mohamad / Khan** (one folder per person, never mixed) |

Recording does not change the controls: the game only watches what you do. Files (ML-Agents demonstrations, one
per session, a new episode per run): `~/Library/Application Support/de.htw.afterhour/demos/<player>/Play<date>.demo`.
Send that folder to Mohamad. The normal build (A–D) does not have these settings.

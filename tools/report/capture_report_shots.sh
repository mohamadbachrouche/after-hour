#!/bin/bash
# Captures every screenshot the report references (docs/report_shotlist.md) for BOTH club styles from the built app
# and copies the chosen frames to docs/shots/report2/. Keeps the game window in front (macOS throttles background
# windows). Usage: tools/report/capture_report_shots.sh [only-step...]   steps: tours gameplay
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/docs/shots/report2"; RAW="${AH_SHOT_TMP:-$ROOT/Logs/report_raw}"
APP="$ROOT/Builds/Mac/AfterHour.app/Contents/MacOS/After Hour"
mkdir -p "$OUT" "$RAW"
STEPS="${*:-tours gameplay}"

# run <seconds> <rawdir> <args...> : runs the app in front, waits until it quits or the time is up
run() {
  local secs=$1 dir="$RAW/$2"; shift 2
  rm -rf "$dir"; mkdir -p "$dir"
  "$APP" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -afterhourShots "$dir" "$@" >/dev/null 2>&1 &
  local pid=$!
  for ((i=0; i<secs; i++)); do
    kill -0 $pid 2>/dev/null || break
    (( i % 3 == 0 )) && osascript -e "tell application \"System Events\" to set frontmost of (first process whose unix id is $pid) to true" >/dev/null 2>&1
    sleep 1
  done
  kill $pid 2>/dev/null; sleep 1; kill -9 $pid 2>/dev/null
  echo "  $2: $(ls "$dir" | wc -l | tr -d ' ') frames"
}
# tour frames are matched by name: their numbers differ between languages (the EN tour adds 01_title_de)
# pick <rawdir> <glob> <target> [first|last|mid|dark|busy]
pick() {
  local f
  f=$(uv run -q --with pillow python - "$RAW/$1" "$2" "${4:-last}" <<'PY'
import sys, glob, os, subprocess
d, pat, mode = sys.argv[1:4]
fs = sorted(glob.glob(os.path.join(d, pat)))
if not fs: sys.exit(0)
if mode == "first": print(fs[0]); sys.exit()
if mode == "last": print(fs[-1]); sys.exit()
if mode == "mid": print(fs[len(fs)//2]); sys.exit()
# dark / busy need pixel stats: use sips-free python (PIL via uv if available)
try:
    from PIL import Image, ImageStat
except ImportError:
    print(fs[len(fs)//2]); sys.exit()
def lum(p): return ImageStat.Stat(Image.open(p).convert("L").resize((192,108))).mean[0]
def var(p): return ImageStat.Stat(Image.open(p).convert("L").resize((192,108))).stddev[0]
print(min(fs, key=lum) if mode == "dark" else max(fs, key=var))
PY
)
  if [ -n "$f" ]; then cp "$f" "$OUT/$3"; echo "  -> $3 ($(basename "$f"))"; else echo "  !! missing frame for $3 ($1/$2)"; fi
}

if [[ " $STEPS " == *" tours "* ]]; then
  echo "UI tours"
  run 120 tour_neon   -afterhourTheme neon   -afterhourUiTour -afterhourLang en -afterhourTourWave 24
  run 120 tour_bunker -afterhourTheme bunker -afterhourUiTour -afterhourLang en -afterhourTourWave 24
  run 120 tour_de     -afterhourTheme bunker -afterhourUiTour -afterhourLang de -afterhourTourWave 24
  run 120 tour_en     -afterhourTheme bunker -afterhourUiTour -afterhourLang en -afterhourTourWave 24   # leaves English behind
  for th in neon bunker; do
    pick tour_$th "*_title.png" ${th}_title.png first; pick tour_$th "*_settings.png" ${th}_settings.png first
    pick tour_$th "*_hud_wave1.png" ${th}_hud_wave1.png first; pick tour_$th "*_levelup.png" ${th}_levelup.png first
    pick tour_$th "*_shop.png" ${th}_shop.png first; pick tour_$th "*_gameover.png" ${th}_gameover.png first
  done
  pick tour_bunker "*_intermission.png" bunker_intermission_modifiers.png first; pick tour_bunker "*_chest.png" bunker_chest.png first
  pick tour_bunker "*_pause.png" bunker_pause_stats.png first; pick tour_bunker "*_win.png" bunker_win.png first
  pick tour_de "*_title.png" bunker_title_de.png first; pick tour_de "*_settings.png" bunker_settings_de.png first; pick tour_de "*_shop.png" bunker_shop_de.png first
fi

if [[ " $STEPS " == *" gameplay "* ]]; then
  echo "Gameplay"
  for th in neon bunker; do
    run 30 g_${th}_w3   -afterhourTheme $th -afterhourAutoplay -afterhourGod -afterhourStartWave 3  -afterhourShotEvery 4
    run 40 g_${th}_w33  -afterhourTheme $th -afterhourAutoplay -afterhourGod -afterhourStartWave 33 -afterhourShotEvery 4
    run 40 g_${th}_w27  -afterhourTheme $th -afterhourAutoplay -afterhourGod -afterhourStartWave 27 -afterhourShotEvery 1
    run 22 g_${th}_show -afterhourTheme $th -afterhourAutoplay -afterhourShowcase -afterhourShotEvery 3
    run 40 g_${th}_boss -afterhourTheme $th -afterhourAutoplay -afterhourGod -afterhourStartWave 10 -afterhourShotEvery 3
    pick g_${th}_w3   "*_w03_Playing.png" ${th}_hud_early_wave3.png mid
    pick g_${th}_w33  "*_w33_Playing.png" ${th}_hud_late_wave33.png busy
    pick g_${th}_w27  "*_w27_Playing.png" ${th}_blackout_wave27.png dark
    pick g_${th}_show "*.png"             ${th}_vampire_types.png mid
    pick g_${th}_boss "*_w10_Playing.png" ${th}_boss_bvici.png mid
  done
fi
defaults delete de.htw.afterhour afterhour.theme 2>/dev/null
ls "$OUT" | wc -l | xargs echo "report2 images:"

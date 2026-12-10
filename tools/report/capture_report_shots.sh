#!/bin/bash
# Captures the screenshots docs/REPORT.md uses (Original look, 1920x1080, windowed) from the built app and copies the
# chosen frames to docs/shots/original/. Keeps the game window in front (macOS throttles background windows).
# Usage: AH_PROJECT=<checkout that has Builds/Mac> tools/report/capture_report_shots.sh [step...]   steps: tours gameplay
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
BUILD_ROOT="${AH_PROJECT:-$ROOT}"
OUT="$ROOT/docs/shots/original"; RAW="${AH_SHOT_TMP:-$ROOT/Logs/report_raw}"
APP="$BUILD_ROOT/Builds/Mac/AfterHour.app/Contents/MacOS/After Hour"
DOM=de.htw.afterhour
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
  echo "  $dir: $(ls "$dir" | wc -l | tr -d ' ') frames"
}
# pick <rawdir> <glob> <target> [first|last|mid|dark|busy]  (tour frames are matched by name)
pick() {
  local f
  f=$(uv run -q --with pillow python - "$RAW/$1" "$2" "${4:-first}" <<'PY'
import sys, glob, os
from PIL import Image, ImageStat
d, pat, mode = sys.argv[1:4]
fs = sorted(glob.glob(os.path.join(d, pat)))
if not fs: sys.exit(0)
if mode == "first": print(fs[0]); sys.exit()
if mode == "last": print(fs[-1]); sys.exit()
if mode == "mid": print(fs[len(fs)//2]); sys.exit()
def g(p): return Image.open(p).convert("L").resize((192,108))
print(min(fs, key=lambda p: ImageStat.Stat(g(p)).mean[0]) if mode == "dark" else max(fs, key=lambda p: ImageStat.Stat(g(p)).stddev[0]))
PY
)
  if [ -n "$f" ]; then cp "$f" "$OUT/$3"; echo "  -> $3 ($(basename "$f"))"; else echo "  !! missing frame for $3 ($1/$2)"; fi
}
# the app's saved settings: language en, no stored bpm / run / original tempo / preset (volumes are kept)
reset_prefs() {
  defaults write $DOM afterhour.lang en
  for k in afterhour.bpm afterhour.run afterhour.orig afterhour.preset; do defaults delete $DOM $k 2>/dev/null; done
}
reset_prefs

if [[ " $STEPS " == *" tours "* ]]; then
  echo "UI tours (After Hour preset, tour wave 24 -> the intermission shows the modifiers of wave 25)"
  run 120 tour_de -afterhourUiTour -afterhourLang de -afterhourTourWave 24
  run 120 tour_en -afterhourUiTour -afterhourLang en -afterhourTourWave 24
  for l in de en; do
    pick tour_$l "*_start.png" ${l}_title.png; pick tour_$l "*_settings.png" ${l}_settings.png
    pick tour_$l "*_wave1.png" ${l}_hud_wave1.png; pick tour_$l "*_pause.png" ${l}_pause.png
    pick tour_$l "*_levelup.png" ${l}_levelup.png; pick tour_$l "*_intermission.png" ${l}_intermission_chips.png
    pick tour_$l "*_shop.png" ${l}_shop.png; pick tour_$l "*_chest.png" ${l}_chest.png
    pick tour_$l "*_boss.png" ${l}_boss.png; pick tour_$l "*_gameover.png" ${l}_gameover.png; pick tour_$l "*_win.png" ${l}_win.png
  done
fi

if [[ " $STEPS " == *" gameplay "* ]]; then
  echo "Gameplay"
  for l in en de; do
    reset_prefs; defaults write $DOM afterhour.lang $l
    run 30 g_${l}_w3   -afterhourAutoplay -afterhourGod -afterhourLang $l -afterhourStartWave 3  -afterhourShotEvery 4
    run 40 g_${l}_w33  -afterhourAutoplay -afterhourGod -afterhourLang $l -afterhourStartWave 33 -afterhourShotEvery 4
    run 50 g_${l}_w7   -afterhourAutoplay -afterhourGod -afterhourLang $l -afterhourStartWave 7  -afterhourShotEvery 1
    run 40 g_${l}_w23  -afterhourAutoplay -afterhourGod -afterhourLang $l -afterhourStartWave 23 -afterhourShotEvery 2
    run 40 g_${l}_w16  -afterhourAutoplay -afterhourGod -afterhourLang $l -afterhourStartWave 16 -afterhourShotEvery 2
    run 22 g_${l}_show -afterhourAutoplay -afterhourShowcase -afterhourLang $l -afterhourShotEvery 3
    run 40 g_${l}_boss -afterhourAutoplay -afterhourGod -afterhourLang $l -afterhourStartWave 10 -afterhourShotEvery 3
    pick g_${l}_w3 "*_w03_Playing.png" ${l}_hud_early_wave3.png mid
    pick g_${l}_w33 "*_w33_Playing.png" ${l}_late_wave33.png busy
    pick g_${l}_w7 "*_w07_Playing.png" ${l}_blackout_wave7.png dark
    pick g_${l}_w23 "*_w23_Playing.png" ${l}_rush_wave23.png busy
    pick g_${l}_w16 "*_w16_Playing.png" ${l}_tank_wave16.png busy
    pick g_${l}_show "*.png" ${l}_elites_traits.png mid
    pick g_${l}_boss "*_w10_Playing.png" ${l}_boss_count909.png mid
  done
fi
reset_prefs
ls "$OUT" | wc -l | xargs echo "original images:"

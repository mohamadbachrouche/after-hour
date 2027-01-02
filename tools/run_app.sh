#!/bin/bash
# Runs the built game (Mac app, or AfterHour.exe in Git Bash on Windows) for at most N seconds, then stops it (by PID).
# Usage: tools/run_app.sh <seconds> [game args...]   e.g. tools/run_app.sh 45 -afterhourAutoplay -afterhourShots /tmp/shots
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
SECS=$1; shift
APP="$ROOT/Builds/Mac/AfterHour.app/Contents/MacOS/After Hour"
case "$(uname -s)" in MINGW*|MSYS*) APP="$ROOT/Builds/Windows/AfterHour.exe" ;; esac
[ -x "$APP" ] || { echo "Game not built: $APP (run tools/build.sh first)"; exit 1; }
"$APP" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 "$@" >/dev/null 2>&1 &
PID=$!
for ((i=0; i<SECS; i++)); do kill -0 $PID 2>/dev/null || break; sleep 1; done
kill $PID 2>/dev/null; sleep 1; kill -9 $PID 2>/dev/null
echo "app finished after ${i}s"

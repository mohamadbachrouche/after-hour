#!/bin/bash
# Runs Unity in batch mode on this project. Usage: tools/unity.sh <logname> [extra args...]
# AH_GFX=1 → run with a graphics device. If the Editor has the project open, set AH_PROJECT to an APFS copy.
U=/Applications/Unity/Hub/Editor/6000.0.66f1/Unity.app/Contents/MacOS/Unity
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
LOGDIR="$ROOT/Logs/batch"; mkdir -p "$LOGDIR"
NAME="$1"; shift
# limit concurrent Unity instances (parallel workers) to 3 via atomic mkdir slots
SLOT=""
while [ -z "$SLOT" ]; do
  for i in 1 2 3; do
    if mkdir /tmp/afterhour_unity_slot$i 2>/dev/null; then SLOT=/tmp/afterhour_unity_slot$i; echo $$ > $SLOT/pid; break; fi
    # stale slot (owner died)?
    P=$(cat /tmp/afterhour_unity_slot$i/pid 2>/dev/null); if [ -n "$P" ] && ! kill -0 $P 2>/dev/null; then rm -rf /tmp/afterhour_unity_slot$i; fi
  done
  [ -z "$SLOT" ] && sleep 5
done
trap 'rm -rf "$SLOT"' EXIT
# AH_GFX=1 keeps a graphics device (needed for render tools such as the character sheet)
NOGFX=-nographics; [ "$AH_GFX" = "1" ] && NOGFX=""
"$U" -batchmode $NOGFX -projectPath "$ROOT" -burst-disable-compilation -logFile "$LOGDIR/$NAME.log" "$@"
CODE=$?
echo "unity exit=$CODE log=$LOGDIR/$NAME.log"
exit $CODE

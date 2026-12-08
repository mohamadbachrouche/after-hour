#!/bin/bash
# Runs Unity in batch mode on this project. Usage: tools/unity.sh <logname> [extra args...]
# If the Editor has the project open, set AH_PROJECT to an APFS copy.
U=/Applications/Unity/Hub/Editor/6000.0.66f1/Unity.app/Contents/MacOS/Unity
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
LOGDIR="$ROOT/Logs/batch"; mkdir -p "$LOGDIR"
NAME="$1"; shift
"$U" -batchmode -nographics -projectPath "$ROOT" -burst-disable-compilation -logFile "$LOGDIR/$NAME.log" "$@"
CODE=$?
echo "unity exit=$CODE log=$LOGDIR/$NAME.log"
exit $CODE

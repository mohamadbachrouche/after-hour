#!/bin/bash
# Records demonstrations (.demo) of a SCRIPTED brain for behaviour cloning: runs the training app without a
# trainer, the role's agents replay their scripted brain (heuristic) and DemonstrationRecorder writes one file per
# arena into ml/demos/<role>/ (git-ignored). 8 arenas at 20x speed.
#   tools/ml/record_demos.sh partner [seconds, default 600]
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ROLE="${1:-partner}"; SECS="${2:-600}"
APP="$ROOT/Builds/Training/AfterHourTraining.app/Contents/MacOS"; BIN="$(ls "$APP"/* | head -1)"
OUT="$ROOT/ml/demos/$ROLE"; mkdir -p "$OUT"
echo "Recording scripted $ROLE for $SECS s into $OUT ..."
timeout $((SECS + 120)) "$BIN" -batchmode -nographics -logFile "$OUT/record.log" -afterhourTrain "$ROLE" \
  -afterhourRecordDemos "$OUT" -afterhourQuitAfter "$SECS" -afterhourLogEpisodes -afterhourTimeScale 20 -afterhourStartWaves "${AH_START_WAVES:-1-30}"
ls -la "$OUT"/*.demo 2>/dev/null | awk '{s+=$5} END {print NR " demo files, " int(s/1048576) " MB"}'

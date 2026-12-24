#!/bin/bash
# Records demonstrations (.demo) of a SCRIPTED brain for behaviour cloning: runs the training app without a
# trainer, the role's agents replay their scripted brain (heuristic) and DemonstrationRecorder writes one file per
# arena into ml/demos/<role>/ (git-ignored). 8 arenas at 20x speed.
#   tools/ml/record_demos.sh partner|vampire [seconds, default 600]
# Env: AH_START_WAVES (default 1-30), AH_DEMO_DIR (default ml/demos/<role>), AH_ORDERS=1 (the bot gives random F/G/H orders).
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ROLE="${1:-partner}"; SECS="${2:-600}"
APP="$ROOT/Builds/Training/AfterHourTraining.app/Contents/MacOS"; BIN="$(ls "$APP"/* | head -1)"
OUT="${AH_DEMO_DIR:-$ROOT/ml/demos/$ROLE}"; mkdir -p "$OUT"
EXTRA=(); [ "$AH_ORDERS" = 1 ] && EXTRA+=(-afterhourOrders)
echo "Recording scripted $ROLE for $SECS s into $OUT ..."
timeout $((SECS + 120)) "$BIN" -batchmode -nographics -logFile "$OUT/record.log" -afterhourTrain "$ROLE" \
  -afterhourRecordDemos "$OUT" -afterhourQuitAfter "$SECS" -afterhourLogEpisodes -afterhourTimeScale 20 -afterhourStartWaves "${AH_START_WAVES:-1-30}" "${EXTRA[@]}"
# agents that never took a decision leave a header-only file, which the trainer cannot read
find "$OUT" -name '*.demo' -size -100c -delete
find "$OUT" -name '*.demo' -exec ls -la {} + | awk '{s+=$5} END {print NR " demo files, " int(s/1048576) " MB"}'

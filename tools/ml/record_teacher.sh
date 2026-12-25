#!/bin/bash
# Records imitation samples (TeacherLog.cs) for tools/ml/clone.py: what the network would see and what the scripted brain does.
#   tools/ml/record_teacher.sh partner|vampire <folder> [seconds, default 90] [--network]
# --network: the network in the training app plays while the script is asked what it would have done (DAgger).
# Three copies with different seeds (AH_SEED_BASE, default 100), 8 arenas each at 20x. The partner gets random F/G/H orders.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ROLE="$1"; OUT="$2"; SECS="${3:-90}"
[ "$ROLE" = partner ] || [ "$ROLE" = vampire ] && [ -n "$OUT" ] || { echo "usage: tools/ml/record_teacher.sh partner|vampire <folder> [seconds] [--network]"; exit 1; }
BIN="$(ls "${AH_APP:-$ROOT/Builds/Training/AfterHourTraining.app}/Contents/MacOS/"* | head -1)"
mkdir -p "$OUT"; OUT="$(cd "$OUT" && pwd)"
MODE=(-afterhourTrain "$ROLE"); [ "$4" = --network ] && MODE=(-afterhourInfer "$ROLE" -afterhourDeterministic)
[ "$ROLE" = partner ] && MODE+=(-afterhourOrders)
for i in 1 2 3; do
  "$BIN" -batchmode -nographics -logFile "$OUT/record$i.log" "${MODE[@]}" -afterhourTeacherLog "$OUT" -afterhourQuitAfter "$SECS" -afterhourTimeScale 20 \
    -afterhourMaxVampireAgents 200 -afterhourStartWaves "${AH_START_WAVES:-1-30}" -afterhourSeed $((${AH_SEED_BASE:-100} + i)) >/dev/null 2>&1 &
done
wait
du -sh "$OUT"

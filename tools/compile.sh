#!/bin/bash
# Compiles the project; prints our errors/warnings (Assets/_Project only). Exit 1 on any, or when Unity did not run.
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
"$(dirname "$0")/unity.sh" compile -quit >/dev/null; CODE=$?
LOG="$ROOT/Logs/batch/compile.log"
[ -f "$LOG" ] || { echo "COMPILE: FAIL (Unity did not run)"; exit 1; }
OURS=$(grep -E "Assets[/\\]_Project.*(error|warning) CS" "$LOG" | sort -u)
ERR=$(grep -E "error CS|Scripts have compiler errors|executeMethod.*failed" "$LOG" | sort -u | head -40)
if [ -n "$OURS" ] || [ -n "$ERR" ]; then echo "$OURS"; echo "$ERR"; echo "COMPILE: FAIL"; exit 1; fi
# no compiler message but Unity failed: no licence, project already open, crash...
if [ $CODE -ne 0 ]; then tail -20 "$LOG"; echo "COMPILE: FAIL (Unity exit code $CODE, log: $LOG)"; exit 1; fi
echo "COMPILE: OK"

#!/bin/bash
# Compiles the project; prints our errors/warnings (Assets/_Project only). Exit 1 on any.
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
"$ROOT/tools/unity.sh" compile -quit >/dev/null
LOG="$ROOT/Logs/batch/compile.log"
OURS=$(grep -E "Assets/_Project.*(error|warning) CS" "$LOG" | sort -u)
ERR=$(grep -E "error CS|Scripts have compiler errors|executeMethod.*failed" "$LOG" | sort -u | head -40)
if [ -n "$OURS" ] || [ -n "$ERR" ]; then echo "$OURS"; echo "$ERR"; echo "COMPILE: FAIL"; exit 1; fi
echo "COMPILE: OK"

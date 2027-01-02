#!/bin/bash
# Runs tests. Usage: tools/test.sh EditMode|PlayMode [filter]
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
HERE="$(cd "$(dirname "$0")" && pwd)"
. "$HERE/python.sh"
command -v cygpath >/dev/null && ROOT="$(cygpath -m "$ROOT")"   # Windows: Unity needs C:/... paths
P=${1:-EditMode}; mkdir -p "$ROOT/TestResults"
XML="${ROOT:?}/TestResults/${P:?}.xml"
rm -f "${XML:?}"   # never report a stale result when the compile fails
ARGS=(-runTests -testPlatform "$P" -testResults "$XML")
[ -n "$2" ] && ARGS+=(-testFilter "$2")
"$HERE/unity.sh" "test-$P" "${ARGS[@]}"
"$PYTHON" "$HERE/py/test_summary.py" "$XML"

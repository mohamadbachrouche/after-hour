#!/bin/bash
# Runs tests. Usage: tools/test.sh EditMode|PlayMode [filter]
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"
P=${1:-EditMode}; mkdir -p "$ROOT/TestResults"
rm -f "$ROOT/TestResults/$P.xml"   # never report a stale result when the compile fails
ARGS=(-runTests -testPlatform $P -testResults "$ROOT/TestResults/$P.xml")
[ -n "$2" ] && ARGS+=(-testFilter "$2")
"$ROOT/tools/unity.sh" test-$P "${ARGS[@]}"
python3 - "$ROOT/TestResults/$P.xml" <<'PY'
import sys,xml.etree.ElementTree as ET
try: r=ET.parse(sys.argv[1]).getroot()
except Exception as e: print("NO RESULTS",e); sys.exit(1)
print(f"{r.get('result')} total={r.get('total')} passed={r.get('passed')} failed={r.get('failed')} skipped={r.get('skipped')}")
for tc in r.iter('test-case'):
    if tc.get('result')=='Failed':
        m=tc.find('failure/message'); print(" FAIL",tc.get('fullname'),"::",(m.text or '').strip()[:300])
sys.exit(0 if r.get('failed')=='0' else 1)
PY

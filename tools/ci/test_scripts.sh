#!/bin/bash
# Tests tools/*.sh without Unity: a small fake Unity writes the log and the results a real run would write.
# Runs on GitHub on Linux, macOS and Windows. Usage: tools/ci/test_scripts.sh
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"; cd "$ROOT" || exit 1
TMP="$(mktemp -d)"; trap 'rm -rf "${TMP:?}"' EXIT
mkdir -p "$TMP/project/ProjectSettings"; cp ProjectSettings/ProjectVersion.txt "$TMP/project/ProjectSettings/"
cat > "$TMP/unity" <<'FAKE'
#!/bin/bash
# FAKE_LOG: text for the log, FAKE_FAILED: number of failed tests (empty = no result file), FAKE_EXIT: exit code
while [ $# -gt 0 ]; do case "$1" in -logFile) LOG="$2" ;; -testResults) XML="$2" ;; -executeMethod) echo "method=$2" ;; -testPlatform) echo "platform=$2" ;; esac; shift; done
echo "$FAKE_LOG" > "$LOG"
[ -n "$XML" ] && [ -n "$FAKE_FAILED" ] && echo "<test-run result='x' total='3' passed='$((3 - FAKE_FAILED))' failed='$FAKE_FAILED' skipped='0'/>" > "$XML"
exit "${FAKE_EXIT:-0}"
FAKE
chmod +x "$TMP/unity"
export AH_PROJECT="$TMP/project" AH_UNITY="$TMP/unity"
BAD=0
# check <name> <expected exit code: 0 or 1> <expected text> <command...>
check() {
  local name="$1" want="$2" text="$3" out code; shift 3
  out="$("$@" 2>&1)"; code=$?; [ $code -ne 0 ] && code=1
  if [ $code = "$want" ] && [[ "$out" == *"$text"* ]]; then echo "ok    $name"
  else echo "FAIL  $name (exit $code, expected $want and \"$text\")"; echo "$out"; BAD=1; fi
}
check "compile: clean"              0 "COMPILE: OK"   env FAKE_LOG=fine tools/compile.sh
check "compile: our warning fails"  1 "COMPILE: FAIL" env FAKE_LOG="Assets/_Project/A.cs(1,1): warning CS0168: x" tools/compile.sh
check "compile: Unity error fails"  1 "exit code 1"   env FAKE_LOG="No valid licence" FAKE_EXIT=1 tools/compile.sh
# a version nobody has installed, so this also works on a computer with Unity
echo "m_EditorVersion: 0.0.0f0" > "$TMP/project/ProjectSettings/ProjectVersion.txt"
check "compile: no Unity fails"     1 "did not run"   env AH_UNITY="" tools/compile.sh
check "wrong AH_UNITY is reported"  1 "not a program" env AH_UNITY="$TMP/nothing" tools/build.sh web
check "tests: all pass"             0 "failed=0"      env FAKE_FAILED=0 tools/test.sh EditMode
check "tests: platform is passed on" 0 "platform=PlayMode" env FAKE_FAILED=0 tools/test.sh PlayMode
check "tests: one fails"            1 "failed=1"      env FAKE_FAILED=1 tools/test.sh PlayMode
check "tests: old result is not reused" 1 "NO RESULTS" env FAKE_EXIT=1 tools/test.sh EditMode
check "tests: zero passed fails"    1 "passed=0"      env FAKE_FAILED=3 tools/test.sh EditMode
check "build: windows"              0 "method=AfterHour.Editor.BuildTools.BuildWindows" tools/build.sh windows
check "build: unknown target"       1 "usage"         tools/build.sh nothing
exit $BAD

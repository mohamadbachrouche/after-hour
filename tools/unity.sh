#!/bin/bash
# Runs Unity in batch mode on this project. Usage: tools/unity.sh <logname> [extra args...]
# Works on macOS, Linux and Windows (Git Bash). Unity is looked up in the usual Unity Hub folders, in the version from
# ProjectSettings/ProjectVersion.txt; installed somewhere else → AH_UNITY=<path of the Unity program>.
# AH_GFX=1 → run with a graphics device. If the Editor has the project open, set AH_PROJECT to a copy of the project.
ROOT="${AH_PROJECT:-$(cd "$(dirname "$0")/.." && pwd)}"

find_unity() {
  local v p; v="$(sed -n 's/^m_EditorVersion: *//p' "$ROOT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
  for p in "/Applications/Unity/Hub/Editor/$v/Unity.app/Contents/MacOS/Unity" \
           "$HOME/Unity/Hub/Editor/$v/Editor/Unity" "/opt/unity/Editor/Unity" \
           "/c/Program Files/Unity/Hub/Editor/$v/Editor/Unity.exe"; do
    [ -x "$p" ] && { echo "$p"; return; }
  done
  echo "Unity $v not found. Install it with Unity Hub, or set AH_UNITY to the path of the Unity program." >&2
  return 1
}
NAME="$1"; shift
LOG="${ROOT:?}/Logs/batch/${NAME:?}.log"; mkdir -p "$ROOT/Logs/batch"
rm -f "${LOG:?}"   # never leave an old log behind when Unity does not start
U="${AH_UNITY:-$(find_unity)}"
[ -n "$U" ] || exit 127
[ -x "$U" ] || { echo "AH_UNITY is not a program: $U" >&2; exit 127; }
# Windows: Unity needs C:/... paths, Git Bash uses /c/...
command -v cygpath >/dev/null && { ROOT="$(cygpath -m "$ROOT")"; LOG="$(cygpath -m "$LOG")"; }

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
trap 'rm -rf "${SLOT:?}"' EXIT
# AH_GFX=1 keeps a graphics device (needed for render tools such as the character sheet)
NOGFX=-nographics; [ "$AH_GFX" = "1" ] && NOGFX=""
"$U" -batchmode $NOGFX -projectPath "$ROOT" -burst-disable-compilation -logFile "$LOG" "$@"
CODE=$?
echo "unity exit=$CODE log=$LOG"
exit $CODE

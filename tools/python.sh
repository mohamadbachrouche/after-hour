# shellcheck shell=bash
# Sourced by the other scripts: sets PYTHON to a working Python 3 (on Windows "python3" can be a stub that only opens the Store).
PYTHON=""
for c in python3 python py; do "$c" -c 'import sys; sys.exit(sys.version_info[0] != 3)' >/dev/null 2>&1 && { PYTHON="$c"; break; }; done
[ -n "$PYTHON" ] || { echo "Python 3 not found: install it from https://www.python.org/downloads/" >&2; exit 1; }

#!/usr/bin/env bash
# Runs the EditMode tests of the game rules without Unity (a small shim replaces the Unity types). Needs the .NET 8 SDK.
# Art, audio, UI and scene tests need the real Unity: tools/test.sh.
set -euo pipefail
cd "$(dirname "$0")/tests"
exec dotnet test --nologo -v quiet "$@"

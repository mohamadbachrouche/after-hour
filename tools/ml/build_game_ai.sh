#!/bin/bash
# Builds the GAME with the AFTERHOUR_ML define ("AI build"): the settings menu gets "AI vampires (trained)",
# "AI partner (trained)" and "Record my play" (profile Philipp / Mohamad / Khan). The trained models in
# Assets/_Project/ML/Models are built in. Built in the ML project copy (~/.afterhour-ml/project), so this repo and
# the normal build stay define-free. Output: Builds/MacAI/AfterHour AI.app (git-ignored).
# Recordings: ~/Library/Application Support/<company>/<product>/demos/<profile>/*.demo (ML-Agents demonstrations).
set -e
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ML_HOME="${AH_ML_HOME:-$HOME/.afterhour-ml}"
P="$ML_HOME/project"
mkdir -p "$P"
[ -d "$P/Library" ] || cp -Rc "$ROOT/Library" "$P/"
rsync -a --delete "$ROOT/Assets" "$ROOT/Packages" "$ROOT/ProjectSettings" "$P/"
AH_PROJECT="$P" "$ROOT/tools/unity.sh" ml-define -quit -executeMethod AfterHour.Editor.TrainingSceneBuilder.EnableMlDefine
AH_PROJECT="$P" "$ROOT/tools/unity.sh" ml-models -quit -executeMethod AfterHour.ML.Editor.MLModelsMenu.AssignModels
AH_PROJECT="$P" "$ROOT/tools/unity.sh" ml-game -quit -executeMethod AfterHour.Editor.BuildTools.BuildMac
mkdir -p "$ROOT/Builds/MacAI"; rm -rf "$ROOT/Builds/MacAI/AfterHour AI.app"
cp -R "$P/Builds/Mac/AfterHour.app" "$ROOT/Builds/MacAI/AfterHour AI.app"
echo "AI build: $ROOT/Builds/MacAI/AfterHour AI.app"

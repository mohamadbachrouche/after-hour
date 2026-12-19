#!/bin/bash
# Builds the standalone training app (Training.unity, 8 arenas, no graphics needed) with the AFTERHOUR_ML define.
# The define is only switched on in a copy of the project (default ~/.afterhour-ml/project), so this repo and the
# normal game stay define-free and keep playing with the scripted brains.
# Output: Builds/Training/AfterHourTraining.app (git-ignored). Usage: tools/ml/build_training.sh
set -e
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
ML_HOME="${AH_ML_HOME:-$HOME/.afterhour-ml}"
P="$ML_HOME/project"
mkdir -p "$P"
# Library: APFS clone the first time (fast, almost no disk), then Unity keeps it up to date in the copy
[ -d "$P/Library" ] || cp -Rc "$ROOT/Library" "$P/"
rsync -a --delete "$ROOT/Assets" "$ROOT/Packages" "$ROOT/ProjectSettings" "$P/"
AH_PROJECT="$P" "$ROOT/tools/unity.sh" ml-define -quit -executeMethod AfterHour.Editor.TrainingSceneBuilder.EnableMlDefine
# trained models in Assets/_Project/ML/Models -> MLModels asset (only in the copy; roles play them with -afterhourInfer)
AH_PROJECT="$P" "$ROOT/tools/unity.sh" ml-models -quit -executeMethod AfterHour.ML.Editor.MLModelsMenu.AssignModels
AH_PROJECT="$P" AH_TRAIN_OUT="$ROOT/Builds/Training/AfterHourTraining.app" \
  "$ROOT/tools/unity.sh" ml-build -quit -executeMethod AfterHour.Editor.TrainingSceneBuilder.BuildTrainingApp
echo "Training app: $ROOT/Builds/Training/AfterHourTraining.app"

#!/bin/bash
# One-time: creates the Python environment for ML-Agents OUTSIDE the repo (default ~/.afterhour-ml/venv).
# Versions tested on a MacBook Air M3 (2026-12-19), see ml/README.md for why each pin is needed.
# Usage: tools/ml/setup_env.sh        (needs uv: https://docs.astral.sh/uv/)
set -e
ML_HOME="${AH_ML_HOME:-$HOME/.afterhour-ml}"
VENV="$ML_HOME/venv"
command -v uv >/dev/null || { echo "uv not found: install it first (brew install uv)"; exit 1; }
mkdir -p "$ML_HOME"
[ -x "$VENV/bin/python" ] || uv venv --python 3.10 "$VENV"
OV="$ML_HOME/overrides.txt"
echo "grpcio==1.62.2" > "$OV"   # mlagents pins grpcio 1.48.2, which has no arm64 wheel and does not build
VIRTUAL_ENV="$VENV" uv pip install --override "$OV" \
  "mlagents==1.1.0" "torch==2.4.1" "setuptools<70" "protobuf==3.20.3" "onnx==1.15.0"
"$VENV/bin/mlagents-learn" --help >/dev/null && echo "OK: $VENV/bin/mlagents-learn"

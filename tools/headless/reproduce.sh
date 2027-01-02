#!/usr/bin/env bash
# Repeats the whole balance work from fixed seeds: build, rule tests, training of the vampire network, danger curves, final test.
#   tools/headless/reproduce.sh <out dir> [build|train|curves|test ...]      without a step: everything (about 3 hours on 4 cores)
# Needs the .NET 8 SDK and Python with numpy + jax (pip install numpy==2.6.0 "jax[cpu]==0.12.2"), PY= chooses another Python.
# Same machine type and versions: the same numbers again. Other processors can round differently, then only the averages agree.
set -euo pipefail
cd "$(dirname "$0")/../.."
OUT=${1:?usage: reproduce.sh <out dir> [step ...]}; shift; STEPS=${*:-build train curves test}; PY=${PY:-python3}; mkdir -p "$OUT"
NET=Assets/_Project/Resources/ML/AfterHourVampireTeam.bytes
want() { [[ " $STEPS " == *" $1 "* ]]; }

if want build; then
  dotnet build tools/headless -c Release -o tools/headless/out --nologo -v quiet
  tools/headless/test.sh
fi
if want train; then     # starts from the network that learned against the simple bot; fixed number of rounds and seeds
  AH_DANGER=0.9,1.2,2.5,7,8.5 "$PY" tools/headless/train.py vampire "$OUT/vampires" --player human --init tools/headless/networks/vampire_team.bytes \
    --arenas 64 --per-arena 90 --rounds 80 --gamma 0.97 --lr 8e-4 --batch 8192 | tee "$OUT/train.log"
  cp "$OUT/vampires/vampire.bytes" "$NET"
fi
if want curves; then    # danger -> deaths for both kinds of vampires, then into waves.json
  for v in script network; do
    "$PY" tools/headless/balance.py measure "$OUT/curve_$v.json" --vampires $v | tee "$OUT/curve_$v.log"
    "$PY" tools/headless/balance.py write "$OUT/curve_$v.json" --vampires $v
  done
fi
if want test; then      # new games that were used neither for training nor for the curves
  tools/headless/out/AfterHour.Headless human human 900001 400 "$OUT/test_script.csv"
  tools/headless/out/AfterHour.Headless human "human+team:$NET" 900001 400 "$OUT/test_network.csv"
  "$PY" tools/headless/balance.py check "$OUT/test_script.csv" "$OUT/test_network.csv" | tee "$OUT/test.txt"
fi

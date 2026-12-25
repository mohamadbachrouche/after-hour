#!/bin/bash
# Compares scripted and trained brains with the training app (no trainer needed). Only the role under test is swapped,
# everything else (the bot player too) stays exactly the same.
#   tools/ml/evaluate.sh [seconds per run, default 240]      (models must be in the app: build_training.sh)
# Setups: scripted, AI partner, AI vampires, both; plus "orders" (the bot gives random F/G/H orders): scripted and AI partner.
# Every setup runs with each seed of AH_SEEDS (default "1 2 3"), AH_JOBS runs at a time (default 4), start waves
# AH_START_WAVES (default 1-30). AH_POLICY_DIR: test other networks (export_policy.py --out <dir>) without a new build.
# AH_SETUPS picks setups, e.g. "scripted partner". Table: eval_summary.py.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="${AH_APP:-$ROOT/Builds/Training/AfterHourTraining.app}/Contents/MacOS"
BIN="$(ls "$APP"/* | head -1)"; [ -x "$BIN" ] || { echo "Training app missing: run tools/ml/build_training.sh"; exit 1; }
SECS="${1:-240}"; OUT="${AH_OUT:-$ROOT/ml/results/eval_$(date +%Y%m%d_%H%M)}"; mkdir -p "$OUT"
COMMON=(-batchmode -nographics -afterhourLogEpisodes -afterhourTimeScale 20 -afterhourMaxVampireAgents 200 -afterhourDeterministic
        -afterhourStartWaves "${AH_START_WAVES:-1-30}" -afterhourQuitAfter "$SECS")
args_of() { case "$1" in
  scripted) ;; partner) echo "-afterhourInfer partner" ;; vampires) echo "-afterhourInfer vampire" ;;
  both) echo "-afterhourInfer partner,vampire" ;; orders_scripted) echo "-afterhourOrders" ;;
  orders_partner) echo "-afterhourOrders -afterhourInfer partner" ;; *) echo "unknown setup $1" >&2 ;; esac; }
[ -n "$AH_POLICY_DIR" ] && COMMON+=(-afterhourPolicyDir "$AH_POLICY_DIR")
for seed in ${AH_SEEDS:-1 2 3}; do
  for s in ${AH_SETUPS:-scripted partner vampires both orders_scripted orders_partner}; do
    while [ "$(jobs -rp | wc -l)" -ge "${AH_JOBS:-4}" ]; do sleep 1; done
    # shellcheck disable=SC2046
    "$BIN" "${COMMON[@]}" -logFile "$OUT/$s.$seed.log" -afterhourSeed "$seed" $(args_of "$s") >/dev/null 2>&1 &
  done
done
wait
python3 "$ROOT/tools/ml/eval_summary.py" "$OUT" | tee "$OUT/summary.md"
echo "logs: $OUT"

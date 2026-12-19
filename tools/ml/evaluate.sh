#!/bin/bash
# Compares scripted vs trained brains with the training app (no trainer needed): 4 setups, each runs SECONDS
# of wall time at 20x speed in 8 arenas, start waves 8-30, and logs one line per episode. Prints a table:
# episodes, player deaths, player damage taken and partner kills per episode.
#   tools/ml/evaluate.sh [seconds per setup, default 240]      (models must be in the app: build_training.sh)
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
APP="${AH_APP:-$ROOT/Builds/Training/AfterHourTraining.app}/Contents/MacOS"
BIN="$(ls "$APP"/* | head -1)"
SECS="${1:-240}"; OUT="$ROOT/ml/results/eval_$(date +%Y%m%d_%H%M)"; mkdir -p "$OUT"
run() {  # name, extra args
  local name="$1"; shift
  echo "running $name ($SECS s)..."
  timeout "$SECS" "$BIN" -batchmode -nographics -logFile "$OUT/$name.log" -afterhourLogEpisodes \
    -afterhourTimeScale 20 -afterhourStartWaves "${AH_START_WAVES:-8-30}" "$@" >/dev/null 2>&1
}
run scripted
run partner_trained -afterhourInfer partner
run vampires_trained -afterhourInfer vampire
run both_trained -afterhourInfer partner,vampire
python3 - "$OUT" <<'PY' | tee "$OUT/summary.md"
import sys, re, glob, os
print("| Setup | Episodes | Player deaths | Player damage taken / episode | Partner kills / episode |")
print("|---|---|---|---|---|")
for name in ["scripted", "partner_trained", "vampires_trained", "both_trained"]:
    p = os.path.join(sys.argv[1], name + ".log")
    eps = [l for l in open(p, errors="ignore") if "[AfterHour] Episode" in l] if os.path.exists(p) else []
    n = len(eps)
    if n == 0: print(f"| {name} | 0 | - | - | - |"); continue
    g = lambda k: [float(re.search(k + r"=([\d.]+)", l).group(1)) for l in eps]
    deaths = sum("reason=PlayerDied" in l for l in eps)
    print(f"| {name} | {n} | {deaths} ({100*deaths/n:.0f} %) | {sum(g('playerDmgTaken'))/n:.1f} | {sum(g('partnerKills'))/n:.1f} |")
PY
echo "logs: $OUT"

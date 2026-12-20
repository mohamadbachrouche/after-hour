#!/bin/bash
# Balance probe for the attack slots: plays the SCRIPTED game (bot player, scripted vampires and partner) in the
# training app, 8 arenas at 20x, once per slot count, and prints player deaths (overall and per start wave),
# damage taken, kills and episode length. Needs a current app: tools/ml/build_training.sh.
#   tools/ml/probe_attack_slots.sh [seconds per setting, default 300] [slot counts, default "0 3 4 6"]
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
BIN="$(ls "$ROOT/Builds/Training/AfterHourTraining.app/Contents/MacOS/"* | head -1)"
SECS="${1:-300}"; SLOTS="${2:-0 3 4 6}"; OUT="$ROOT/ml/results/slots_$(date +%Y%m%d_%H%M)"; mkdir -p "$OUT"
for n in $SLOTS; do
  echo "slots=$n ($SECS s)..."
  timeout "$SECS" "$BIN" -batchmode -nographics -logFile "$OUT/slots_$n.log" -afterhourLogEpisodes -afterhourTimeScale 20 \
    -afterhourStartWaves "${AH_START_WAVES:-8-30}" -afterhourAttackSlots "$n" >/dev/null 2>&1
done
python3 - "$OUT" $SLOTS <<'PY' | tee "$OUT/summary.md"
import sys, re, os, math
out, slots = sys.argv[1], sys.argv[2:]
print("| Attack slots | Episodes | Player deaths | waves 8-15 | 16-23 | 24-30 | Damage taken / ep. | Kills / ep. | Episode length |")
print("|---|---|---|---|---|---|---|---|---|")
for n in slots:
    L = [l for l in open(os.path.join(out, f"slots_{n}.log"), errors="ignore") if "[AfterHour] Episode" in l]
    if not L: print(f"| {n} | 0 | | | | | | | |"); continue
    g = lambda k: [float(re.search(k + r"=([\d.]+)", l).group(1)) for l in L]
    died = ["PlayerDied" in l for l in L]; sw = g("startWave")
    d = sum(died) / len(L); se = math.sqrt(d * (1 - d) / len(L))
    def bucket(lo, hi):
        b = [x for x, w in zip(died, sw) if lo <= w <= hi]
        return f"{100 * sum(b) / len(b):.0f} %" if b else "-"
    label = "off" if n == "0" else n
    print(f"| {label} | {len(L)} | {100*d:.0f} % ±{100*se:.0f} | {bucket(8,15)} | {bucket(16,23)} | {bucket(24,30)} | "
          f"{sum(g('playerDmgTaken'))/len(L):.1f} | {sum(g('kills'))/len(L):.0f} | {sum(g('simTime'))/len(L):.0f} s |")
PY
echo "logs: $OUT"

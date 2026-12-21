#!/bin/bash
# Partner probe: script vs trained partner (model in the training app), with the current contact rule and with
# slotOwnerOnly (a slot holder only hurts the hero whose slot it holds). Scripted vampires, start waves 8-30, 8 arenas
# at 20x. Prints player deaths, average partner-player distance and the share of hits on the player that came from
# vampires holding a PARTNER slot.   tools/ml/probe_partner.sh [seconds per setting, default 300]
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
BIN="$(ls "$ROOT/Builds/Training/AfterHourTraining.app/Contents/MacOS/"* | head -1)"
SECS="${1:-300}"; OUT="$ROOT/ml/results/probe_partner_$(date +%Y%m%d_%H%M)"; mkdir -p "$OUT"
for own in 0 1; do
  for who in script trained; do
    extra=(); [ "$who" = trained ] && extra=(-afterhourInfer partner)
    echo "$who ownerOnly=$own ($SECS s)..."
    timeout "$SECS" "$BIN" -batchmode -nographics -logFile "$OUT/${who}_own$own.log" -afterhourLogEpisodes -afterhourTimeScale 20 \
      -afterhourStartWaves "${AH_START_WAVES:-8-30}" -afterhourSlotOwnerOnly $own "${extra[@]}" >/dev/null 2>&1
  done
done
python3 - "$OUT" <<'PY' | tee "$OUT/summary.md"
import sys, re, os, math
out = sys.argv[1]
print("| Partner | Owner-only rule | Episodes | Player dies | Damage taken / ep. | Partner kills / ep. | Partner–player distance | Hits on player from partner-slot vampires |")
print("|---|---|---|---|---|---|---|---|")
for own in ("0", "1"):
    for who in ("script", "trained"):
        L = [l for l in open(os.path.join(out, f"{who}_own{own}.log"), errors="ignore") if "[AfterHour] Episode" in l]
        if not L: print(f"| {who} | {own} | 0 | | | | | |"); continue
        g = lambda k: [float(re.search(k + r"=([\d.]+)", l).group(1)) for l in L]
        d = sum("PlayerDied" in l for l in L) / len(L); se = math.sqrt(d * (1 - d) / len(L))
        hits, fp = sum(g("playerHits")), sum(g("hitsFromPartnerSlots"))
        print(f"| {who} | {'on' if own == '1' else 'off'} | {len(L)} | {100*d:.0f} % ±{100*se:.0f} | {sum(g('playerDmgTaken'))/len(L):.1f} | "
              f"{sum(g('partnerKills'))/len(L):.1f} | {sum(g('partnerDist'))/len(L):.0f} px | {100*fp/max(1,hits):.0f} % |")
PY
echo "logs: $OUT"

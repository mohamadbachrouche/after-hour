#!/usr/bin/env python3
"""Table for an evaluate.sh folder (<setup>.<seed>.log): player deaths with standard error, by wave, damage, partner.

A run stops after a fixed wall time, and episodes in which the player survives take longer, so simply counting all
finished episodes favours deaths. Only the first k episodes of every arena count (k = the arena with the fewest).
z compares the player deaths with the scripted run of the same kind (|z| > 2: a real difference, else noise)."""
import collections, glob, math, os, re, sys

ORDER = ["scripted", "partner", "vampires", "both", "orders_scripted", "orders_partner"]
NAMES = {"scripted": "All scripted", "partner": "AI partner", "vampires": "AI vampires", "both": "Both AI",
         "orders_scripted": "Orders: scripted partner", "orders_partner": "Orders: AI partner"}
BANDS = [(1, 7), (8, 15), (16, 23), (24, 30)]


def episodes(path):
    by = collections.defaultdict(list)
    for line in open(path, errors="ignore"):
        if "[AfterHour] Episode" in line:
            e = dict(re.findall(r"(\w+)=(\S+)", line))
            by[e["arena"]].append(e)
    k = min(map(len, by.values())) if by else 0
    return [e for arena in by.values() for e in arena[:k]]


def died(eps):
    return sum(e["reason"] == "PlayerDied" for e in eps) / len(eps)


def mean(eps, key, skip_negative=False):
    v = [float(e[key]) for e in eps if key in e]
    if skip_negative:
        v = [x for x in v if x >= 0]
    return sum(v) / len(v) if v else float("nan")


def load(folder):
    return {s: sum((episodes(p) for p in sorted(glob.glob(os.path.join(folder, s + ".*.log")))), []) for s in ORDER}


def main(folder):
    data = load(folder)
    print("| Setup | Episodes | Player dies | z vs scripted | " + " | ".join(f"waves {a}-{b}" for a, b in BANDS) +
          " | Damage taken | Partner kills | Distance to player | Hold: distance to spot | Focus: damage on target |")
    print("|---|---|---|---|" + "---|" * (len(BANDS) + 5))
    for s in ORDER:
        e = data[s]
        if not e:
            continue
        n, p = len(e), died(e)
        ref = data["orders_scripted" if s.startswith("orders") else "scripted"]
        z = "–"
        if ref and ref is not e:
            q = (p * n + died(ref) * len(ref)) / (n + len(ref))
            se = math.sqrt(q * (1 - q) * (1 / n + 1 / len(ref)))
            z = f"{(p - died(ref)) / se:+.1f}" if se else "0"
        bands = []
        for a, b in BANDS:
            x = [i for i in e if a <= int(i["startWave"]) <= b]
            bands.append(f"{100 * died(x):.0f} %" if x else "–")
        orders = s.startswith("orders")
        hold = f"{mean(e, 'holdDist', True):.0f} px" if orders else "–"
        focus = f"{100 * mean(e, 'focusShare', True):.0f} %" if orders else "–"
        print(f"| {NAMES[s]} | {n} | {100 * p:.0f} % ±{100 * math.sqrt(p * (1 - p) / n):.0f} | {z} | " + " | ".join(bands) +
              f" | {mean(e, 'playerDmgTaken'):.0f} | {mean(e, 'partnerKills'):.1f} | {mean(e, 'partnerDist'):.0f} px | {hold} | {focus} |")


if __name__ == "__main__":
    main(sys.argv[1])

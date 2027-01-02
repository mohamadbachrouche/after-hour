#!/usr/bin/env python3
"""Finds how dangerous each group of waves must be so that the wanted share of players dies in it, and writes that into waves.json.

  python3 tools/headless/balance.py measure <curve.json> [--vampires script|network] [--runs 200]    measures the curves danger -> deaths
  python3 tools/headless/balance.py write <curve.json> [--vampires script|network]                    puts them into Assets/_Project/Config/waves.json
  python3 tools/headless/balance.py check <runs.csv> [more.csv ...]                                   deaths per group of finished runs against the target

The wanted death rates are "targetDeathPct" of the groups "deathRates" in waves.json: of 100 players who reach the group, how many lose their run in it.
To make the game harder or easier, change that number; the game looks up the danger on the measured curve. Measure again only after the rules,
the items or the vampires have changed. Groups are measured one after the other, because only survivors reach the next one.
Same seeds, same file: the result is repeatable. Needs the built simulator (see README.md)."""
import argparse, csv, json, math, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "..", ".."); WAVES = os.path.join(ROOT, "Assets/_Project/Config/waves.json")
SIM = os.environ.get("AH_SIM", os.path.join(HERE, "out")) + "/AfterHour.Headless"
NETWORK = "human+team:" + os.path.join(ROOT, "Assets/_Project/Resources/ML/AfterHourVampireTeam.bytes")   # the class and file of the real game
GRID = [[0, .5, .8, 1.1, 1.4, 1.8], [0, .5, .8, 1.1, 1.5, 2], [0, 1, 1.5, 2, 2.7, 3.5], [2, 4, 5.5, 6.5, 8, 10], [3, 5, 6.5, 8, 10, 12]]   # danger steps tried per group


CLOSE = .3   # a wave survived with less health than this at its worst moment counts as close


def groups(): return json.load(open(WAVES))["deathRates"]


def rows(path): return list(csv.DictReader(open(path)))


def deaths(R, g):
    """share of the runs reaching the group that end in it, in percent; number of runs reaching it"""
    x = [r for r in R if g["fromWave"] <= int(r["wave"]) <= g["toWave"]]; n = len({r["run"] for r in x}); d = sum(r["died"] == "1" for r in x)
    return (100 * d / n if n else float("nan")), n


def rising(p, w):
    """closest rising curve through noisy points (pool adjacent violators)"""
    b = [[v, k, 1] for v, k in zip(p, w)]; i = 0
    while i < len(b) - 1:
        if b[i][0] > b[i + 1][0]:
            v, k, c = b.pop(i + 1); b[i] = [(b[i][0] * b[i][1] + v * k) / (b[i][1] + k), b[i][1] + k, b[i][2] + c]; i = max(0, i - 1)
        else: i += 1
    return [v for v, _, c in b for _ in range(c)]


def lookup(danger, pct, target):
    """same rule as DeathRateGroup.Danger in GameConfig.cs"""
    if target <= pct[0]: return danger[0]
    for i in range(1, len(pct)):
        if target <= pct[i]: return danger[i - 1] + (danger[i] - danger[i - 1]) * (target - pct[i - 1]) / max(1e-9, pct[i] - pct[i - 1])
    return danger[-1]


def play(variant, seed, runs, danger, stop, out):
    env = dict(os.environ, AH_DANGER=",".join(f"{d:.4g}" for d in danger), AH_STOP_AFTER=str(stop))
    subprocess.run([SIM, "human", variant, str(seed), str(runs), out], check=True, env=env, cwd=ROOT, stderr=subprocess.DEVNULL); return rows(out)


def measure(a):
    G = groups(); res = json.load(open(a.file)) if os.path.exists(a.file) else {"vampires": a.vampires, "runs": a.runs, "seed": a.seed, "groups": []}
    variant = a.variant or ("human" if a.vampires == "script" else NETWORK); chosen = [g["chosen"] for g in res["groups"]]; alive = 1.0
    for g in res["groups"]: alive *= 1 - g["target"] / 100
    for i in range(len(chosen), len(G)):
        runs = int(a.runs / max(alive, .2)); P = []
        for k, d in enumerate(GRID[i]):
            p, n = deaths(play(variant, a.seed + 10_000 * i + 1_000 * k, runs, chosen + [d] + [0] * (len(G) - i - 1), G[i]["toWave"], a.file + ".csv"), G[i]); P.append((d, p, n))
            print(f"{a.vampires} waves {G[i]['fromWave']}-{G[i]['toWave']} danger {d}: {p:.1f} % of {n} die", flush=True)
            if p > 85 and k: break
        P = [x for x in P if x[2]]; pct = rising([p for _, p, _ in P], [n for _, _, n in P]); dg = [d for d, _, _ in P]; c = lookup(dg, pct, G[i]["targetDeathPct"])
        res["groups"].append({"fromWave": G[i]["fromWave"], "toWave": G[i]["toWave"], "target": G[i]["targetDeathPct"], "danger": dg, "deathPct": [round(p, 1) for p in pct], "reached": [n for _, _, n in P], "chosen": round(c, 3)})
        chosen.append(c); alive *= 1 - G[i]["targetDeathPct"] / 100; json.dump(res, open(a.file, "w"), indent=1); print(f"  -> {G[i]['targetDeathPct']} % at danger {c:.2f}", flush=True)
    os.path.exists(a.file + ".csv") and os.remove(a.file + ".csv")


def write(a):
    res = json.load(open(a.file)); text = open(WAVES).read(); W = json.loads(text); net = res["vampires"] == "network"
    for g, c in zip(W["deathRates"], res["groups"]):
        assert g["fromWave"] == c["fromWave"]; g["dangerNetwork" if net else "danger"] = c["danger"]; g["deathPctNetwork" if net else "deathPct"] = c["deathPct"]
    json.dump(W, open(WAVES, "w"), indent=4); print("written to waves.json")


def check(a):
    G = groups()
    for f in [a.file] + a.more:
        R = rows(f); gap = []; out = []
        for g in G:
            p, n = deaths(R, g); q = p / 100; e = 196 * math.sqrt(q * (1 - q) / n) if n else 0; gap.append(abs(p - g["targetDeathPct"])) if n else None
            out.append(f"{g['fromWave']}-{g['toWave']}: {p:.0f} % ±{e:.0f} of {n} (target {g['targetDeathPct']:.0f})")
        runs = {r["run"] for r in R}; won = len({r["run"] for r in R if r["wave"] == "40" and r["died"] == "0"})
        print(f"{os.path.basename(f)}: " + " | ".join(out) + f" | wins {100 * won / len(runs):.0f} % of {len(runs)} | gap {sum(gap) / len(gap):.0f} points")
        N = [r for r in R if r["boss"] == "0"]; ok = [r for r in R if r["died"] == "0"]; sides = [float(r["sides"]) for r in N if float(r["sides"]) > 0]
        close = sum(float(r["minHp"]) < CLOSE for r in ok); calm = sum(r["hits"] == "0" for r in N)
        print(f"   excitement: {100 * close / len(ok):.1f} % of the survived waves were close (below {100 * CLOSE:.0f} % health), {close / len(runs):.2f} per run | "
              f"{100 * calm / len(N):.0f} % of the waves without a single hit | attacked from {sum(sides) / max(1, len(sides)):.2f} of all sides | {sum(float(r['seconds']) for r in N) / len(N):.0f} s per wave")


ap = argparse.ArgumentParser(); ap.add_argument("what", choices=["measure", "write", "check"]); ap.add_argument("file"); ap.add_argument("more", nargs="*")
ap.add_argument("--vampires", choices=["script", "network"], default="script"); ap.add_argument("--variant", help="other simulator variant for a test"); ap.add_argument("--runs", type=int, default=200); ap.add_argument("--seed", type=int, default=300_000)
a = ap.parse_args(); {"measure": measure, "write": write, "check": check}[a.what](a)

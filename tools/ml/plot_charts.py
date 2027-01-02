#!/usr/bin/env python3
"""All charts of the neural nets for docs/archive/ML_HISTORY.md, ML_RESULTS.md and the report, drawn from docs/ml/data/*.csv.

  uv run --with matplotlib python tools/ml/plot_charts.py [timeline|curves|...]      (no name: everything there is data for)

docs/ml/evaluation.png  final test of the networks in the game: player deaths per setup (eval_after_fixes.csv)
docs/ml/by_wave.png  the same games by start wave, scripted game against both networks
docs/ml/balance.png  simulator only: player deaths per wave band, script and vampire network against the assumed target (balance_simulator.csv)
docs/ml/correction.png  the first networks measured fairly (fixed numbers, late_runs_recovered.md)
docs/ml/learning_curves.png  reward during training of every run with a surviving log (learning_curves.csv, exported from TensorBoard)
docs/ml/imitation.png  error of the two c0 copying runs (imitation_curves.csv, recovered console output)
docs/ml/timeline.png  all 22 runs, what each one continued from, and how often the player died in its test"""
import csv, math, pathlib, sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT, DATA = ROOT / "docs/ml", ROOT / "docs/ml/data"
INK, MUTED, GRID, GREEN = "#191919", "#666666", "#e7e7e7", "#008a17"
COL = {"partner": "#257de0", "vampire": "#f47230"}


def rows(name):
    with open(DATA / name, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def timeline():
    """Git-graph on the left (solid: continues the weights, dashed: new start), dumbbell on the right (dot: run, tick: reference)."""
    runs = rows("run_results.csv")
    W, RH, HEAD = 11.2, 0.44, 0.62
    y, pos = 1.0, {}
    heads = []
    for role in ("partner", "vampire"):
        heads.append((role, y)); y += HEAD
        for r in (r for r in runs if r["role"] == role):
            pos[r["run"]] = y; y += RH
        y += 0.25
    H = y + 0.35
    fig = plt.figure(figsize=(W, H), dpi=200); ax = fig.add_axes((0, 0, 1, 1)); ax.set_xlim(0, W); ax.set_ylim(H, 0); ax.axis("off")
    ax.text(0.2, 0.28, "All 22 training runs and what came after each", fontsize=14, fontweight="bold", color=INK, va="center")
    ax.text(0.2, 0.55, "Solid line: goes on from the weights of the run above. Dashed line: new start with the lesson learned. Side branch: dropped.",
            fontsize=9, color=MUTED, va="center")
    X0, X1 = 7.55, 10.75
    px = lambda v: X0 + (X1 - X0) * v / 100
    lx = lambda lane: 0.38 + 0.27 * int(lane)
    by = {r["run"]: r for r in runs}
    for role, hy in heads:
        ys = [pos[r["run"]] for r in runs if r["role"] == role]
        ax.text(0.2, hy + 0.05, "Partner" if role == "partner" else "Vampires", fontsize=12, fontweight="bold", color=INK, va="center")
        ax.text(X0, hy - 0.08, "Player dies in the test (share of games)", fontsize=9, fontweight="bold", color=INK, va="center")
        ax.text(X0, hy + 0.10, "further left = better partner" if role == "partner" else "further right = more dangerous vampires", fontsize=8.5, color=MUTED, va="center")
        for v in range(0, 101, 25):
            ax.plot([px(v)] * 2, [ys[0] - 0.2, ys[-1] + 0.2], color=GRID, lw=0.8, zorder=0)
            ax.text(px(v), ys[0] - 0.28, f"{v} %", fontsize=7.5, color=MUTED, ha="center", va="center")
    for r in runs:
        c, yy, x = COL[r["role"]], pos[r["run"]], lx(r["lane"])
        if r["parent"]:
            q = by[r["parent"]]; qx, qy = lx(q["lane"]), pos[q["run"]]
            style = dict(color=c, lw=2, zorder=1, solid_capstyle="round", ls="-" if r["link"] == "weights" else (0, (2.2, 1.6)))
            ax.plot([qx, x, x] if x != qx else [x, x], [qy, qy + 0.27, yy] if x != qx else [qy, yy], **style)
        game = r["outcome"] == "IN THE GAME"
        ax.plot(x, yy, "o", ms=13 if game else 8.5, color=GREEN if game else c, mec="white", mew=1.8, zorder=3)
        ax.text(0.92, yy, r["name"], fontsize=10.5, fontweight="bold", color=INK, va="center")
        ax.text(1.36, yy - 0.085, r["date"], fontsize=8, color=MUTED, va="center"); ax.text(1.36, yy + 0.085, r["steps"], fontsize=8, color=MUTED, va="center")
        ax.text(2.02, yy - 0.088, r["approach"], fontsize=9.2, color=INK, va="center")
        ax.text(2.02, yy + 0.088, "In the game" if game else r["outcome"], fontsize=8.6, color=GREEN if game else MUTED, fontweight="bold" if game else "normal", va="center")
        if not r["deaths"]:
            ax.text(X0 + 0.05, yy, "not tested", fontsize=8.5, color=MUTED, va="center"); continue
        d, ref = float(r["deaths"]), float(r["reference"])
        ax.plot([px(ref), px(d)], [yy, yy], color="#c9c9c9", lw=1.6, zorder=1)
        ax.plot([px(ref)] * 2, [yy - 0.11, yy + 0.11], color=INK, lw=2, zorder=2)
        rough = r["test"] == "old"
        ax.plot(px(d), yy, "o", ms=8.5, color=c, mec="white", mew=1.6, zorder=3, alpha=0.45 if rough else 1)
        right = d >= ref
        ax.text(px(d) + (0.11 if right else -0.11), yy, f"{d:.0f}", fontsize=8.5, color=INK, va="center", ha="left" if right else "right")
        if r["fair_deaths"]:
            f = float(r["fair_deaths"])
            ax.plot(px(f), yy, "D", ms=7.5, color=c, mec="white", mew=1.4, zorder=4)
            s = 1 if f > max(d, ref) else -1
            ax.text(px(f) + s * 0.11, yy, f"{f:.0f}", fontsize=8.5, color=INK, va="center", ha="left" if s > 0 else "right", fontweight="bold")
    h = [Line2D([], [], marker="|", ls="", color=INK, ms=10, mew=2, label="scripted game in the same test (r1: c1)"),
         Line2D([], [], marker="o", ls="", color="#8a8a8a", alpha=.5, ms=7, label="old test, unreliable"),
         Line2D([], [], marker="o", ls="", color="#555555", ms=7, label="new, fair test"),
         Line2D([], [], marker="D", ls="", color="#555555", ms=6, label="old run in a fair test (script: 42 %)")]
    ax.legend(handles=h, loc="lower center", bbox_to_anchor=(0.5, 0.0), ncol=4, frameon=False, fontsize=8.5, labelcolor=INK, handletextpad=0.3)
    save(fig, "timeline.png")


def curves():
    """One small panel per run: the reward changed between versions, so every panel has its own scale."""
    data = {}
    for r in rows("learning_curves.csv"):
        data.setdefault((r["run"], r["metric"]), []).append((float(r["step"]) / 1e6, float(r["value"])))
    names = {r["run"]: r for r in rows("run_results.csv")}
    imitation = {"partner_v3": 4, "partner_v6": 4, "partner_v12": 4.55, "vampire_v3": 1.5, "vampire_v4": 0.2}   # M steps, trainer configs
    metric = {"partner": "Environment/Cumulative Reward", "vampire": "Environment/Group Cumulative Reward"}
    sets = {role: [n for n, r in names.items() if r["role"] == role and (n, metric[role]) in data] for role in metric}
    C, W, PH, TOP, HEAD = 5, 11.2, 1.5, 0.95, 0.42
    nrow = {k: -(-len(v) // C) for k, v in sets.items()}
    H = TOP + sum(HEAD + PH * n for n in nrow.values()) + 0.1
    fig = plt.figure(figsize=(W, H), dpi=200)
    fig.text(0.018, 1 - 0.26 / H, "Reward during training", fontsize=14, fontweight="bold", color=INK, va="center")
    fig.text(0.018, 1 - 0.53 / H, "Thin: as logged. Thick: moving average. Grey area: the trainer also copies the script. Across: million steps.", fontsize=9, color=MUTED, va="center")
    fig.text(0.018, 1 - 0.71 / H, "The reward rules changed between versions, so compare the shape inside one panel, not the height between panels.", fontsize=9, color=MUTED, va="center")
    y = TOP
    for role, title in (("partner", "Partner (reward per episode)"), ("vampire", "Vampires (shared team reward per episode)")):
        fig.text(0.018, 1 - (y + 0.17) / H, title, fontsize=11.5, fontweight="bold", color=INK, va="center"); y += HEAD
        for i, n in enumerate(sets[role]):
            pts = sorted(data[n, metric[role]]); xs, ys = [p[0] for p in pts], [p[1] for p in pts]
            k = max(1, len(ys) // 16)
            sm = [sum(ys[max(0, j - k):j + k + 1]) / len(ys[max(0, j - k):j + k + 1]) for j in range(len(ys))]
            ax = fig.add_axes(((0.42 + (i % C) * 2.17) / W, 1 - (y + (i // C) * PH + 1.14) / H, 1.8 / W, 0.88 / H))
            if n in imitation: ax.axvspan(0, imitation[n], color="#f0f0f0", lw=0, zorder=0)
            if min(ys) < 0 < max(ys): ax.axhline(0, color="#bdbdbd", lw=0.8, zorder=1)
            ax.plot(xs, ys, color=COL[role], lw=0.8, alpha=0.35, zorder=2)
            if len(xs) >= 6: ax.plot(xs, sm, color=COL[role], lw=2, zorder=3, solid_capstyle="round")
            if len(xs) < 6: ax.plot(xs, ys, "o", color=COL[role], ms=4, zorder=4)
            ax.set_xlim(0, xs[-1]); ax.locator_params(axis="y", nbins=4); ax.locator_params(axis="x", nbins=4)
            ax.grid(True, axis="y", color=GRID, lw=0.8); ax.set_axisbelow(True); ax.tick_params(length=0, labelsize=7.5, colors=MUTED, pad=2)
            for s in ax.spines.values(): s.set_visible(False)
            ax.set_title(names[n]["name"], fontsize=9.5, fontweight="bold", color=INK, loc="left", pad=4)
        y += PH * nrow[role]
    save(fig, "learning_curves.png")


def imitation():
    """Error on the training samples and on samples the network never saw, for the two first copies."""
    data = {}
    for r in rows("imitation_curves.csv"):
        data.setdefault(r["run"], []).append([float(r[k]) for k in ("seconds", "train", "val")])
    W, H = 8.4, 2.9
    fig = plt.figure(figsize=(W, H), dpi=200)
    fig.text(0.018, 1 - 0.2 / H, "Copying the script takes about three minutes", fontsize=12, fontweight="bold", color=INK, va="center")
    fig.text(0.018, 1 - 0.44 / H, "Error of the copy over training time (lower is better, own scale per panel)", fontsize=9, color=MUTED, va="center")
    for i, (run, title) in enumerate((("partner_c0", "Partner c0"), ("vampire_c0", "Vampires c0"))):
        d, c = data[run], COL[run.split("_")[0]]
        ax = fig.add_axes(((0.5 + i * 4.1) / W, 0.42 / H, 2.2 / W, 1.5 / H))
        t = [x[0] for x in d]
        ax.plot(t, [x[2] for x in d], "-o", color=c, lw=2, ms=6, mec="white", mew=1.2, clip_on=False); ax.plot(t, [x[1] for x in d], "-o", color=c, alpha=0.4, lw=2, ms=6, mec="white", mew=1.2, clip_on=False)
        ax.text(t[-1] + 5, d[-1][2], f"unseen samples {d[-1][2]:.2g}", fontsize=8.5, color=INK, va="center"); ax.text(t[-1] + 5, d[-1][1], f"training samples {d[-1][1]:.2g}", fontsize=8.5, color=INK, va="center")
        ax.set_ylim(0, 1.15 * max(max(x[1:]) for x in d)); ax.set_xlim(0, t[-1]); ax.locator_params(axis="both", nbins=4)
        ax.xaxis.set_major_formatter(lambda v, _: f"{v:.0f} s"); ax.grid(True, axis="y", color=GRID, lw=0.8); ax.set_axisbelow(True)
        ax.tick_params(length=0, labelsize=8, colors=MUTED); ax.set_title(title, fontsize=10, fontweight="bold", color=INK, loc="left")
        for s in ax.spines.values(): s.set_visible(False)
    save(fig, "imitation.png")


def dots(name, title, subtitle, rows, ref_label):
    """rows: (label, episodes, share of episodes in which the player dies); the first one is the scripted reference."""
    fig, ax = plt.subplots(figsize=(8.4, 1.5 + 0.5 * len(rows)), dpi=200)
    ref = 100 * rows[0][2]
    ax.axvline(ref, color=MUTED, linewidth=1.5, dashes=(4, 2.7), zorder=1)
    ax.text(ref, -0.8, f"{ref_label} {ref:.0f} %", color=MUTED, fontsize=8.5, ha="center", va="bottom")
    for i, (label, n, p) in enumerate(rows):
        half = 196 * math.sqrt(p * (1 - p) / n)
        ax.plot([max(0, 100 * p - half), min(100, 100 * p + half)], [i, i], color="#257de0", linewidth=2, solid_capstyle="round", zorder=2)
        ax.plot(100 * p, i, "o", color="#257de0", markersize=10, markeredgecolor="white", markeredgewidth=2, zorder=3)
        ax.text(min(100, 100 * p + half) + 1.6, i, f"{100 * p:.0f} %", color=INK, fontsize=9.5, va="center", zorder=4,
                bbox=dict(facecolor="white", edgecolor="none", pad=1.5))
    ax.set_yticks(range(len(rows)), [r[0] for r in rows], color=INK, fontsize=9.5)
    ax.set_ylim(len(rows) - 0.45, -0.75); ax.set_xlim(0, 100); ax.set_xticks(range(0, 101, 20), [f"{v} %" for v in range(0, 101, 20)])
    ax.tick_params(length=0, colors=MUTED, labelsize=9); ax.tick_params(axis="y", colors=INK)
    ax.grid(True, axis="x", color=GRID, linewidth=1); ax.set_axisbelow(True)
    for s in ax.spines.values(): s.set_visible(False)
    fig.text(0.012, 0.985, title, color=INK, fontsize=12, fontweight="bold", va="top")
    fig.text(0.012, 0.985 - 0.26 / fig.get_figheight(), subtitle, color=MUTED, fontsize=9, va="top")
    fig.tight_layout(rect=(0, 0, 1, 1 - 0.55 / fig.get_figheight()))
    save(fig, name)


def games():
    """Counted test games of the current version, by setup. All batches together: same code, different seeds."""
    by = {}
    for r in rows("eval_after_fixes.csv"):
        if r["counted"] == "yes": by.setdefault(r["setup"], []).append((int(r["startWave"]), r["reason"] == "PlayerDied"))
    return by


def evaluation():
    by = games(); names = {"scripted": "All scripted", "partner": "Neural partner", "vampires": "Neural vampires", "both": "Both neural (the game)"}
    dots("evaluation.png", "How often the player dies", "Share of test games, bot player, start waves 1–30. Lines: 95 % interval",
         [(names[k], len(by[k]), sum(d for _, d in by[k]) / len(by[k])) for k in names], "all scripted")


def correction():
    dots("correction.png", "The first networks, measured fairly", "Share of test games in which the player dies, start waves 8–30. Lines: 95 % interval",
         [("All scripted", 288, .42), ("Vampires v2 as reported", 208, .88), ("Vampires v2 with the bottle cooldown", 144, .21), ("Partner v10", 280, .57)], "all scripted")


def wilson(q, n):
    """95 % Wilson interval of a share; unlike the simple formula it does not shrink to nothing at 0 % and 100 %."""
    mid, half = (q + 1.92 / n) / (1 + 3.84 / n), 1.96 * math.sqrt(q * (1 - q) / n + 0.96 / n / n) / (1 + 3.84 / n)
    return min(q, max(0.0, mid - half)), max(q, min(1.0, mid + half))


def by_wave():
    by, step = games(), 3
    fig, ax = plt.subplots(figsize=(8.4, 4.1), dpi=200)
    for k, name, c in (("scripted", "all scripted", MUTED), ("both", "both neural (the game)", COL["partner"])):
        x, y, lo, hi = [], [], [], []
        for a in range(1, 31, step):
            g = [d for w, d in by[k] if a <= w < a + step]; n, q = len(g), sum(g) / len(g)
            l, h = wilson(q, n); x.append(a + 1); y.append(100 * q); lo.append(100 * l); hi.append(100 * h)
        ax.fill_between(x, lo, hi, color=c, alpha=0.13, lw=0); ax.plot(x, y, "-o", color=c, lw=2, ms=6.5, mec="white", mew=1.3, label=name, clip_on=False, zorder=3)
    ax.set_xticks(range(2, 30, 3), [f"{a}–{a + 2}" for a in range(1, 31, 3)]); ax.set_ylim(0, 100); ax.set_xlim(1, 30)
    ax.set_yticks(range(0, 101, 25), [f"{v} %" for v in range(0, 101, 25)]); ax.grid(True, axis="y", color=GRID, lw=1); ax.set_axisbelow(True)
    ax.tick_params(length=0, labelsize=9, colors=MUTED); ax.set_xlabel("start wave of the test game", fontsize=9, color=MUTED)
    for s in ax.spines.values(): s.set_visible(False)
    ax.legend(loc="upper left", frameon=False, fontsize=9.5, labelcolor=INK)
    fig.text(0.012, 0.985, "The danger rises at the same waves", color=INK, fontsize=12, fontweight="bold", va="top")
    fig.text(0.012, 0.92, "Share of test games in which the player dies within up to three waves. Shaded: 95 % interval", color=MUTED, fontsize=9, va="top")
    fig.tight_layout(rect=(0, 0, 1, 0.88)); save(fig, "by_wave.png")


def balance():
    """Simulator test: script and vampire network per wave band, with the assumed target as a tick."""
    bands, target = ((1, 7), (8, 15), (16, 23), (24, 30)), (5, 15, 30, 45)
    data = rows("balance_simulator.csv")
    fig, ax = plt.subplots(figsize=(8.4, 4.1), dpi=200)
    for k, name, c, dx in (("script", "script", "#a6a6a6", -0.19), ("vampire_network", "vampire network with difficulty setting", COL["vampire"], 0.19)):
        for i, (a, b) in enumerate(bands):
            g = [int(r["player_died"]) for r in data if r["setup"] == k and a <= int(r["start_wave"]) <= b]; n, q = len(g), sum(g) / len(g)
            ax.bar(i + dx, 100 * q, 0.36, color=c, zorder=2, label=name if i == 0 else None)
            lo, hi = wilson(q, n)
            ax.errorbar(i + dx, 100 * q, [[100 * (q - lo)], [100 * (hi - q)]], color=INK, lw=1, capsize=2.5, zorder=3)
            top = 100 * hi + 1.8; top = target[i] + 1.8 if top - 1 < target[i] < top + 5 else top   # a label that would touch the target line goes just above it
            ax.text(i + dx, top, f"{100 * q:.0f} %", ha="center", fontsize=9, color=INK)
    for i, v in enumerate(target): ax.plot([i - 0.44, i + 0.44], [v, v], color=INK, lw=2, ls=(0, (3, 1.5)), zorder=4, label="target (placeholder, not agreed yet)" if i == 0 else None)
    ax.set_xticks(range(4), [f"waves {a}–{b}" for a, b in bands]); ax.set_ylim(0, 100); ax.set_yticks(range(0, 101, 25), [f"{v} %" for v in range(0, 101, 25)])
    ax.grid(True, axis="y", color=GRID, lw=1); ax.set_axisbelow(True); ax.tick_params(length=0, labelsize=9, colors=MUTED)
    for s in ax.spines.values(): s.set_visible(False)
    ax.legend(loc="upper left", frameon=False, fontsize=9.5, labelcolor=INK)
    fig.text(0.012, 0.985, "The vampire network can follow a difficulty curve", color=INK, fontsize=12, fontweight="bold", va="top")
    fig.text(0.012, 0.92, "Player dies within up to three waves, by start wave. Simulator with a bot player, 1,024 games each. Lines: 95 % range", color=MUTED, fontsize=9, va="top")
    fig.tight_layout(rect=(0, 0, 1, 0.88)); save(fig, "balance.png")


def save(fig, name):
    fig.savefig(OUT / name, facecolor="white"); plt.close(fig); print("wrote", OUT / name)


CHARTS = {"timeline": timeline, "curves": curves, "imitation": imitation, "evaluation": evaluation, "by_wave": by_wave, "balance": balance, "correction": correction}
if __name__ == "__main__":
    for n in sys.argv[1:] or CHARTS:
        CHARTS[n]()

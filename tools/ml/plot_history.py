#!/usr/bin/env python3
"""Charts of the training history for docs/ML_HISTORY.md, ML_RESULTS.md and the report, drawn from docs/ml/data/*.csv.

  uv run --with matplotlib python tools/ml/plot_history.py [timeline|curves|...]      (no name: everything there is data for)

docs/ml/learning_curves.png  reward during training of every run with a surviving log (learning_curves.csv, exported from TensorBoard)
docs/ml/imitation.png  error of the two c0 copying runs (imitation_curves.csv, recovered console output)
docs/ml/timeline.png  all 22 runs, what each one continued from, and how often the player died in its test"""
import csv, pathlib, sys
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


def save(fig, name):
    fig.savefig(OUT / name, facecolor="white"); plt.close(fig); print("wrote", OUT / name)


CHARTS = {"timeline": timeline, "curves": curves, "imitation": imitation}
if __name__ == "__main__":
    for n in sys.argv[1:] or CHARTS:
        CHARTS[n]()

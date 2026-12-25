#!/usr/bin/env python3
"""Charts for docs/ML_RESULTS.md: how often the player dies per setup, as dot + 95 % interval, scripted game = dashed line.

  uv run --with matplotlib python tools/ml/plot_results.py <evaluate.sh folder>

docs/ml/evaluation.png  final evaluation (read from the folder's logs)
docs/ml/correction.png  the December models measured fairly (fixed numbers, see "What went wrong" in ML_RESULTS.md)"""
import math, pathlib, sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import eval_summary

OUT = pathlib.Path(__file__).resolve().parents[2] / "docs/ml"
INK, MUTED, GRID, BLUE = "#191919", "#666666", "#e7e7e7", "#257de0"


def chart(path, title, subtitle, rows, ref_label):
    """rows: (label, episodes, share of episodes in which the player dies); the first one is the scripted reference."""
    fig, ax = plt.subplots(figsize=(8.4, 1.5 + 0.5 * len(rows)), dpi=200)
    ref = 100 * rows[0][2]
    ax.axvline(ref, color=MUTED, linewidth=1.5, dashes=(4, 2.7), zorder=1)
    ax.text(ref, -0.8, f"{ref_label} {ref:.0f} %", color=MUTED, fontsize=8.5, ha="center", va="bottom")
    for i, (label, n, p) in enumerate(rows):
        half = 196 * math.sqrt(p * (1 - p) / n)
        ax.plot([max(0, 100 * p - half), min(100, 100 * p + half)], [i, i], color=BLUE, linewidth=2, solid_capstyle="round", zorder=2)
        ax.plot(100 * p, i, "o", color=BLUE, markersize=10, markeredgecolor="white", markeredgewidth=2, zorder=3)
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
    fig.savefig(path); print("wrote", path)


data = eval_summary.load(sys.argv[1])
names = {"scripted": "All scripted", "partner": "Neural partner", "vampires": "Neural vampires", "both": "Both neural (the game)"}
chart(OUT / "evaluation.png", "How often the player dies", "Share of test games, bot player, start waves 1–30. Lines: 95 % interval",
      [(names[s], len(data[s]), eval_summary.died(data[s])) for s in names if data[s]], "all scripted")
# measured 2026-12-24 with the December build and three fresh seeds, start waves 8-30, only the tested role swapped
chart(OUT / "correction.png", "The December networks, measured fairly", "Share of test games in which the player dies, start waves 8–30. Lines: 95 % interval",
      [("All scripted", 288, .42), ("Vampires v2 as reported", 208, .88), ("Vampires v2 with the bottle cooldown", 144, .21), ("Partner v10", 280, .57)], "all scripted")

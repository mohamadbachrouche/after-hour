# Draws the ML result charts for docs/ML_RESULTS.md from the training logs in ml/results (git-ignored):
#   docs/ml/learning_curves.png  - partner versions (mean reward) and the vampire team (group reward) over steps
#   docs/ml/evaluation.png       - player deaths and partner kills per setup (one long evaluation)
# Run: uv run --with matplotlib python tools/ml/plot_results.py <eval folder>
import pathlib, re
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

ROOT = pathlib.Path(__file__).resolve().parents[2]
RES = ROOT / "ml/results"
OUT = ROOT / "docs/ml"
OUT.mkdir(parents=True, exist_ok=True)
INK, MUTED, GRID = "#1d1b24", "#6b6780", "#e7e3f0"
COLORS = {"v1": "#b9b4c9", "v2": "#8f86b3", "v3": "#4b2fa0", "v4": "#e6359b", "v5": "#f2a541", "v6": "#1aa179", "v7": "#0b6e4f", "v8": "#2f80ed", "v9": "#9bbcf2", "v10": "#1d1b24", "v11": "#a8a4b3", "vamp": "#c0392b", "vamp2": "#7a1f1f"}


def curve(files, key):
    """(steps in millions, value) pairs from one or more mlagents-learn logs, in step order."""
    pts = {}
    for f in files:
        p = RES / f
        if not p.exists():
            continue
        for line in p.read_text(errors="ignore").splitlines():
            m = re.search(r"Step: (\d+).*?" + key + r": (-?\d+\.\d+)", line)
            if m:
                pts[int(m.group(1))] = float(m.group(2))
    xs = sorted(pts)
    return [x / 1e6 for x in xs], [pts[x] for x in xs]


def smooth(ys, n=15):
    out, acc = [], []
    for y in ys:
        acc.append(y); acc = acc[-n:]
        out.append(sum(acc) / len(acc))
    return out


def style(ax, title, xlabel, ylabel):
    ax.set_title(title, color=INK, fontsize=11, loc="left", fontweight="bold")
    ax.set_xlabel(xlabel, color=MUTED); ax.set_ylabel(ylabel, color=MUTED)
    ax.grid(True, color=GRID, linewidth=0.8); ax.set_axisbelow(True)
    for s in ("top", "right"):
        ax.spines[s].set_visible(False)
    for s in ("left", "bottom"):
        ax.spines[s].set_color(GRID)
    ax.tick_params(colors=MUTED)


# ---- learning curves
fig, (a1, a2) = plt.subplots(1, 2, figsize=(12, 5.6), dpi=150)
runs = [("v1", ["partner_main.out"], "v1: from scratch, paid any team kill"),
        ("v2", ["partner_v2.out"], "v2: from scratch, own kills (reward v2)"),
        ("v3", ["partner_v3.out", "partner_v3b.out"], "v3: copies the script first, then RL"),
        ("v4", ["partner_v4.out"], "v4: v3 + protect the player more (reward v3)"),
        ("v5", ["partner_v5.out"], "v5: v4 + GAIL + slots per hero (worse than v4)"),
        ("v6", ["partner_v6.out"], "v6: new inputs (threats to the player) + protection reward"),
        ("v7", ["partner_v7.out"], "v7: v6 + stronger protection reward"),
        ("v8", ["partner_v8.out"], "v8: v6 + stay close to the player"),
        ("v9", ["partner_v9.out"], "v9: v8 + pulled even closer"),
        ("v10", ["partner_v10.out"], "v10: v8 + stand where the script stands (best)"),
        ("v11", ["partner_v11.out"], "v11: v10 + 8 M (same reward level, game worse)")]
for key, files, label in runs:
    x, y = curve(files, "Mean Reward")
    if x:
        a1.plot(x, smooth(y), color=COLORS[key], linewidth=2, label=label)
style(a1, "Partner: mean reward per episode", "training steps (millions)", "reward (smoothed)")
a1.legend(frameon=False, fontsize=7.5, labelcolor=INK, loc="upper left", bbox_to_anchor=(0, -0.2), ncol=2)
a1.set_xlabel("training steps (millions)\nrewards are not comparable across versions: each version changed the reward", color=MUTED, fontsize=8)
x, y = curve(["vampire_main.out"], "Group Reward")
x, y = x[5:], y[5:]   # the first summaries cover only a handful of team episodes
a2.plot(x, smooth(y, 25), color=COLORS["vamp"], linewidth=2, label="team v1 (no attack slots, vs partner v1)")
x2, y2 = curve(["vampire_v2.out"], "Group Reward")
if x2:
    a2.plot(x2[5:], smooth(y2[5:], 25), color=COLORS["vamp2"], linewidth=2, label="team v2 (attack slots, vs partner v4)")
style(a2, "Vampire team: shared reward per team episode", "training steps (millions)", "group reward (smoothed)")
a2.legend(frameon=False, fontsize=7.5, labelcolor=INK, loc="upper left", bbox_to_anchor=(0, -0.2))
fig.tight_layout()
fig.savefig(OUT / "learning_curves.png")
print("wrote", OUT / "learning_curves.png")


# ---- evaluation (long runs: summary.md tables in ml/results/eval_*)
def table(path):
    rows = {}
    for line in path.read_text().splitlines():
        m = re.match(r"\| (\w+) \| (\d+) \| \d+ \((\d+) %\) \| ([\d.]+) \| ([\d.]+) \|", line)
        if m:
            rows[m.group(1)] = dict(eps=int(m.group(2)), deaths=int(m.group(3)), kills=float(m.group(5)))
    return rows

import sys
# argument: one evaluation folder (tools/ml/evaluate.sh), e.g.  plot_results.py eval_20261220_1720
base = table(RES / sys.argv[1] / "summary.md") if len(sys.argv) > 1 else {}
labels = [("scripted", "Scripted\n(today's game)", "#8f86b3"), ("partner_trained", "AI partner", COLORS["v4"]),
          ("vampires_trained", "AI vampires", COLORS["vamp"]), ("both_trained", "Both AI", COLORS["vamp2"])]
setups = [(name, base[key], col) for key, name, col in labels if key in base]
fig, (b1, b2) = plt.subplots(1, 2, figsize=(11, 3.8), dpi=150)
names = [s[0] for s in setups]
b1.bar(names, [s[1]["deaths"] for s in setups], color=[s[2] for s in setups], width=0.6)
for i, s in enumerate(setups):
    b1.text(i, s[1]["deaths"] + 1.5, f"{s[1]['deaths']} %", ha="center", color=INK, fontsize=9)
style(b1, "Player dies (share of episodes)", "", "%")
b1.grid(False, axis="x")
b1.set_ylim(0, 100)
b2.bar(names, [s[1]["kills"] for s in setups], color=[s[2] for s in setups], width=0.6)
for i, s in enumerate(setups):
    b2.text(i, s[1]["kills"] + 0.5, f"{s[1]['kills']:.1f}", ha="center", color=INK, fontsize=9)
style(b2, "Partner kills per episode", "", "kills")
b2.grid(False, axis="x")
fig.tight_layout()
fig.savefig(OUT / "evaluation.png")
print("wrote", OUT / "evaluation.png")

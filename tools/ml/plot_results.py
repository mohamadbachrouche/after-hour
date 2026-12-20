# Draws the ML result charts for docs/ML_RESULTS.md from the training logs in ml/results (git-ignored):
#   docs/ml/learning_curves.png  - partner versions (mean reward) and the vampire team (group reward) over steps
#   docs/ml/evaluation.png       - player deaths and partner kills per setup (long evaluations)
# Run: uv run --with matplotlib python tools/ml/plot_results.py <baseline eval folder> [<partner v4 eval folder>]
import pathlib, re
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

ROOT = pathlib.Path(__file__).resolve().parents[2]
RES = ROOT / "ml/results"
OUT = ROOT / "docs/ml"
OUT.mkdir(parents=True, exist_ok=True)
INK, MUTED, GRID = "#1d1b24", "#6b6780", "#e7e3f0"
COLORS = {"v1": "#b9b4c9", "v2": "#8f86b3", "v3": "#4b2fa0", "v4": "#e6359b", "vamp": "#c0392b"}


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
fig, (a1, a2) = plt.subplots(1, 2, figsize=(11, 4.2), dpi=150)
runs = [("v1", ["partner_main.out"], "v1: from scratch, paid any team kill"),
        ("v2", ["partner_v2.out"], "v2: from scratch, own kills (reward v2)"),
        ("v3", ["partner_v3.out", "partner_v3b.out"], "v3: copies the script first, then RL"),
        ("v4", ["partner_v4.out"], "v4: v3 + protect the player more (reward v3)")]
for key, files, label in runs:
    x, y = curve(files, "Mean Reward")
    if x:
        a1.plot(x, smooth(y), color=COLORS[key], linewidth=2, label=label)
style(a1, "Partner: mean reward per episode", "training steps (millions)", "reward (smoothed)")
a1.legend(frameon=False, fontsize=8, labelcolor=INK)
a1.text(0.99, 0.02, "rewards are not comparable across versions\n(each version changed the reward)", transform=a1.transAxes,
        ha="right", va="bottom", fontsize=7, color=MUTED)
x, y = curve(["vampire_main.out"], "Group Reward")
x, y = x[5:], y[5:]   # the first summaries cover only a handful of team episodes
a2.plot(x, smooth(y, 25), color=COLORS["vamp"], linewidth=2, label="vampire team (MA-POCA)")
style(a2, "Vampire team: shared reward per team episode", "training steps (millions)", "group reward (smoothed)")
a2.legend(frameon=False, fontsize=8, labelcolor=INK)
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
# arguments: the evaluation folder of the baseline (scripted, partner v3, trained vampires) and optionally the one
# with partner v4, e.g.  plot_results.py eval_20261220_0459 eval_20261220_1130
base = table(RES / sys.argv[1] / "summary.md") if len(sys.argv) > 1 else {}
setups = []
if base:
    setups += [("Scripted\n(today's game)", base["scripted"], "#8f86b3"),
               ("Partner v3", base["partner_trained"], COLORS["v3"])]
if len(sys.argv) > 2:
    setups.append(("Partner v4", table(RES / sys.argv[2] / "summary.md")["partner_trained"], COLORS["v4"]))
if base:
    setups.append(("Trained vampires\n(scripted partner)", base["vampires_trained"], COLORS["vamp"]))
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

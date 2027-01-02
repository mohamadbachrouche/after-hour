#!/usr/bin/env python3
"""Reinforcement learning (PPO) for the partner or the vampire team in the headless simulator, without Unity and ML-Agents.

  python tools/headless/train.py partner|vampire <out dir> [--rounds 100] [--minutes 9] [--init file.bytes]     (needs jax, run from the repo root)

Starts as a copy of the script (or from --init), learns with the rewards of partner_reward.json / vampire_reward.json, and can be stopped and started again (state.pkl).
All random numbers come from fixed seeds and the length is a number of rounds, so an uninterrupted run gives the same network again (reproduce.sh).
The first rounds only train the critic, so that the good starting policy is not destroyed by random advantages.
Result: <out dir>/<role>.bytes. Judge it only by test games (modes net: and vnet:), not by its reward."""
import argparse, os, pickle, struct, subprocess, time
import numpy as np, jax, jax.numpy as jnp

ap = argparse.ArgumentParser()
ap.add_argument("role", choices=["partner", "vampire"]); ap.add_argument("out"); ap.add_argument("--init", help="start from this .bytes instead of copying the script")
ap.add_argument("--rounds", type=int, default=100, help="stop after this many rounds in total"); ap.add_argument("--minutes", type=float, default=1e9, help="pause earlier; the same command continues")
ap.add_argument("--player", choices=["bot", "human"], default="bot", help="vampire: simple bot in 3-wave games, or the human-like player in complete runs (--per-arena = simulated seconds per round)")
ap.add_argument("--arenas", type=int, default=64); ap.add_argument("--per-arena", type=int, default=4)
ap.add_argument("--gamma", type=float, default=0.99); ap.add_argument("--lam", type=float, default=0.95)
ap.add_argument("--lr", type=float, default=1e-4); ap.add_argument("--epochs", type=int, default=4); ap.add_argument("--batch", type=int, default=4096)
ap.add_argument("--max-decisions", type=int, default=250_000, help="per pass over a round; late waves give far more than needed"); ap.add_argument("--clip", type=float, default=0.2); ap.add_argument("--kl", type=float, default=0.02); ap.add_argument("--ent", type=float, default=0.001)
ap.add_argument("--sigma", type=float, default=0.5, help="starting exploration: how far from the chosen spot (1 = 60 px)"); ap.add_argument("--warmup", type=int, default=4); ap.add_argument("--orders", type=float, default=0.25)
ap.add_argument("--seed", type=int, default=5_000_000); ap.add_argument("--rewards", help="default: tools/headless/<role>_reward.json")
a = ap.parse_args(); a.rewards = a.rewards or f"tools/headless/{a.role}_reward.json"; VAMP = a.role == "vampire"; os.makedirs(a.out, exist_ok=True); STATE = os.path.join(a.out, "state.pkl"); NET = os.path.join(a.out, a.role + ".bytes")
OBS, CAND = (58, 2) if VAMP else (130, 11); W = OBS + 6   # floats per decision: obs, where to stand (2), target, allowed targets (bits), log probability, reward


def read_net(path):
    d = open(path, "rb").read(); _, ni, w, nh, nc, nb = struct.unpack("<6i", d[:24]); x = np.frombuffer(d, "<f4", offset=24).copy(); i = 0
    def take(*s):
        nonlocal i; n = int(np.prod(s)); v = x[i:i + n].reshape(s); i += n; return v
    mean, inv = take(ni), take(ni); L = []
    for l in range(nh): L.append((take(w, ni if l == 0 else w), take(w)))
    return mean, inv, L + [(take(nc, w), take(nc)), (take(nb, w), take(nb))]


def write_net(path, L):
    with open(path + ".tmp", "wb") as f:
        f.write(struct.pack("<6i", 0x31544E41, OBS, L[0][0].shape[0], len(L) - 2, 2, CAND)); f.write(mean.tobytes() + inv.tobytes())
        for w, b in L: f.write(np.asarray(w, "<f4").tobytes() + np.asarray(b, "<f4").tobytes())
    os.replace(path + ".tmp", path)


bits = lambda v: (v.astype("i4")[:, None] >> np.arange(CAND) & 1).astype(bool)
mean = inv = np.zeros(OBS, "f4")
rng = np.random.default_rng(0)
body = lambda L, x: [x := jax.nn.swish(x @ w.T + b) for w, b in L][-1]
norm = lambda o: np.clip((o - mean) * inv, -5, 5)


def policy(p, x):
    h = body(p["net"][:-2], x); (w1, b1), (w2, b2) = p["net"][-2:]
    return h @ w1.T + b1, h @ w2.T + b2


def value(v, x): return (body(v[:-1], x) @ v[-1][0].T + v[-1][1])[:, 0]


def logp(p, x, act, but, mask):
    mu, lg = policy(p, x); s = jnp.exp(p["ls"]); lb = jax.nn.log_softmax(jnp.where(mask, lg, -1e9))
    lp = (-0.5 * ((act - mu) / s) ** 2 - p["ls"] - 0.9189385).sum(1) + jnp.take_along_axis(lb, but[:, None], 1)[:, 0]
    return lp, p["ls"].sum() - (jnp.exp(lb) * jnp.where(mask, lb, 0)).sum(1).mean()


def loss(q, b, pol):
    x, act, but, mask, old, adv, ret = b
    vl = ((value(q["v"], x) - ret) ** 2).mean(); lp, ent = logp(q["p"], x, act, but, mask); r = jnp.exp(lp - old)
    pl = -jnp.minimum(r * adv, jnp.clip(r, 1 - a.clip, 1 + a.clip) * adv).mean()
    return vl + pol * (pl - a.ent * ent), (vl, ((r - 1) - (lp - old)).mean())


@jax.jit
def step(q, m, s, t, b, pol):
    (_, aux), g = jax.value_and_grad(loss, has_aux=True)(q, b, pol)
    gn = jnp.sqrt(sum((x ** 2).sum() for x in jax.tree.leaves(g))); g = jax.tree.map(lambda x: x * jnp.minimum(1, 1.0 / (gn + 1e-8)), g)
    m = jax.tree.map(lambda m, g: 0.9 * m + 0.1 * g, m, g); s = jax.tree.map(lambda s, g: 0.999 * s + 0.001 * g * g, s, g)
    up = jax.tree.map(lambda m, s: a.lr * (m / (1 - 0.9 ** t)) / (jnp.sqrt(s / (1 - 0.999 ** t)) + 1e-8), m, s)
    new = jax.tree.map(lambda q, u: q - u, q, up); new["p"] = jax.tree.map(lambda n, o: jnp.where(pol > 0, n, o), new["p"], q["p"])
    return new, m, s, aux


vf = jax.jit(value)
if os.path.exists(STATE): q, m, s, t, it, games, scale, mean, inv = pickle.load(open(STATE, "rb"))
else:
    k = lambda o, i, g=1.0: (rng.normal(0, g / np.sqrt(i), (o, i)).astype("f4"), np.zeros(o, "f4"))
    if a.init: mean, inv, start = read_net(a.init)
    else: start = [k(256, OBS, 1.4), k(256, 256, 1.4), k(2, 256, 0.1), k(CAND, 256, 0.1)]
    q = {"p": {"net": start, "ls": np.full(2, np.log(a.sigma), "f4")}, "v": [k(256, OBS, 1.4), k(256, 256, 1.4), k(1, 256, 0.1)]}
    m = s = jax.tree.map(np.zeros_like, q); t = it = games = 0; scale = None
proc = subprocess.Popen([os.environ.get("AH_SIM", "tools/headless/out") + "/AfterHour.Headless", "rollout_vampire" if VAMP else "rollout", str(a.arenas), str(a.seed + games * 13), str(a.orders), a.player], stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)
assert proc.stdout.readline().strip() == "ready"; t0 = time.time(); BIN = os.path.join(a.out, "roll.bin")


def play(net, sig, n):
    proc.stdin.write(f"{net} {sig} {n} {BIN} {a.rewards}\n"); proc.stdin.flush(); assert proc.stdout.readline().strip() == "ok"
    d = np.fromfile(BIN, "<f4"); di = d.view("<i4"); i = 1; parts, tr = [], []
    for _ in range(di[0]):
        T, dead = di[i], di[i + 1]; stat = d[i + 2:i + 6]; last = d[i + 6:i + 6 + OBS]; i += 6 + OBS
        parts.append(d[i:i + T * W].reshape(T, W)); i += T * W; tr.append((T, dead, stat, last))
    return parts, tr


@jax.jit
def clone_step(net, m, s, t, lr, x, act, but, mask):
    def f(net):
        g, lg = policy({"net": net}, x); lb = jax.nn.log_softmax(jnp.where(mask, lg, -1e9)); ok = but >= 0
        return ((g - act) ** 2).sum(1).mean() - (jnp.take_along_axis(lb, jnp.maximum(but, 0)[:, None], 1)[:, 0] * ok).mean()
    l, g = jax.value_and_grad(f)(net); m = jax.tree.map(lambda m, g: 0.9 * m + 0.1 * g, m, g); s = jax.tree.map(lambda s, g: 0.999 * s + 0.001 * g * g, s, g)
    return jax.tree.map(lambda n, m, s: n - lr * (m / (1 - 0.9 ** t)) / (jnp.sqrt(s / (1 - 0.999 ** t)) + 1e-8), net, m, s), m, s, l


if it == 0 and not a.init:   # first the network copies the script (where it walks, whom it shoots), then it learns on its own
    D = np.concatenate(play("teacher", "0", (a.per_arena if a.player == "human" else 1) if VAMP else 8)[0]); mean = D[:, :OBS].mean(0); inv = 1 / np.sqrt(D[:, :OBS].var(0) + 1e-3); X = norm(D[:, :OBS]); net = q["p"]["net"]; cm = cs = jax.tree.map(np.zeros_like, net)
    for u in range(1, 4001):
        b = rng.integers(0, len(X), 1024); net, cm, cs, l = clone_step(net, cm, cs, u, 1e-3 * (1 - u / 4001), X[b], D[b, OBS:OBS + 2], D[b, OBS + 2].astype("i4"), bits(D[b, OBS + 3]))
    q["p"]["net"] = jax.tree.map(np.asarray, net); print(f"copied the script from {len(X)} decisions, error {float(l):.3f}, {time.time() - t0:.0f} s", flush=True)
if VAMP: mean, inv = np.array(mean), np.array(inv); mean[53], inv[53] = 0.5, 10.0   # difficulty 0..1 -> -5..5; it is constant while copying, so its spread says nothing (inputs are cut off at 5)
if it == 0: write_net(os.path.join(a.out, "copy.bytes"), q["p"]["net"])
write_net(NET, q["p"]["net"])
while it < a.rounds and time.time() - t0 < a.minutes * 60:
    c0 = time.time(); sig = ",".join(f"{x:.5f}" for x in np.exp(np.asarray(q["p"]["ls"])))
    parts, tr = play(NET, sig, a.per_arena)
    c1 = time.time(); D = np.concatenate(parts); X = np.asarray(norm(D[:, :OBS])); R = D[:, OBS + 5]
    ret0 = np.array([p[:, OBS + 5].sum() for p in parts])
    if scale is None:
        g = []   # fixed reward scale: spread of the discounted returns in the first round
        for p in parts:
            z = 0.0
            for r in p[::-1, OBS + 5]: z = r + a.gamma * z; g.append(z)
        scale = float(np.std(g))
    pad = np.concatenate([X, np.zeros((-len(X) % 65536, OBS), "f4")]); V = np.concatenate([np.asarray(vf(q["v"], pad[j:j + 65536])) for j in range(0, len(pad), 65536)])[:len(X)]
    VL = np.asarray(vf(q["v"], np.asarray(norm(np.stack([z[3] for z in tr]))))); adv = np.zeros(len(X), "f4"); j = 0
    for n, (T, dead, _, _) in enumerate(tr):
        nxt, z = (0.0 if dead else VL[n]), 0.0
        for u in range(j + T - 1, j - 1, -1): dl = R[u] / scale + a.gamma * nxt - V[u]; z = dl + a.gamma * a.lam * z; adv[u] = z; nxt = V[u]
        j += T
    ret = adv + V; ev = 1 - np.var(ret - V) / np.var(ret); A = (adv - adv.mean()) / (adv.std() + 1e-8); act, but, mk, old = D[:, OBS:OBS + 2], D[:, OBS + 2].astype("i4"), bits(D[:, OBS + 3]), D[:, OBS + 4]
    pol = 0.0 if it < a.warmup else 1.0; kl = 0.0
    if it == a.warmup: m, s, t = jax.tree.map(np.zeros_like, m), jax.tree.map(np.zeros_like, s), 0
    for e in range(a.epochs):
        ix = rng.permutation(len(X))[:a.max_decisions]; ks = []
        for j in range(0, len(ix) - a.batch + 1, a.batch):
            b = ix[j:j + a.batch]; t += 1; q, m, s, (vl, kk) = step(q, m, s, t, (X[b], act[b], but[b], mk[b], old[b], A[b], ret[b]), pol); ks.append(float(kk))
        kl = np.mean(ks)
        if kl > a.kl: break
    it += 1; games += a.arenas * a.per_arena; S = np.stack([z[2] for z in tr]); write_net(NET, q["p"]["net"])
    pickle.dump((jax.tree.map(np.asarray, q), jax.tree.map(np.asarray, m), jax.tree.map(np.asarray, s), t, it, games, scale, mean, inv), open(STATE, "wb"))
    if it % 20 == 0: write_net(os.path.join(a.out, f"g{games}.bytes"), q["p"]["net"])
    if VAMP:   # hits on the player per vampire and minute of life, by difficulty
        h = lambda lo, hi: 60 * S[(S[:, 3] >= lo) & (S[:, 3] < hi), 1].sum() / S[(S[:, 3] >= lo) & (S[:, 3] < hi), 2].sum()
        print(f"round {it} games {games} reward {ret0.mean():.2f} damage easy {h(0, .33):.2f} middle {h(.33, .67):.2f} hard {h(.67, 1.1):.2f} life {S[:, 2].mean():.1f} s | {len(X)} decisions kl {kl:.4f} epochs {e + 1} critic {ev:.2f} sigma {np.exp(np.asarray(q['p']['ls'])).round(2)} | play {c1 - c0:.0f} s learn {time.time() - c1:.0f} s", flush=True); continue
    print(f"round {it} games {games} reward {ret0.mean():.2f} dies {100 * S[:, 0].mean():.0f} % kills {S[:, 1].mean():.1f} hp lost {S[:, 2].mean():.0f} | kl {kl:.4f} epochs {e + 1} critic {ev:.2f} sigma {np.exp(np.asarray(q['p']['ls'])).round(2)} | play {c1 - c0:.0f} s learn {time.time() - c1:.0f} s", flush=True)
proc.stdin.close(); proc.wait()

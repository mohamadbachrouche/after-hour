#!/usr/bin/env python3
"""Imitation: trains an After Hour network to do what the scripted brain does, from teacher logs (TeacherLog.cs).

  ~/.afterhour-ml/venv/bin/python tools/ml/clone.py partner|vampire <run-id> <log dir> [<log dir> ...] [--steps 30000] [--seed 0] [--init run-id]

Same network as the RL trainer (ml/config/<role>.yaml), saved as an ML-Agents checkpoint in ml/results/<run-id>, so
`train.sh <role> <new run> --init=<run-id>` can continue with RL, plus the .onnx for the game.
ML-Agents divides continuous outputs by 3 (AgentAction.to_action_tuple), so the targets are 3 x the teacher's action. Its own
behavioural cloning forgets that: agents trained with it moved at a third of the intended speed.

Repeatable: the length is a number of steps (not minutes) and all random numbers come from --seed. The accuracy is measured on whole
log files (arenas) that are not trained on: neighbouring decisions of one game are nearly the same, so a split by single decisions
would only test the memory."""
import argparse, glob, math, os, sys, time
import numpy as np, torch, yaml
from mlagents_envs.base_env import ActionSpec, BehaviorSpec, DimensionProperty, ObservationSpec, ObservationType
from mlagents.trainers.policy.torch_policy import TorchPolicy
from mlagents.trainers.settings import NetworkSettings
from mlagents.trainers.torch_entities.action_log_probs import ActionLogProbs  # noqa: F401 (checks the install)
from mlagents.trainers.torch_entities.model_serialization import ModelSerializer
from mlagents.trainers.torch_entities.networks import SimpleActor

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ROLES = {"partner": ("AfterHourPartner", 4, (2,)), "vampire": ("AfterHourVampire", 2, (2,))}
SCALE = 3.0


def split(files, rng):
    """(held-out files, training files): every tenth file, at least one, is kept away from training"""
    assert len(files) >= 2, "needs at least two log files (arenas), one of them only for the test"
    ix = rng.permutation(len(files)); n = max(1, len(files) // 10)
    return [files[i] for i in sorted(ix[:n])], [files[i] for i in sorted(ix[n:])]


def load(files, width, rng, most):
    parts = []
    for f in files:
        x = np.fromfile(f, dtype=np.float32); parts.append(x[: len(x) // width * width].reshape(-1, width))
    data = np.concatenate(parts); rng.shuffle(data)
    return torch.from_numpy(data[:most])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("role", choices=ROLES); ap.add_argument("run"); ap.add_argument("logs", nargs="+")
    ap.add_argument("--steps", type=int, default=30_000); ap.add_argument("--seed", type=int, default=0); ap.add_argument("--obs", type=int, required=True)
    ap.add_argument("--init"); ap.add_argument("--sigma", type=float, default=0.45, help="exploration noise left for RL")
    ap.add_argument("--max-samples", type=int, default=3_000_000)
    a = ap.parse_args()
    name, nc, branches = ROLES[a.role]
    width = a.obs + nc + len(branches)
    files = [f for d in a.logs for f in sorted(glob.glob(os.path.join(d, name + "_*.bin")))]
    rng = np.random.default_rng(a.seed); torch.manual_seed(a.seed)
    held, train = split(files, rng)
    val, tr = load(held, width, rng, 50_000), load(train, width, rng, a.max_samples)
    assert tr[:, : a.obs].abs().max() < 1.01, "wrong --obs size (observations must lie in -1..1)"
    print(f"{len(tr)} samples from {len(train)} files, tested on {len(val)} samples from {len(held)} other files, {a.obs} inputs", flush=True)

    torch.set_num_threads(6)
    spec = BehaviorSpec([ObservationSpec((a.obs,), (DimensionProperty.NONE,), ObservationType.DEFAULT, "VectorSensor_size%d" % a.obs)], ActionSpec(nc, branches))
    net = NetworkSettings(normalize=True, hidden_units=256, num_layers=2)
    policy = TorchPolicy(0, spec, net, SimpleActor, {"conditional_sigma": False, "tanh_squash": False})
    actor = policy.actor
    if a.init:
        actor.load_state_dict(torch.load(os.path.join(ROOT, "ml/results", a.init, name, "checkpoint.pt"))["Policy"])
    # fixed input statistics from the data (the RL trainer continues from them)
    norm = actor.network_body.observation_encoder.processors[0].normalizer
    steps = 1_000_000.0
    norm.normalization_steps.fill_(int(steps)); norm.running_mean.copy_(tr[:, : a.obs].mean(0))
    norm.running_variance.copy_((tr[:, : a.obs].var(0) + 1e-3) * (steps + 1))
    am = actor.action_model
    mu, disc = am._continuous_distribution.mu, am._discrete_distribution.branches[0]

    def loss_of(b):
        enc, _ = actor.network_body([b[:, : a.obs]], memories=None, sequence_length=1)
        m, t = mu(enc), b[:, a.obs: a.obs + nc]
        move = ((m[:, :2] / SCALE - t[:, :2]) ** 2).sum(1).mean()
        d = b[:, a.obs + nc].long()
        ce = torch.nn.functional.cross_entropy(disc(enc), d)
        out = [move, ce]
        aim = torch.zeros(())
        if nc == 4:  # aim is a direction and only matters while shooting
            fire = (d == 1).float()
            aim = (((m[:, 2:4] / SCALE - t[:, 2:4]) ** 2).sum(1) * (0.1 + fire)).mean()
        return move + ce + 2 * aim, m, out

    params = [p for n, p in actor.named_parameters() if "log_sigma" not in n]
    opt = torch.optim.Adam(params, lr=1e-3)
    t0, bs = time.time(), 2048
    for step in range(1, a.steps + 1):
        for g in opt.param_groups: g["lr"] = 1e-3 * 0.5 * (1 + math.cos(math.pi * step / a.steps)) + 1e-5
        b = tr[torch.randint(0, len(tr), (bs,))]
        l, _, _ = loss_of(b); opt.zero_grad(); l.backward(); opt.step()
        if step % 3000 == 0:
            with torch.no_grad(): v = loss_of(val)[0]
            print(f"  {time.time() - t0:4.0f} s step {step} train {l.item():.4f} val {v.item():.4f}", flush=True)
    with torch.no_grad():
        _, m, (move, ce) = loss_of(val)
        t = val[:, a.obs: a.obs + nc]; mv = (m[:, :2] / SCALE).clamp(-1, 1)
        moving = t[:, :2].norm(dim=1) > 0.3
        ang = lambda x, y: torch.rad2deg(torch.acos(torch.nn.functional.cosine_similarity(x, y).clamp(-1, 1)))
        print(f"held-out: move error {ang(mv[moving], t[moving, :2]).median():.1f} deg (median), speed {mv[moving].norm(dim=1).mean():.2f} vs {t[moving, :2].norm(dim=1).mean():.2f}")
        enc, _ = actor.network_body([val[:, : a.obs]], memories=None, sequence_length=1)
        d = val[:, a.obs + nc]; print(f"button right in {100 * (disc(enc).argmax(1) == d).float().mean():.1f} % (pressed {100 * d.mean():.1f} %)")
        if nc == 4: print(f"aim error while shooting {ang(m[d == 1, 2:4], t[d == 1, 2:4]).median():.1f} deg (median)")
        am._continuous_distribution.log_sigma.fill_(math.log(a.sigma))
    out = os.path.join(ROOT, "ml/results", a.run); os.makedirs(os.path.join(out, name), exist_ok=True)
    policy.set_step(0)
    torch.save({"Policy": actor.state_dict(), "global_step": policy.global_step.state_dict()}, os.path.join(out, name, "checkpoint.pt"))
    ModelSerializer(policy).export_policy_model(os.path.join(out, name))
    print("saved", os.path.join(out, name + ".onnx"))


if __name__ == "__main__":
    main()

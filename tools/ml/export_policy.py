#!/usr/bin/env python3
"""Puts a trained network into the game: writes the weights for PolicyNet.cs, copies the .onnx and a small test file.

  ~/.afterhour-ml/venv/bin/python tools/ml/export_policy.py partner|vampire <run-id> [--checkpoint 1500000] [--root <project copy>]

Outputs (below --root, default the repo): Assets/_Project/Resources/ML/AfterHour<Role>.bytes (used by the game),
Assets/_Project/ML/Models/AfterHour<Role>.onnx (same network for ML-Agents), Tests/EditMode/Data/PolicyNet_<Role>.json (inputs
and the .onnx outputs; PolicyNetTests checks that PolicyNet gives the same answers)."""
import argparse, glob, json, os, re, shutil, struct, tempfile
import numpy as np, onnx, onnx.utils, torch
from onnx.reference import ReferenceEvaluator

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ROLES = {"partner": "AfterHourPartner", "vampire": "AfterHourVampire"}
ap = argparse.ArgumentParser()
ap.add_argument("role", choices=ROLES); ap.add_argument("run"); ap.add_argument("--checkpoint", type=int); ap.add_argument("--root", default=REPO)
ap.add_argument("--out", help="only write the .bytes into this folder (evaluate.sh with AH_POLICY_DIR)")
a = ap.parse_args()
name = ROLES[a.role]; run = os.path.join(REPO, "ml/results", a.run)
pt, ox = os.path.join(run, name, "checkpoint.pt"), os.path.join(run, name + ".onnx")
if a.checkpoint:   # the saved checkpoint closest to that step
    steps = {int(re.search(r"-(\d+)\.pt$", f).group(1)): f for f in glob.glob(os.path.join(run, name, name + "-*.pt"))}
    pt = steps[min(steps, key=lambda s: abs(s - a.checkpoint))]; ox = pt[:-3] + ".onnx"
sd = {k: v.numpy().astype("<f4") for k, v in torch.load(pt, map_location="cpu")["Policy"].items()}
get = lambda end: next(v for k, v in sd.items() if k.endswith(end))
mean, var, n = get("normalizer.running_mean"), get("normalizer.running_variance"), get("normalizer.normalization_steps")
hidden = sorted(k[:-7] for k in sd if "seq_layers" in k and k.endswith(".weight"))
layers = [(sd[k + ".weight"], sd[k + ".bias"]) for k in hidden]
layers += [(get("_continuous_distribution.mu.weight"), get("_continuous_distribution.mu.bias")), (get("branches.0.weight"), get("branches.0.bias"))]
folder = a.out or os.path.join(a.root, "Assets/_Project/Resources/ML"); os.makedirs(folder, exist_ok=True)
out = os.path.join(folder, name + ".bytes")
with open(out, "wb") as f:
    f.write(struct.pack("<6i", 0x31544E41, len(mean), layers[0][0].shape[0], len(hidden), layers[-2][0].shape[0], layers[-1][0].shape[0]))
    f.write(mean.tobytes()); f.write((1 / np.sqrt(var / n)).astype("<f4").tobytes())
    for w, b in layers: f.write(w.tobytes()); f.write(b.tobytes())
if a.out:
    print("wrote", out, "from", os.path.relpath(pt, REPO)); raise SystemExit
shutil.copy(ox, os.path.join(a.root, "Assets/_Project/ML/Models", name + ".onnx"))
# only the "best action" half of the model: the sampling half uses random operators the reference evaluator does not have
names = cn, dn = "deterministic_continuous_actions", "deterministic_discrete_actions"
with tempfile.TemporaryDirectory() as tmp:
    onnx.utils.extract_model(ox, os.path.join(tmp, "m.onnx"), ["obs_0", "action_masks"], list(names))
    ev = ReferenceEvaluator(os.path.join(tmp, "m.onnx"))
rng = np.random.default_rng(1); cases = []
for i in range(24):
    x = np.clip(rng.normal(0, 0.6, (1, len(mean))), -1, 1).astype(np.float32); mask = np.array([[1.0, float(i % 3 != 0)]], np.float32)
    r = dict(zip(names, ev.run(None, {"obs_0": x, "action_masks": mask})))
    cases.append({"obs": [float(v) for v in x[0]], "mayPress": bool(mask[0, 1]), "continuous": [float(v) for v in r[cn][0]], "button": int(np.ravel(r[dn])[0])})
data = os.path.join(a.root, "Assets/_Project/Tests/EditMode/Data"); os.makedirs(data, exist_ok=True)
json.dump({"cases": cases}, open(os.path.join(data, f"PolicyNet_{name}.json"), "w"))
print("wrote", out, os.path.getsize(out) // 1024, "KB from", os.path.relpath(pt, REPO))

"""Render every SFX entry / variant of Philipp's window.SFX (reference/After_Hour.html) offline, code unchanged.

Per sound a fresh copy of the script runs against a fresh OfflineAudioContext (the original keeps its context in a
closure and schedules at ctx.currentTime, which stays 0 offline, so each sound needs its own instance).
Chain = the original one: voice -> master gain (BASE 0.4 * volume) -> DynamicsCompressor -> destination.
We render at volume 100 % (SFX.setVolume(1) -> master 0.4); the in-game default is user setting sfxVol 35 %.

Usage: uv run --with playwright --with numpy --with soundfile python tools/original/audio/render_sfx.py
"""
import json, re
import numpy as np
from playwright.sync_api import sync_playwright
from common import *

OUT = REPO / "Assets/_Project/Audio/Original"
LEN_SEC = 4.0
SILENCE = 1e-4          # trailing samples below this (-80 dB abs) are trimmed

DRIVER = r"""
async (a) => {
  window.__seed(a.seed);
  const off = new OfflineAudioContext(1, Math.ceil(a.sr * a.len), a.sr);
  off.resume = () => Promise.resolve();
  window.AudioContext = function () { return off; };
  new Function(a.code)();                                  // Philipp's script, unchanged
  window.SFX.init();
  window.SFX.setVolume(1);                                 // master = BASE 0.4 * 1.0
  if (a.variant) window.SFX.VAR[a.id][a.variant](); else window.SFX.play(a.id);
  const buf = await off.startRendering();
  const d = buf.getChannelData(0), out = [];
  const C = 1 << 19;
  for (let i = 0; i < d.length; i += C) { const u = new Uint8Array(d.slice(i, i + C).buffer); let s = ''; for (let j = 0; j < u.length; j += 0x8000) s += String.fromCharCode.apply(null, u.subarray(j, j + 0x8000)); out.push(btoa(s)); }
  return { d: out, choice: window.SFX.CHOICE, vars: Object.fromEntries(Object.entries(window.SFX.VAR).map(([k, v]) => [k, Object.keys(v)])) };
}
"""


def parse_source(code):
    """Names + per-entry source text of FX and VAR blocks (static analysis for the 'randomised' flags)."""
    fx_start = code.index("const FX = {")
    fx_end = code.index("\n  };", fx_start)
    fx = {}
    for m in re.finditer(r"^    (\w+)(?::| *,)(.*)$", code[fx_start:fx_end], re.M):
        fx[m.group(1)] = m.group(2)
    var_start = code.index("const VAR = {")
    var = {}
    cur = None
    for line in code[var_start:fx_start].split("\n"):
        m = re.match(r"^    (\w+): \{$", line)
        if m:
            cur = m.group(1); var[cur] = {}; continue
        m = re.match(r"^      (\w+): \(\) =>(.*)$", line)
        if m and cur:
            var[cur][m.group(1)] = m.group(2)
    return fx, var


def render_one(page, code, id_, variant, seed):
    r = page.evaluate(DRIVER, dict(code=code, id=id_, variant=variant, seed=seed, sr=SR, len=LEN_SEC))
    return b64_to_f32(r["d"]), r


def main():
    code, s, e = audio_script()
    fx, var = parse_source(code)
    (OUT / "Sfx").mkdir(parents=True, exist_ok=True)
    manifest = dict(
        source="reference/After_Hour.html lines %d-%d (audio script)" % (s, e), sampleRate=SR, channels=1,
        renderVolume=1.0, defaultUserVolumePercent=35, masterGain=0.4,
        gainNote="file = voice -> master(0.4) -> DynamicsCompressor, i.e. user volume 100 %. In game: gain 0.4*sfxVol/100 (default sfxVol 35). "
                 "Unity should play at sfxVol/100 (default 0.35).",
        minGapMs={"hit": 40, "crit": 40, "bosshit": 60, "dust": 50, "pfand": 35, "shatter": 60, "throw": 80, "pistol": 30},
        notDefined=["levelup"], sounds=[])
    notDefinedNote = "the game calls sfx('levelup') but SFX has no such entry: silent in the original"
    manifest["notDefinedNote"] = notDefinedNote
    page_args = dict()
    with sync_playwright() as pw:
        br = pw.chromium.launch()
        page = br.new_page(); page.set_default_timeout(300000)
        page.set_content("<html><body></body></html>"); page.evaluate(INIT_JS)
        jobs = []                                    # (name, id, variant|None, file, chosen)
        choice = None
        for i, (id_, src) in enumerate(fx.items()):
            jobs.append((id_, id_, None, id_, True))
        # variant sounds: first call reveals CHOICE
        _, r0 = render_one(page, code, "hit", None, 1)
        choice = r0["choice"]
        for id_, vs in var.items():
            for v in vs:
                chosen = choice.get(id_) == v
                jobs.append((id_, id_, v, id_ if chosen else f"{id_}__{v}", chosen))
        for idx, (name, id_, v, fname, chosen) in enumerate(jobs):
            seed = 1000 + idx
            data, _ = render_one(page, code, id_, v, seed)
            idxs = np.nonzero(np.abs(data) > SILENCE)[0]
            n = int(idxs[-1]) + 1 if len(idxs) else 0
            trimmed = data[:n + int(0.01 * SR)]       # 10 ms safety margin
            peak = float(np.abs(trimmed).max()) if n else 0.0
            rms = float(np.sqrt((trimmed ** 2).mean())) if n else 0.0
            src = (var[id_][v] if v else fx[id_])
            data2, _ = render_one(page, code, id_, v, seed + 7777)       # differs with seed?
            m = min(len(data), len(data2))
            differs = bool(np.abs(data[:m] - data2[:m]).max() > 1e-6)
            write_ogg(OUT / "Sfx" / f"{fname}.ogg", trimmed)
            manifest["sounds"].append(dict(
                name=name, variant=v, file=f"Sfx/{fname}.ogg", chosen=chosen,
                variantsOfName=list(var[id_].keys()) if id_ in var else [],
                durationSec=round(len(trimmed) / SR, 4), peak=round(peak, 5), rms=round(rms, 6),
                randomisedByR=("R()" in src), usesNoiseOffset=("noise(" in src),
                outputDiffersBetweenSeeds=differs, seed=seed,
                note=("random pitches/times via R(): 1 representative rendered with this seed" if "R()" in src else
                      ("noise phase random per call (Math.random start offset), imperceptible" if differs else "deterministic"))))
            print(f"{fname:22s} {len(trimmed)/SR:5.2f}s peak {peak:.3f} rms {rms:.4f} rand={'R()' in src} differs={differs}", flush=True)
        br.close()
    manifest["choice"] = choice
    (OUT / "sfx_manifest.json").write_text(json.dumps(manifest, indent=1))


if __name__ == "__main__":
    main()

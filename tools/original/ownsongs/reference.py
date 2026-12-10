"""Runs Philipp's own-songs analysis (ClubAudio.onsetEnvelope / highEnvelope / detectBpm / analyzeSections, copied
verbatim from reference/After_Hour.html) in headless Chromium and prints reference numbers for the C# EditMode tests.

  uv run --with playwright python tools/original/ownsongs/reference.py [--ogg path.ogg]

The synthetic signals are defined by tiny deterministic formulas (LCG noise) that Assets/_Project/Tests/EditMode/OwnSongsTests.cs
reproduces exactly, so both sides analyse the same samples. No HTTP server: page.set_content + evaluate only.
"""
import base64, json, pathlib, sys
from playwright.sync_api import sync_playwright

ROOT = pathlib.Path(__file__).resolve().parents[3]
HTML = (ROOT / "reference/After_Hour.html").read_text().split("\n")
# "// Onset-Verlauf" .. end of detectBpm (before "async function playNext")
start = next(i for i, l in enumerate(HTML) if "// Onset-Verlauf" in l)
end = next(i for i, l in enumerate(HTML) if "async function playNext" in l)
ANALYSIS = "\n".join(HTML[start:end])

SIGNALS = r"""
const SR = 22050;
function lcg(seed) { let x = seed >>> 0; return () => { x = (Math.imul(x, 1664525) + 1013904223) >>> 0; return x / 4294967296 * 2 - 1; }; }
// kick + off-beat hats at a fixed tempo
function clickTrack(bpm, seconds) {
  const n = Math.floor(seconds * SR), d = new Float32Array(n), rnd = lcg(12345), P = 60 / bpm;
  for (let i = 0; i < n; i++) {
    const t = i / SR, k = Math.floor(t / P), dt = t - k * P, h = t - (k + 0.5) * P;
    let v = 0;
    if (dt < 0.3) v += 0.8 * Math.sin(2 * Math.PI * 55 * dt) * Math.exp(-dt / 0.07);
    const nz = rnd();
    if (h >= 0 && h < 0.1) v += 0.15 * nz * Math.exp(-h / 0.02);
    d[i] = v;
  }
  return d;
}
// arrangement: [kind, bars]; groove/drop have kick+hats (drop adds a bass note), breakdown is a quiet pad, buildup a rising noise riser
function arrangement(bpm, parts) {
  const P = 60 / bpm, bar = P * 4;
  let total = 0; for (const p of parts) total += p[1];
  const n = Math.floor(total * bar * SR), d = new Float32Array(n), rnd = lcg(777);
  const ends = []; let acc = 0; for (const p of parts) { acc += p[1]; ends.push(acc); }
  for (let i = 0; i < n; i++) {
    const t = i / SR, b = Math.floor(t / bar);
    let pi = 0; while (pi < ends.length - 1 && b >= ends[pi]) pi++;
    const kind = parts[pi][0], pStart = pi ? ends[pi - 1] : 0, prog = Math.min(1, (t / bar - pStart) / parts[pi][1]);
    const k = Math.floor(t / P), dt = t - k * P, h = t - (k + 0.5) * P, nz = rnd();
    let v = 0;
    if (kind === 'groove' || kind === 'drop') {
      if (dt < 0.3) v += 0.8 * Math.sin(2 * Math.PI * 55 * dt) * Math.exp(-dt / 0.07);
      if (h >= 0 && h < 0.1) v += 0.15 * nz * Math.exp(-h / 0.02);
      v += 0.25 * Math.sin(2 * Math.PI * 80 * t);
    } else {
      v += 0.08 * Math.sin(2 * Math.PI * 440 * t);
      if (kind === 'buildup') v += (0.02 + 0.4 * prog * prog) * nz;
    }
    d[i] = v;
  }
  return d;
}
const PARTS = [['groove', 8], ['breakdown', 4], ['buildup', 4], ['drop', 8], ['groove', 8], ['breakdown', 4], ['buildup', 4], ['drop', 8]];
"""

RUN = r"""
async (args) => {
  const BPM = 150;
  eval(args.analysis + `
    window.__f = { onsetEnvelope, highEnvelope, analyzeSections, detectBpm };`);
  const out = {};
  const sum = (a) => { let s = 0; for (let i = 0; i < a.length; i++) s += a[i]; return s; };
  const run = async (name, buf) => {
    const bass = await window.__f.onsetEnvelope(buf);
    const r = window.__f.detectBpm(bass.on);
    const sec = window.__f.analyzeSections(bass.on, bass.env, await window.__f.highEnvelope(buf), r.bpm, r.phase);
    out[name] = { bpm: r.bpm, phase: r.phase, n: sec.n,
      kinds: sec.kind.map(k => k === 'normal' ? 'n' : k === 'breakdown' ? 'B' : k === 'buildup' ? 'U' : 'D').join(''),
      drops: Array.from(sec.drops).sort((a, b) => a - b),
      buStart: Array.from(sec.buStart), buLen: Array.from(sec.buLen),
      onLen: bass.on.length, onSum: sum(bass.on), envSum: sum(bass.env) };
  };
  const mk = (d, sr) => { const b = new AudioBuffer({ length: d.length, sampleRate: sr, numberOfChannels: 1 }); b.copyToChannel(d, 0); return b; };
  for (const bpm of [128, 140, 174]) await run('click' + bpm, mk(clickTrack(bpm, 60), SR));
  await run('arr128', mk(arrangement(128, PARTS), SR));
  if (args.ogg) {
    const bin = Uint8Array.from(atob(args.ogg), c => c.charCodeAt(0));
    const ctx = new AudioContext();
    const buf = await ctx.decodeAudioData(bin.buffer);
    await run('ogg', buf);
    out.oggInfo = { sr: buf.sampleRate, ch: buf.numberOfChannels, len: buf.length };
  }
  return out;
}
"""


def main():
    ogg = None
    if "--ogg" in sys.argv:
        ogg = base64.b64encode(pathlib.Path(sys.argv[sys.argv.index("--ogg") + 1]).read_bytes()).decode()
    with sync_playwright() as pw:
        br = pw.chromium.launch(args=["--autoplay-policy=no-user-gesture-required"])
        page = br.new_page()
        page.set_content("<html><body></body></html>")
        page.add_script_tag(content=SIGNALS)
        res = page.evaluate(RUN, {"analysis": ANALYSIS, "ogg": ogg})
        br.close()
    print(json.dumps(res, indent=1))


main()

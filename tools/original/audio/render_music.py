"""Render Philipp's music tracks (reference/After_Hour.html) offline, unchanged code, same bus chain as ClubAudio.

Trick: ClubAudio.start() builds the real chain (synthBus -> master 0.45 -> clubLp 4800 Hz -> compressor -> destination)
on `new AudioContext()`. We replace AudioContext by a shim returning an OfflineAudioContext, wrap the *Track factories
to capture the track object ClubAudio creates, and drive track.step(t, n) ourselves (what schedule() does live,
with startTime = 0.1 s). Tracks are NOT modified.

Usage: uv run --with playwright --with numpy --with soundfile python tools/original/audio/render_music.py [bpm ...]
"""
import json, sys, time
import numpy as np
from playwright.sync_api import sync_playwright
from common import *

OUT = REPO / "Assets/_Project/Audio/Original/Music"
TAIL = 6.0            # seconds rendered after the 2nd pass (only to let the last notes ring out)
SEED = 20240917
TRACKS = {130: "HardHouseTrack", 140: "TranceTrack", 150: "AcidTrack", 160: "HardTechnoTrack"}

DRIVER = r"""
async (args) => {
  const { code, bpm, sr, seed, tail } = args;
  let off = null, cap = null;
  const NAMES = ['HardHouseTrack', 'TranceTrack', 'AcidTrack', 'HardTechnoTrack'];
  const boot = (ctxObj) => {
    window.__seed(seed);
    off = ctxObj;
    window.AudioContext = function () { return off; };          // ClubAudio.start() -> new AC()
    window.setInterval = () => 0;                               // no live scheduler
    new Function(code)();                                       // Philipp's script, unchanged
    for (const n of NAMES) { const f = window[n]; window[n] = (...a) => { const t = f(...a); cap = { t, name: n }; return t; }; }
    window.ClubAudio.setTempo(bpm);
    window.ClubAudio.start();                                   // builds master/comp chain + track exactly like the game
  };
  boot(new OfflineAudioContext(2, sr, sr));                     // probe: arrangement length
  const total = cap.t.total, STEP = 60 / bpm / 4;
  const loopSec = total * 16 * STEP, len = Math.ceil((0.1 + 2 * loopSec + tail) * sr);
  boot(new OfflineAudioContext(2, len, sr));
  const track = cap.t;
  for (let n = 0; n < 2 * total * 16; n++) track.step(0.1 + n * STEP, n);
  const buf = await off.startRendering();
  const parts = track.PARTS.map((p) => ({ kind: p.kind, name: p.name, startBar: p.start, bars: p.bars }));
  const beats = [];
  for (let b = 0; b < total * 4; b++) { const s = track.section(b); beats.push({ kind: s.kind, name: s.name, prog: +s.prog.toFixed(5), dropId: s.dropId, buId: s.buId, silent: s.silent }); }
  const enc = (a) => { const out = []; const C = 1 << 19; for (let i = 0; i < a.length; i += C) { const u = new Uint8Array(a.slice(i, i + C).buffer); let s = ''; for (let j = 0; j < u.length; j += 0x8000) s += String.fromCharCode.apply(null, u.subarray(j, j + 0x8000)); out.push(btoa(s)); } return out; };
  return { name: cap.name, total, STEP, loopSec, parts, beats, L: enc(buf.getChannelData(0)), R: enc(buf.getChannelData(1)), len };
}
"""


def render(page, code, bpm):
    r = page.evaluate(DRIVER, dict(code=code, bpm=bpm, sr=SR, seed=SEED, tail=TAIL))
    L, R = b64_to_f32(r["L"]), b64_to_f32(r["R"])
    full = np.stack([L, R], 1)
    import os
    if os.environ.get("AH_CACHE"):                   # keep the raw render so post-processing can be tuned without re-rendering
        np.save(os.path.join(os.environ["AH_CACHE"], f"full_{bpm}.npy"), full)
    off = int(round(0.1 * SR))                       # ClubAudio.startTime = currentTime + 0.1
    n = int(round(r["loopSec"] * SR))
    loop = full[off + n:off + 2 * n].copy()          # 2nd pass = steady state: pass-1 ring-out already inside, seam like any other bar line
    # Seam: the free-running oscillators are not exactly periodic, so the end of pass 2 does not flow into its start.
    # Cross-fade the last 30 ms into the material that really precedes the loop start (the end of pass 1), which is
    # followed in the render by loop[0] itself -> sample-continuous wrap, musically the same bar line.
    X = int(0.03 * SR)
    w = (0.5 - 0.5 * np.cos(np.linspace(0, np.pi, X)))[:, None]
    loop[-X:] = (1 - w) * loop[-X:] + w * full[off + n - X:off + n]
    dc = loop.mean(0)
    # Some tracks carry a large DC offset (HardHouse/Trance: about -0.3). Browsers hand it to the sound card, whose
    # AC coupling removes it, so it is inaudible there; in Unity it would eat headroom and click at the loop seam.
    # Remove it with a 10 Hz high-pass applied zero-phase on the 3x tiled loop (seam stays continuous).
    from scipy.signal import butter, sosfiltfilt
    sos = butter(2, 10, "high", fs=SR, output="sos")
    loop = sosfiltfilt(sos, np.concatenate([loop] * 3), axis=0)[n:2 * n].astype("float32")
    return r, loop, dc


def main():
    bpms = [int(a) for a in sys.argv[1:]] or list(TRACKS)
    code, s, e = audio_script()
    OUT.mkdir(parents=True, exist_ok=True)
    summary = {}
    with sync_playwright() as pw:
        br = pw.chromium.launch(args=["--autoplay-policy=no-user-gesture-required"])
        for bpm in bpms:
            t0 = time.time()
            page = br.new_page(); page.set_default_timeout(900000)
            page.set_content("<html><body></body></html>"); page.evaluate(INIT_JS)
            r, loop, dc = render(page, code, bpm)
            page.close()
            name = f"{r['name'].replace('Track', '').lower()}_{bpm}"
            peak = float(np.abs(loop).max()); rms = float(np.sqrt((loop ** 2).mean()))
            gain = 1.0
            if peak > 0.98:                           # only if the original master would clip
                gain = 0.98 / peak; loop = loop * gain
            write_ogg(OUT / f"{name}.ogg", loop)
            STEP = r["STEP"]; beat = STEP * 4; bar = beat * 4
            parts = [dict(p, startSec=round(p["startBar"] * bar, 6)) for p in r["parts"]]
            meta = dict(
                track=r["name"], bpm=bpm, sampleRate=SR, channels=2, lengthSamples=int(loop.shape[0]),
                lengthSec=r["loopSec"], stepSec=STEP, beatSec=beat, barSec=bar, totalBars=r["total"],
                parts=parts, beats=r["beats"],
                beatsDoc="beats[i] = ClubAudio.Music.section() of the original track at beat i (prog at beat start); "
                         "time of beat i = i*beatSec from file start. Within a beat: buildup prog(t)=min(1,(inBar+(beats/4-bar))/bars); "
                         "dropId is set only during the first beat of a drop part (= startBar); silent = last beat of a buildup.",
                master=dict(chain="synthBus(1.0) -> master(0.45) -> lowpass 4800Hz Q0.6 -> DynamicsCompressor(default) -> out",
                            musicVolDefault=1.0, note="file level = original in-game level at musicVol 100% (user volume applies on top)"),
                loop=dict(method="steps 0..2*total*16 rendered (as the live scheduler would, step counter keeps counting); the 2nd pass is cut out, last 30 ms cross-faded into the end of pass 1 for a sample-continuous wrap",
                          caveat="the loop equals what the live game plays in pass 2 (ring-out of pass 1 included). Where a track uses absolute bar%N (AcidTrack: 68 bars, bar%16) pass 3 of the live game differs slightly from pass 2"),
                peak=peak, rms=rms, normGain=gain, seed=SEED, dcOffsetRemoved=[float(v) for v in dc], dcFilter="10 Hz 2nd-order Butterworth high-pass, zero-phase on 3x tiled loop")
            (OUT / f"{name}.json").write_text(json.dumps(meta, indent=1))
            summary[name] = dict(lengthSec=r["loopSec"], peak=peak, rms=rms, gain=gain, secs=round(time.time() - t0))
            print(name, summary[name], flush=True)
        br.close()
    (OUT / "_render_summary.json").write_text(json.dumps(summary, indent=1))


if __name__ == "__main__":
    main()

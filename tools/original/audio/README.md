# Original audio: Philipp's Web-Audio music and SFX, rendered offline

Source: the audio `<script>` block of `reference/After_Hour.html` (AcidTrack, SynthKit, TrackArrangement, HardHouseTrack,
TranceTrack, HardTechnoTrack, ClubAudio, SFX). The code runs **unchanged** in headless Chromium (Playwright); only
`window.AudioContext` is replaced by a shim returning an `OfflineAudioContext` (44.1 kHz) and `Math.random` is seeded
(mulberry32), so every render is reproducible.

Run (about 1 h total on a laptop; hard house and trance are slow because of large node graphs):

```
cd tools/original/audio
uv run --with playwright --with numpy --with soundfile --with scipy python render_music.py [bpm ...]   # 130 140 150 160
uv run --with playwright --with numpy --with soundfile python render_sfx.py
uv run --with numpy --with soundfile --with scipy python compare_sfx.py     # needs the LFS WAVs: git lfs pull --include="Assets/_Project/Audio/Sfx/*"
uv run --with numpy --with soundfile --with scipy python sanity.py          # writes sanity_report.json
```
`AH_CACHE=<dir>` keeps the raw (unprocessed) music renders as `.npy`. ffmpeg here has no libvorbis, so OGG/Vorbis
is written by libsndfile (soundfile), default VBR quality 0.6.

## Tempo -> track (how the original chooses)
`ClubAudio.makeTrack()`: `{130: HardHouseTrack, 140: TranceTrack, 160: HardTechnoTrack}[BPM] || AcidTrack`.
Difficulty buttons: Leicht 130 (Hard House), Normal 140 (Trance), Mittel 150 (Acid), Schwer 160 (Hard Techno).
"Original Tempo" (`setTempo('orig')`): `pickOrigBpm()` picks a random entry of `TRACK_BPMS = [130,140,150,160]`, never the
same twice in a row; the track plays one full arrangement pass at its own BPM, then the scheduler switches to the next
random pick (so each BPM has exactly one track and the tempo changes per track). With own songs loaded the files play
instead (BPM detection) and the synth is muted; not reproduced here (runtime feature).
All four tracks share the arrangement Groove 16 / Bridge 8 / Build-up 8 / Drop 16 / Bridge 8 / Build-up 4 / Drop 8 bars
(Acid: Groove 16, Bridge 8, Build-up 8, Drop 16, Bridge 8, Build-up 4, Drop 8 as well) = 68 bars.

## Music output (`Assets/_Project/Audio/Original/Music/<track>_<bpm>.ogg|json`)
Signal path reproduced by running ClubAudio itself: track -> synthBus(1) -> master gain 0.45 -> lowpass 4800 Hz Q0.6 ->
DynamicsCompressor (defaults) -> out. File level = in-game level at music volume 100 %. Nothing clips (peaks 0.63-0.84),
so no normalisation (`normGain` = 1).

| file | length | bars | peak | note |
|---|---|---|---|---|
| hardhouse_130 | 125.54 s | 68 | 0.63 | |
| trance_140 | 116.57 s | 68 | 0.84 | |
| acid_150 | 108.80 s | 68 | 0.81 | |
| hardtechno_160 | 102.00 s | 68 | 0.77 | |

JSON: bpm, sampleRate, lengthSamples/lengthSec, stepSec/beatSec/barSec, `parts` [{kind,name,startBar,bars,startSec}],
`beats` (per beat the result of the track's `section()`: kind, name, prog, dropId, buId, silent; the game's lights use
exactly `ClubAudio.Music.section()` with beats = songTime*BPM/60, and `beatPosition()` the same clock) and the
processing notes.

Loop: the tracks are rendered the way the live scheduler would (step counter keeps counting), 2 passes; pass 2 is cut out
(pass-1 ring-out is already in it). The last 30 ms are cross-faded into the end of pass 1, which makes the wrap
sample-continuous. Two tracks (Hard House, Trance) carry a large DC offset (about -0.3; browsers pass it to the sound
card, whose AC coupling removes it), removed with a 10 Hz zero-phase high-pass on the tiled loop (`dcOffsetRemoved` in
the JSON). Caveat: AcidTrack uses absolute `bar % 16` (68 bars), so pass 3 of the live game differs very slightly.

## SFX output (`Assets/_Project/Audio/Original/Sfx`, `sfx_manifest.json`)
42 files: 26 plain sounds + 16 variant renders (pistol R/A/B, katana A/B, waveshot W/A/B, dash A/B, ultready A/B, ult A/B,
shatter A/B). Chosen variants (CHOICE: pistol R, katana B, waveshot W, dash B, ultready A, ult B, shatter B) are
`<name>.ogg`, the rest `<name>__<variant>.ogg`. Mono, rendered at SFX user volume 100 % (master 0.4 -> compressor); the
game default is 35 %, i.e. play at gain 0.35. `levelup` is called by the game but undefined in SFX (silent). Randomised:
`shatter` (A,B) and `petrify` use `R()` (one representative render, seed in the manifest); every noise voice also starts
at a random offset of the noise buffer (not audible). MIN_GAP rate limits are listed in the manifest.

## Sanity results (`sanity_report.json`)
* every file RMS > 1e-4 (none silent); 42 SFX, 4 music files; JSON length equals the file length.
* loop seam: the sample step at the wrap is at or below a normal downbeat step in all four tracks (no click).
* beat grid: wideband kick-onset detection in groove and drop bars finds a constant offset after each JSON beat time
  (median 9 ms trance, 13 ms hard house, 18-20 ms acid, 56-63 ms hard techno; p10-p90 spread is a few ms for house,
  trance, techno): constant latency of the kick envelope (compressor look-ahead, kick attack/distortion), so the beat
  grid in the JSON is right; the larger acid spread comes from the 303 line sharing the beats.

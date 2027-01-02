using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using AfterHour.Art.Original;
using AfterHour.Audio;
using AfterHour.Core;
using NUnit.Framework;
using UnityEngine;

namespace AfterHour.Tests.EditMode
{
    /// <summary>
    /// Checks the audio of the Original presentation: Philipp's four rendered tracks (sidecar JSON parses, 68 bars, parts
    /// agree with the per-beat section table the lights are built on, decoded files are not silent and loop without a
    /// click), his SFX (every file indexed and audible, his MIN_GAP table, cue to sound mapping at the original's call
    /// sites), Original Tempo's track choice and the clock/beat events.
    /// </summary>
    public class AudioTests
    {
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        static string Root => Path.Combine(Application.dataPath, "_Project", "Audio");
        static string MusicDir => Path.Combine(Root, "Original", "Music");
        static string OrigSfxDir => Path.Combine(Root, "Original", "Sfx");
        static string StemOf(int bpm) => AudioLibrary.TrackNameOf(bpm) + "_" + bpm;
        static string Asset(string sub, string file) => "Assets/_Project/Audio/" + sub + "/" + file;

        static MusicSidecar Load(int bpm) => MusicSidecar.Parse(File.ReadAllText(Path.Combine(MusicDir, StemOf(bpm) + ".json")));

        /// <summary>Plain (chosen) original sounds: <c>name.ogg</c> without the <c>__X</c> variants.</summary>
        static List<string> OriginalSfxIds()
        {
            var l = new List<string>();
            foreach (var f in Directory.GetFiles(OrigSfxDir, "*.ogg"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                if (!id.Contains("__")) l.Add(id);
            }
            l.Sort();
            return l;
        }

        static List<string> UnityOnlySfxIds()
        {
            var l = new List<string>();
            foreach (var f in Directory.GetFiles(Path.Combine(Root, "Sfx"), "*.wav")) l.Add(Path.GetFileNameWithoutExtension(f));
            l.Sort();
            return l;
        }

        static float[] Decode(AudioClip clip)
        {
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var sw = System.Diagnostics.Stopwatch.StartNew();   // loadInBackground: wait for the decode
            while (clip.loadState == AudioDataLoadState.Loading && sw.ElapsedMilliseconds < 60000) System.Threading.Thread.Sleep(20);
            Assert.AreEqual(AudioDataLoadState.Loaded, clip.loadState, clip.name + " could not be loaded");
            var d = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(d, 0), clip.name + ": GetData failed (load type must be Decompress On Load)");
            return d;
        }

        static double Rms(float[] d)
        {
            double sum = 0;
            for (int i = 0; i < d.Length; i++) sum += (double)d[i] * d[i];
            return Math.Sqrt(sum / Math.Max(1, d.Length));
        }

        // ------------------------------------------------------------------ library

        /// <summary>The shipped Resources/AudioLibrary must index every clip, or the build is silent.</summary>
        [Test]
        public void LibraryIndexesEveryClip()
        {
            var lib = Resources.Load<AudioLibrary>("AudioLibrary");
            Assert.IsNotNull(lib, "Resources/AudioLibrary.asset missing");
            var expected = new HashSet<string>(OriginalSfxIds());
            foreach (var id in UnityOnlySfxIds()) expected.Add(id);
            Assert.AreEqual(expected.Count, lib.Sfx.Count, "every chosen original sound and every Unity-only sound is in the library once");
            foreach (var e in lib.Sfx)
            {
                Assert.IsNotNull(e.clip, e.id);
                Assert.IsTrue(expected.Contains(e.id), e.id + " is indexed but has no file");
                Assert.IsFalse(e.id.Contains("__"), "non-chosen variant " + e.id + " must not be indexed");
            }
            Assert.AreEqual(4, lib.Music.Count);
            var seen = new HashSet<AudioClip>();
            foreach (int bpm in Bpms)
            {
                Assert.IsTrue(lib.TryGetMusic(bpm, out var clip, out var sc), "music " + bpm);
                Assert.AreEqual(bpm, sc.bpm, "sidecar bpm " + bpm);
                Assert.AreEqual(68, sc.totalBars);
                Assert.IsTrue(seen.Add(clip), bpm + " reuses another clip");
            }
        }

        [Test]
        public void NoThemeOrGeneratedMusicLeft()
        {
            Assert.IsFalse(Directory.Exists(Path.Combine(Root, "Music", "Bunker")), "generated Bunker music must be gone");
            Assert.IsFalse(Directory.Exists(Path.Combine(Root, "Music", "Neon")), "generated Neon music must be gone");
        }

        // ------------------------------------------------------------------ sidecars / arrangement

        [Test]
        public void SidecarsParseAndPartsSumTo68Bars()
        {
            string[] kinds = { "normal", "breakdown", "buildup", "drop", "normal", "buildup", "drop" };
            int[] bars = { 16, 8, 8, 16, 8, 4, 8 };
            foreach (int bpm in Bpms)
            {
                var s = Load(bpm);
                Assert.AreEqual(bpm, s.bpm);
                Assert.AreEqual(68, s.totalBars);
                Assert.AreEqual(272, s.TotalBeats);
                Assert.AreEqual(kinds.Length, s.parts.Length);
                int next = 0;
                for (int i = 0; i < s.parts.Length; i++)
                {
                    Assert.AreEqual(next, s.parts[i].startBar, $"gap/overlap at {bpm} part {i}");
                    Assert.AreEqual(bars[i], s.parts[i].bars, $"{bpm} part {i}");
                    Assert.AreEqual(kinds[i], s.parts[i].kind, $"{bpm} part {i}");
                    Assert.AreEqual(next * 4 * 60.0 / bpm, s.parts[i].startSec, 0.001, "part start time");
                    next += s.parts[i].bars;
                }
                Assert.AreEqual(68, next);
                Assert.AreEqual(272 * 60.0 / bpm, s.LoopSeconds, 0.001, "loop length matches tempo");
                Assert.AreEqual(272, s.beats.Length, "one section entry per beat");
            }
        }

        /// <summary>The analytic part lookup (MusicClock.At through OriginalArrangement.From) reproduces the original's per-beat section() table the lights were verified against.</summary>
        [Test]
        public void ClockAgreesWithPerBeatSectionTable()
        {
            foreach (int bpm in Bpms)
            {
                var s = Load(bpm);
                double beatSec = 60.0 / bpm;
                for (int i = 0; i < s.beats.Length; i++)
                {
                    var b = s.beats[i];
                    var p = MusicClock.At(s, i * beatSec + 1e-6);
                    var sec = OriginalArrangement.From(p);
                    Assert.AreEqual(b.kind, sec.Kind, $"{bpm} beat {i} kind");
                    Assert.AreEqual(b.name, p.PartName, $"{bpm} beat {i} name");
                    Assert.AreEqual(b.dropId, sec.DropId, $"{bpm} beat {i} dropId");
                    Assert.AreEqual(b.buId, sec.BuId, $"{bpm} beat {i} buId");
                    if (b.kind == "buildup") Assert.AreEqual(b.prog, sec.Prog, 1e-3f, $"{bpm} beat {i} prog");
                    Assert.IsTrue(p.Running);
                    Assert.AreEqual(i, (long)Math.Floor(p.Beat), $"{bpm} beat index");
                }
            }
        }

        [Test]
        public void ClockContinuesAcrossLoopsWithUniquePartIds()
        {
            var s = Load(140);
            double loop = s.LoopSeconds;
            var a = MusicClock.At(s, 5.0, 1);
            var b = MusicClock.At(s, 5.0 + loop, 1);
            var c = MusicClock.At(s, 5.0, 2);
            Assert.AreEqual(a.PartKind, b.PartKind);
            Assert.AreEqual(a.PartProgress, b.PartProgress, 1e-4f);
            Assert.AreEqual(a.Beat + 272, b.Beat, 1e-3, "beat position keeps counting through the loop");
            Assert.AreEqual(a.Seconds + loop, b.Seconds, 1e-6);
            Assert.AreNotEqual(a.PartId, b.PartId, "same part in the next pass has a new id");
            Assert.AreNotEqual(a.PartId, c.PartId, "same part of a new track has a new id");
            Assert.AreEqual(a.Step * 1, (long)Math.Floor(a.Beat * 4));
            Assert.IsFalse(MusicClock.At(s, -1.0).Beat > 0, "before the start the beat position is 0 (Math.max(0,...))");
        }

        [Test]
        public void BeatMathAtEveryBpm()
        {
            foreach (int bpm in Bpms)
            {
                double beat = 60.0 / bpm;
                Assert.AreEqual(0, MusicClock.BeatIndexAt(0, bpm));
                Assert.AreEqual(1, MusicClock.BeatIndexAt(beat, bpm));
                Assert.AreEqual(0, MusicClock.BeatIndexAt(beat * 0.999, bpm));
                Assert.AreEqual(100, MusicClock.BeatIndexAt(beat * 100.2, bpm));
                Assert.AreEqual(bpm / 60.0, MusicClock.BeatAt(1.0, bpm), 1e-9);
            }
        }

        [Test]
        public void ClockRaisesBeatsAndDrops()
        {
            var go = new GameObject("arena");
            try
            {
                var arena = go.AddComponent<Arena>();
                arena.AutoTick = false;
                arena.Initialise(GameConfig.LoadFromFolder("Assets/_Project/Config"), 1);
                int beats = 0, drops = 0;
                arena.Events.BeatTick += () => beats++;
                arena.Events.DropTick += () => drops++;
                var sc = MusicSidecar.Default(140);
                var clock = new MusicClock();
                clock.Bind(arena);
                clock.Begin(sc, 100.0);
                for (double t = 100.0; t < 100.0 + sc.LoopSeconds * 2 - 0.01; t += 0.016) clock.Tick(t);
                Assert.AreEqual(544, beats, 2, "two loops of 272 beats");
                Assert.AreEqual(4, drops, 1, "two drops per loop");
                Assert.IsTrue(clock.Current.Running);
                Assert.IsTrue(clock.Sample(100.0 + 1.0).Running);
                clock.Stop();
                Assert.IsFalse(clock.Sample(105.0).Running, "a stopped clock reports no music (lights fall back to their own clock)");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ music files

        /// <summary>Every track is a 44.1 kHz stereo clip whose length is the loop in its sidecar, is audible, and wraps without a click.</summary>
        [Test]
        public void MusicLoopsAreAudibleAndSeamless()
        {
            foreach (int bpm in Bpms)
            {
                string asset = Asset("Original/Music", StemOf(bpm) + ".ogg");
                Assert.IsTrue(File.Exists(Path.Combine(MusicDir, StemOf(bpm) + ".ogg")), asset);
                var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(asset);
                Assert.IsNotNull(clip, asset);
                Assert.AreEqual(44100, clip.frequency, asset);
                Assert.AreEqual(2, clip.channels, asset);
                var sc = Load(bpm);
                Assert.AreEqual(sc.LoopSeconds, clip.length, 0.05, asset + " length vs sidecar");

                var d = Decode(clip);
                int n = clip.samples, ch = clip.channels;
                Assert.Greater(Rms(d), 0.02, asset + " is not silent");
                // the wrap: step from the last frame to the first vs the steps inside the track (a click would be far larger)
                var steps = new List<float>(n / 50 + 1);
                for (int i = 1; i < n; i += 50)
                    for (int c = 0; c < ch; c++) steps.Add(Mathf.Abs(d[i * ch + c] - d[(i - 1) * ch + c]));
                steps.Sort();
                float p999 = steps[(int)(steps.Count * 0.999f)];
                for (int c = 0; c < ch; c++)
                {
                    float wrap = Mathf.Abs(d[c] - d[(n - 1) * ch + c]);
                    Assert.LessOrEqual(wrap, Mathf.Max(0.02f, p999 * 2f), $"{asset} channel {c}: click at the loop wrap ({wrap} vs typical {p999})");
                }
            }
        }

        // ------------------------------------------------------------------ SFX files

        [Test]
        public void EveryOriginalSfxIsAudibleAndMatchesItsManifest()
        {
            var lib = Resources.Load<AudioLibrary>("AudioLibrary");
            string manifest = File.ReadAllText(Path.Combine(Root, "Original", "sfx_manifest.json"));
            foreach (var id in OriginalSfxIds())
            {
                var clip = lib.FindSfx(id);
                Assert.IsNotNull(clip, id + " not in the library");
                var d = Decode(clip);
                Assert.Greater(Rms(d), 1e-4, id + " is silent");
                var m = Regex.Match(manifest, "\"file\": \"Sfx/" + id + ".ogg\",.*?\"durationSec\": ([0-9.]+)", RegexOptions.Singleline);
                Assert.IsTrue(m.Success, id + " missing in sfx_manifest.json");
                Assert.AreEqual(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), clip.length, 0.05f, id + " length vs manifest");
            }
        }

        [Test]
        public void EveryUnityOnlySfxIsAudible()
        {
            var lib = Resources.Load<AudioLibrary>("AudioLibrary");
            foreach (var id in UnityOnlySfxIds())
            {
                var clip = lib.FindSfx(id);
                Assert.IsNotNull(clip, id);
                Assert.Greater(Rms(Decode(clip)), 1e-4, id + " is silent");
            }
        }

        // ------------------------------------------------------------------ cue mapping / levels

        /// <summary>The web game's call sites: cue (as the simulation raises it) to the original sound.</summary>
        [Test]
        public void CuesMapToTheOriginalsSounds()
        {
            var expect = new Dictionary<Cue, string>
            {
                { Cue.PistolShot, "pistol" }, { Cue.KatanaSlash, "katana" }, { Cue.KatanaHit, "crit" }, { Cue.EnemyHit, "hit" },
                { Cue.PlayerHurt, "hurt" }, { Cue.Dash, "dash" }, { Cue.Bats, "dash" }, { Cue.Mist, "dash" }, { Cue.Surf, "dash" },
                { Cue.Ult, "ult" }, { Cue.Subwoofer, "waveshot" }, { Cue.Hypnose, "ultready" }, { Cue.UltReady, "ultready" },
                { Cue.EnemyDeath, "dust" }, { Cue.BottleThrow, "throw" }, { Cue.BottleShatter, "shatter" },
                { Cue.PickupCoin, "pfand" }, { Cue.WaveStart, "wavestart" }, { Cue.WaveClear, "waveclear" },
                { Cue.ShopBuy, "buy" }, { Cue.ChestOpen, "buy" }, { Cue.ShopReroll, "reroll" }, { Cue.Error, "nomoney" },
                { Cue.BossDisc, "disc" }, { Cue.BossBass, "bass" }, { Cue.BossScratch, "scratch" }, { Cue.BossCrowd, "crowd" },
                { Cue.BossFlee, "flee" }, { Cue.BossCoffin, "coffin" }, { Cue.BossDeath, "petrify" },
                { Cue.WeaponSwitch, "switch" }, { Cue.SecondLife, "second" }, { Cue.UiClick, "ui" },
            };
            var orig = new HashSet<string>(OriginalSfxIds());
            foreach (var kv in expect)
            {
                Assert.AreEqual(kv.Value, SfxMap.IdFor(kv.Key), kv.Key + " plays the wrong sound");
                Assert.IsTrue(orig.Contains(kv.Value), kv.Key + " -> " + kv.Value + ": no rendered original file");
                Assert.IsTrue(SfxMap.Defs[SfxMap.SlotOf(kv.Value)].Orig, kv.Value + " must be an original sound");
            }
        }

        [Test]
        public void EveryMappedCueHasAFileAndSilentCuesAreTheExpectedOnes()
        {
            var orig = new HashSet<string>(OriginalSfxIds());
            var unity = new HashSet<string>(UnityOnlySfxIds());
            var silent = new HashSet<Cue> { Cue.None, Cue.PlayerDeath, Cue.Drop, Cue.BossIntro, Cue.BossPhase, Cue.LevelUp, Cue.PickupHeal, Cue.EnemyAttack, Cue.TankStomp, Cue.Glowstick };
            int mapped = 0;
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                var id = SfxMap.IdFor(cue);
                if (id == null) { Assert.IsTrue(silent.Contains(cue), $"{cue} has no sound"); continue; }
                Assert.IsFalse(silent.Contains(cue), cue + " should be silent like the original");
                mapped++;
                Assert.GreaterOrEqual(SfxMap.SlotOf(id), 0, $"{cue} -> {id} missing from SfxMap.Defs");
                Assert.IsTrue(orig.Contains(id) || unity.Contains(id), $"{cue} -> {id}: no sound file");
            }
            Assert.Greater(mapped, 35);
        }

        [Test]
        public void EverySfxDefHasAFileAndEveryOriginalFileHasADef()
        {
            var orig = new HashSet<string>(OriginalSfxIds());
            var unity = new HashSet<string>(UnityOnlySfxIds());
            foreach (var d in SfxMap.Defs)
            {
                Assert.IsTrue(d.Orig ? orig.Contains(d.Id) : unity.Contains(d.Id), d.Id + ": file missing / wrong kind");
                if (!d.Orig) Assert.IsFalse(orig.Contains(d.Id), d.Id + " exists as original, must not be Unity-only");
            }
            foreach (var id in orig) Assert.GreaterOrEqual(SfxMap.SlotOf(id), 0, "original sound " + id + " has no SfxMap.Def");
            foreach (var id in unity) Assert.GreaterOrEqual(SfxMap.SlotOf(id), 0, "Unity-only sound " + id + " has no SfxMap.Def");
            Assert.AreEqual(-1, SfxMap.SlotOf("levelup"), "levelup is silent in the original (undefined sfx name)");
        }

        [Test]
        public void OriginalSoundsKeepTheirLevelAndMinGapTable()
        {
            string manifest = File.ReadAllText(Path.Combine(Root, "Original", "sfx_manifest.json"));
            var gaps = new Dictionary<string, int>();
            var block = Regex.Match(manifest, "\"minGapMs\": \\{(.*?)\\}", RegexOptions.Singleline).Groups[1].Value;
            foreach (Match m in Regex.Matches(block, "\"(\\w+)\": (\\d+)")) gaps[m.Groups[1].Value] = int.Parse(m.Groups[2].Value);
            Assert.AreEqual(8, gaps.Count);
            foreach (var d in SfxMap.Defs)
            {
                if (!d.Orig) { Assert.Less(d.Gain, 0.3f, d.Id + ": Unity-only sounds are level-matched to the quiet originals"); continue; }
                Assert.AreEqual(1f, d.Gain, d.Id + ": originals play at the rendered level (times the user volume)");
                Assert.AreEqual(gaps.TryGetValue(d.Id, out int g) ? g : 0, d.MinGapMs, d.Id + " MIN_GAP");
                if (d.Id != "shatter" && d.Id != "petrify") Assert.AreEqual(0f, d.Jitter, d.Id + ": the original does not vary pitch");
            }
        }

        // ------------------------------------------------------------------ tempo / prefs

        [Test]
        public void TrackPerTempoAndNearestPreset()
        {
            Assert.AreEqual("hardhouse", AudioLibrary.TrackNameOf(130));
            Assert.AreEqual("trance", AudioLibrary.TrackNameOf(140));
            Assert.AreEqual("acid", AudioLibrary.TrackNameOf(150));
            Assert.AreEqual("hardtechno", AudioLibrary.TrackNameOf(160));
            Assert.AreEqual("acid", AudioLibrary.TrackNameOf(123), "makeTrack: any other tempo plays Acid");
            Assert.AreEqual(130, MusicPlayer.NearestPreset(100));
            Assert.AreEqual(140, MusicPlayer.NearestPreset(140));
            Assert.AreEqual(150, MusicPlayer.NearestPreset(151));
            Assert.AreEqual(160, MusicPlayer.NearestPreset(200));
        }

        [Test]
        public void OriginalTempoNeverRepeatsATrackAndCoversAll()
        {
            var rnd = new System.Random(3);
            int last = -1;
            var seen = new HashSet<int>();
            for (int i = 0; i < 400; i++)
            {
                int pick = MusicPlayer.PickOrig(last, n => rnd.Next(n));
                Assert.AreNotEqual(last, pick, "never the same twice in a row");
                Assert.IsTrue(pick >= 0 && pick < AudioLibrary.TrackBpms.Length);
                seen.Add(pick); last = pick;
            }
            Assert.AreEqual(4, seen.Count, "all four tracks come up");
        }

        [Test]
        public void DefaultVolumesAreTheOriginals()
        {
            Assert.AreEqual(1f, AudioPrefs.DefaultMusicVol, "music 100 %");
            Assert.AreEqual(0.35f, AudioPrefs.DefaultSfxVol, "effects 35 %");
            Assert.AreEqual(0.12f / 0.45f, MusicPlayer.DuckedVolume, 1e-6f, "ducked 0.12 vs wave 0.45");
        }
    }
}

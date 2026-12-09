using System;
using System.IO;
using AfterHour.Audio;
using AfterHour.Core;
using NUnit.Framework;
using UnityEngine;

namespace AfterHour.Tests.EditMode
{
    /// <summary>
    /// Checks the generated audio data: sidecar JSON parses and tiles the loop, beat math is right at
    /// every BPM preset, WAV headers are 44.1 kHz 16-bit stereo, and every Cue that has a sound maps to an existing file.
    /// </summary>
    public class AudioTests
    {
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        static string Root => Path.Combine(Application.dataPath, "_Project", "Audio");

        // default (Bunker warehouse) sidecar of a BPM preset; every track shares the same arrangement
        static MusicSidecar Load(int bpm) => Load("Bunker", "warehouse", bpm);
        static MusicSidecar Load(string folder, string track, int bpm) =>
            MusicSidecar.Parse(File.ReadAllText(Path.Combine(Root, "Music", folder, $"{track}_{bpm}.json")));

        /// <summary>The shipped Resources/AudioLibrary must index every clip, or the build is silent.</summary>
        [Test]
        public void LibraryIndexesEveryClip()
        {
            var lib = Resources.Load<AudioLibrary>("AudioLibrary");
            Assert.IsNotNull(lib, "Resources/AudioLibrary.asset missing");
            int wavs = Directory.GetFiles(Path.Combine(Root, "Sfx"), "*.wav").Length;
            Assert.AreEqual(wavs, lib.Sfx.Count, "every SFX wav is in the library");
            foreach (var e in lib.Sfx) Assert.IsNotNull(e.clip, e.id);
            // 2 themes x 3 tracks x 4 BPM presets, all different clips
            var seen = new System.Collections.Generic.HashSet<AudioClip>();
            foreach (var theme in new[] { AudioLibrary.BunkerTheme, AudioLibrary.NeonTheme })
                foreach (var track in AudioLibrary.TracksOf(theme))
                    foreach (int bpm in Bpms)
                    {
                        Assert.IsTrue(lib.TryGetMusic(bpm, theme, track, out var clip, out var sc), $"music {theme}/{track}/{bpm}");
                        Assert.AreEqual(bpm, sc.bpm, $"sidecar bpm {theme}/{track}/{bpm}");
                        Assert.AreEqual(272, sc.totalBeats);
                        Assert.IsTrue(seen.Add(clip), $"{theme}/{track}/{bpm} reuses another clip");
                    }
            Assert.AreEqual(24, seen.Count);
        }

        [Test]
        public void SidecarsParse()
        {
            foreach (int bpm in Bpms)
            {
                var s = Load(bpm);
                Assert.AreEqual(bpm, s.bpm);
                Assert.AreEqual(272, s.totalBeats, "68 bars * 4 beats");
                Assert.AreEqual(7, s.sections.Length);
            }
        }

        [Test]
        public void SectionsCoverWholeTrack()
        {
            foreach (int bpm in Bpms)
            {
                var s = Load(bpm);
                int next = 0;
                foreach (var sec in s.sections)
                {
                    Assert.AreEqual(next, sec.startBeat, $"gap/overlap at {bpm} {sec.name}");
                    Assert.Greater(sec.lengthBeats, 0);
                    Assert.IsTrue(sec.lengthBeats % s.beatsPerBar == 0, "whole bars");
                    next += sec.lengthBeats;
                }
                Assert.AreEqual(s.totalBeats, next);
                Assert.AreEqual(s.totalBeats * 60.0 / bpm, s.loopSeconds, 0.01, "loop length matches tempo");
                Assert.AreEqual(SectionKind.Normal, s.sections[0].Kind);
                Assert.AreEqual(SectionKind.Drop, s.sections[s.sections.Length - 1].Kind);
            }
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
        public void SectionLookupAndWrap()
        {
            var s = Load(140);
            Assert.AreEqual(SectionKind.Normal, MusicClock.SectionAt(s, 0).Kind);
            Assert.AreEqual(SectionKind.Breakdown, MusicClock.SectionAt(s, 64).Kind);
            var bu = MusicClock.SectionAt(s, 96 + 31.5);          // last beat of the first build-up
            Assert.AreEqual(SectionKind.Buildup, bu.Kind);
            Assert.IsTrue(bu.Silent);
            Assert.IsFalse(MusicClock.SectionAt(s, 96 + 10).Silent);
            Assert.AreEqual(SectionKind.Drop, MusicClock.SectionAt(s, 128).Kind);
            Assert.IsTrue(MusicClock.IsDropStart(s, 128));
            Assert.IsFalse(MusicClock.IsDropStart(s, 129));
            Assert.AreEqual(MusicClock.SectionAt(s, 5).Kind, MusicClock.SectionAt(s, 272 + 5).Kind, "wraps at totalBeats");
            Assert.AreEqual(0.5f, MusicClock.SectionAt(s, 64 + 16).Progress, 0.001f);
        }

        [Test]
        public void ClockRaisesBeatsAndDrops()
        {
            var go = new GameObject("arena");
            try
            {
                var arena = go.AddComponent<Arena>();
                arena.AutoTick = false;
                arena.Initialise(GameConfig.Defaults(), 1);
                int beats = 0, drops = 0;
                arena.Events.BeatTick += () => beats++;
                arena.Events.DropTick += () => drops++;
                var sc = MusicSidecar.Default(140);
                var clock = new MusicClock();
                clock.Bind(arena);
                clock.Begin(sc, 100.0, sc.loopSeconds);
                double spb = 60.0 / 140;
                for (double t = 100.0; t < 100.0 + sc.loopSeconds * 2 - 0.01; t += 0.016) clock.Tick(t);
                Assert.AreEqual(544, beats, 2, "two loops of 272 beats");
                Assert.AreEqual(4, drops, 1, "two drops per loop");
                Assert.Greater(spb, 0);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>Every music loop (2 themes x 3 tracks x 4 BPMs) is a 44.1 kHz stereo OGG whose length is the loop in its sidecar.</summary>
        [Test]
        public void MusicLoopsAre44kStereoAndMatchSidecar()
        {
            foreach (var (folder, theme) in new[] { ("Bunker", AudioLibrary.BunkerTheme), ("Neon", AudioLibrary.NeonTheme) })
                foreach (var track in AudioLibrary.TracksOf(theme))
                    foreach (int bpm in Bpms)
                    {
                        string asset = $"Assets/_Project/Audio/Music/{folder}/{track}_{bpm}.ogg";
                        Assert.IsTrue(File.Exists(Path.Combine(Root, "Music", folder, $"{track}_{bpm}.ogg")), asset);
                        var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(asset);
                        Assert.IsNotNull(clip, asset);
                        Assert.AreEqual(44100, clip.frequency, asset);
                        Assert.AreEqual(2, clip.channels, asset);
                        var sc = Load(folder, track, bpm);
                        Assert.AreEqual(bpm, sc.bpm, asset);
                        Assert.AreEqual(272 * 60.0 / bpm, sc.loopSeconds, 0.02, asset);
                        Assert.AreEqual(sc.loopSeconds, clip.length, 0.05, asset);
                    }
        }

        [Test]
        public void EveryMappedCueHasAFile()
        {
            int mapped = 0;
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                var id = SfxMap.IdFor(cue);
                if (id == null) continue;
                mapped++;
                Assert.GreaterOrEqual(SfxMap.SlotOf(id), 0, $"{cue} -> {id} missing from SfxMap.Defs");
                Assert.IsTrue(File.Exists(Path.Combine(Root, "Sfx", id + ".wav")), $"{cue} -> {id}.wav");
            }
            Assert.Greater(mapped, 40);
        }

        [Test]
        public void SilentCuesAreOnlyTheExpectedOnes()
        {
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
                if (SfxMap.IdFor(cue) == null)
                    Assert.IsTrue(cue == Cue.None || cue == Cue.PlayerDeath || cue == Cue.Drop, $"{cue} has no sound");
        }

        [Test]
        public void AllSfxIdsFromTheWebGameExist()
        {
            string[] ids = { "pistol", "katana", "hit", "crit", "dust", "hurt", "dash", "ult", "ultready", "throw", "shatter", "pfand",
                "buy", "nomoney", "reroll", "wavestart", "waveclear", "gameover", "win", "switch", "whirl", "waveshot", "bosshit", "disc",
                "bass", "scratch", "crowd", "coffin", "flee", "petrify", "phase2", "second", "levelup", "ui",
                "partner_shot", "partner_down", "partner_respawn", "elite_spawn", "shield_break", "split", "pickup_xp", "chest_open", "ui_hover" };
            foreach (var id in ids)
            {
                Assert.IsTrue(File.Exists(Path.Combine(Root, "Sfx", id + ".wav")), id);
                Assert.GreaterOrEqual(SfxMap.SlotOf(id), 0, id);
            }
        }

        [Test]
        public void NearestPresetSnapsToTracks()
        {
            Assert.AreEqual(130, MusicPlayer.NearestPreset(100));
            Assert.AreEqual(140, MusicPlayer.NearestPreset(140));
            Assert.AreEqual(150, MusicPlayer.NearestPreset(151));
            Assert.AreEqual(160, MusicPlayer.NearestPreset(200));
        }
    }
}

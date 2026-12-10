using System;
using System.Linq;
using AfterHour.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AfterHour.Tests.EditMode
{
    /// <summary>
    /// Own-songs analysis (OwnSongsAnalysis) against Philipp's JS run in headless Chromium (tools/original/ownsongs/reference.py):
    /// the same deterministic synthetic signals (LCG noise) go through both, BPM/phase/part map must match the reference numbers.
    /// Also the tempo-fit / section maths and the rendered trance_140 track (BPM 140).
    /// </summary>
    public class OwnSongsTests
    {
        const int SR = 22050;

        static Func<float> Lcg(uint seed) { uint x = seed; return () => { x = unchecked(x * 1664525u + 1013904223u); return (float)(x / 4294967296.0 * 2 - 1); }; }

        static float[] ClickTrack(double bpm, double seconds)
        {
            int n = (int)Math.Floor(seconds * SR); var d = new float[n]; var rnd = Lcg(12345); double P = 60 / bpm;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR, k = Math.Floor(t / P), dt = t - k * P, h = t - (k + 0.5) * P, v = 0;
                if (dt < 0.3) v += 0.8 * Math.Sin(2 * Math.PI * 55 * dt) * Math.Exp(-dt / 0.07);
                double nz = rnd();
                if (h >= 0 && h < 0.1) v += 0.15 * nz * Math.Exp(-h / 0.02);
                d[i] = (float)v;
            }
            return d;
        }

        static readonly (string kind, int bars)[] Parts = { ("groove", 8), ("breakdown", 4), ("buildup", 4), ("drop", 8), ("groove", 8), ("breakdown", 4), ("buildup", 4), ("drop", 8) };

        static float[] Arrangement(double bpm)
        {
            double P = 60 / bpm, bar = P * 4; int total = Parts.Sum(p => p.bars);
            int n = (int)Math.Floor(total * bar * SR); var d = new float[n]; var rnd = Lcg(777);
            var ends = new int[Parts.Length]; int acc = 0; for (int i = 0; i < Parts.Length; i++) { acc += Parts[i].bars; ends[i] = acc; }
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR; int b = (int)Math.Floor(t / bar), pi = 0;
                while (pi < ends.Length - 1 && b >= ends[pi]) pi++;
                string kind = Parts[pi].kind; int pStart = pi > 0 ? ends[pi - 1] : 0; double prog = Math.Min(1, (t / bar - pStart) / Parts[pi].bars);
                double k = Math.Floor(t / P), dt = t - k * P, h = t - (k + 0.5) * P, nz = rnd(), v = 0;
                if (kind == "groove" || kind == "drop")
                {
                    if (dt < 0.3) v += 0.8 * Math.Sin(2 * Math.PI * 55 * dt) * Math.Exp(-dt / 0.07);
                    if (h >= 0 && h < 0.1) v += 0.15 * nz * Math.Exp(-h / 0.02);
                    v += 0.25 * Math.Sin(2 * Math.PI * 80 * t);
                }
                else
                {
                    v += 0.08 * Math.Sin(2 * Math.PI * 440 * t);
                    if (kind == "buildup") v += (0.02 + 0.4 * prog * prog) * nz;
                }
                d[i] = (float)v;
            }
            return d;
        }

        static string Kinds(SongSections s) => new string(s.Kind.Select(k => k == SongPart.Normal ? 'n' : k == SongPart.Breakdown ? 'B' : k == SongPart.Buildup ? 'U' : 'D').ToArray());

        // reference numbers printed by tools/original/ownsongs/reference.py (Chromium, the original's JS)
        [TestCase(128.0, 128.0, 0.0)]
        [TestCase(140.0, 139.98, 0.425)]
        [TestCase(174.0, 173.98, 0.34)]
        public void ClickTrackBpmMatchesTheOriginal(double truth, double refBpm, double refPhase)
        {
            var r = OwnSongsAnalysis.Analyze(ClickTrack(truth, 60), 1, SR, 150);
            Assert.AreEqual(truth, r.Bpm, 0.5, "detected BPM vs the real tempo");
            Assert.AreEqual(refBpm, r.Bpm, 0.05, "same BPM as the JS original");
            Assert.AreEqual(refPhase, r.Phase, 0.02, "same beat phase as the JS original");
        }

        [Test]
        public void ArrangementSectionsMatchTheOriginal()
        {
            var r = OwnSongsAnalysis.Analyze(Arrangement(128), 1, SR, 150);
            Assert.AreEqual(128.0, r.Bpm, 0.05);
            Assert.AreEqual("nnnnnnnnBBBBUUUUDDDDDDDDnnnnnnnnBBBBUUUUDDDDDDDD", Kinds(r.Sections));
            CollectionAssert.AreEquivalent(new[] { 16, 40 }, r.Sections.Drops);
            Assert.AreEqual(4, r.Sections.BuLen[12]);
            Assert.AreEqual(12, r.Sections.BuStart[15]);
        }

        [Test]
        public void SectionAtGivesBuildupProgressAndDropIds()
        {
            var s = OwnSongsAnalysis.Analyze(Arrangement(128), 1, SR, 150).Sections;
            double bar = 60.0 / 128 * 4;
            var a = OwnSongsAnalysis.SectionAt(s, s.Phase + (12 + 0.5) * bar);
            Assert.AreEqual(SongPart.Buildup, a.Kind); Assert.AreEqual(0.125f, a.Prog, 0.01f); Assert.AreEqual(12, a.BuId);
            var d = OwnSongsAnalysis.SectionAt(s, s.Phase + 16 * bar + 0.2);
            Assert.AreEqual(SongPart.Drop, d.Kind); Assert.AreEqual(16, d.DropId);
            var d2 = OwnSongsAnalysis.SectionAt(s, s.Phase + 17 * bar + 0.2);
            Assert.AreEqual(SongPart.Drop, d2.Kind); Assert.AreEqual(-1, d2.DropId);
            Assert.AreEqual(SongPart.Normal, OwnSongsAnalysis.SectionAt(s, -5).Kind);
        }

        [Test]
        public void FitRateFoldsHalfAndDoubleTempos()
        {
            Assert.AreEqual(140.0, OwnSongsAnalysis.FitRate(70, 140, false, out var r1), 1e-9); Assert.AreEqual(1.0, r1, 1e-9);
            Assert.AreEqual(150.0, OwnSongsAnalysis.FitRate(150, 140, false, out var r2), 1e-9); Assert.AreEqual(140.0 / 150, r2, 1e-9);
            Assert.AreEqual(87.0, OwnSongsAnalysis.FitRate(174, 100, true, out var r3), 1e-9); Assert.AreEqual(1.0, r3, 1e-9);
        }

        [Test]
        public void RenderedTranceTrackIsDetectedAs140()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Original/Music/trance_140.ogg");
            Assert.NotNull(clip);
            clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            var r = OwnSongsAnalysis.Analyze(data, clip.channels, clip.frequency, 150);
            Assert.AreEqual(140.0, r.Bpm, 0.5);
            const string reference = "nnnnnnnnnnnnnnnnBBBBBBBBBBUUUUUUDDDDDDDDnnnnnnnnnnnnnnnnnnnnnnnnnnn";   // Chromium on the same file
            var mine = Kinds(r.Sections);
            int diff = 0; for (int i = 0; i < Math.Min(mine.Length, reference.Length); i++) if (mine[i] != reference[i]) diff++;
            Assert.LessOrEqual(diff + Math.Abs(mine.Length - reference.Length), 3, "part map " + mine + " vs " + reference);
        }
    }
}

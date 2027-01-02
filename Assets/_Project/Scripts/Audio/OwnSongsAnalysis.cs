using System;
using System.Collections.Generic;

namespace AfterHour.Audio
{
    /// <summary>Song part kinds of the analysis (the original's 'normal', 'breakdown', 'buildup', 'drop').</summary>
    public enum SongPart : byte { Normal, Breakdown, Buildup, Drop }

    /// <summary>Per-bar result of <see cref="OwnSongsAnalysis.AnalyzeSections"/> (the original's <c>{ n, kind, buStart, buLen, drops, bpm, phase }</c>).</summary>
    public sealed class SongSections
    {
        public int N;
        public SongPart[] Kind;
        public int[] BuStart, BuLen;
        public HashSet<int> Drops;
        public double Bpm, Phase;
    }

    /// <summary>Result of analysing one song (BPM, first-beat phase in seconds, per-bar parts; <see cref="Sections"/> null when that step failed).</summary>
    public sealed class SongAnalysis
    {
        public double Bpm, Phase, Duration;
        public SongSections Sections;
    }

    /// <summary>The 10 ms onset/loudness curves of the low band (and the loudness curve of the high band) of a song.</summary>
    public struct SongEnvelope { public float[] On, Env; }

    /// <summary>
    /// Port of Philipp's own-songs analysis in After_Hour.html (ClubAudio, L1281-1441): bass onset curve, BPM + beat phase
    /// detection with the comb score / half-tempo rule / fine tuning, and the per-bar breakdown / build-up / drop map.
    /// Same windows, thresholds and maths; the only change is the audio front end: the original lets an OfflineAudioContext
    /// resample (Blink: linear interpolation) and filter (RBJ biquad, Q in dB) the decoded song, here <see cref="Resample"/>
    /// and <see cref="Biquad"/> do exactly that on raw samples. Pure and thread-safe (runs off the main thread).
    /// </summary>
    public static class OwnSongsAnalysis
    {
        // ---------------------------------------------------------------- audio front end (OfflineAudioContext)

        /// <summary>Mono downmix of interleaved samples: the Web-Audio "speakers" rule for stereo is 0.5 (L + R), other counts are averaged.</summary>
        public static float[] ToMono(float[] interleaved, int channels)
        {
            if (channels <= 1) return interleaved;
            int n = interleaved.Length / channels;
            var m = new float[n];
            float k = 1f / channels;
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                for (int c = 0; c < channels; c++) s += interleaved[i * channels + c];
                m[i] = s * k;
            }
            return m;
        }

        /// <summary>AudioBufferSourceNode resampling to the context rate: the read index advances by srcRate/dstRate with linear interpolation (no anti-aliasing, like Blink).</summary>
        public static float[] Resample(float[] src, int srcRate, int dstRate)
        {
            if (srcRate == dstRate) return src;
            double duration = (double)src.Length / srcRate;
            int n = Math.Max(1, (int)Math.Ceiling(duration * dstRate));
            var o = new float[n];
            double pitch = (double)srcRate / dstRate, idx = 0;
            for (int i = 0; i < n; i++, idx += pitch)
            {
                int i0 = (int)idx;
                if (i0 >= src.Length) break;
                double f = idx - i0;
                float a = src[i0], b = i0 + 1 < src.Length ? src[i0 + 1] : 0f;
                o[i] = (float)(a + (b - a) * f);
            }
            return o;
        }

        /// <summary>The Web-Audio BiquadFilterNode lowpass / highpass (RBJ cookbook, Q in dB; default 1 dB), direct form I.</summary>
        public static void Biquad(float[] x, bool highpass, double freq, double sampleRate, double qDb = 1.0)
        {
            double w0 = 2.0 * Math.PI * freq / sampleRate, cs = Math.Cos(w0), alpha = Math.Sin(w0) / (2.0 * Math.Pow(10.0, qDb / 20.0));
            double b0, b1, b2;
            if (highpass) { b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; }
            else { b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; }
            double a0 = 1 + alpha, a1 = -2 * cs, a2 = 1 - alpha;
            b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double xi = x[i];
                double y = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = xi; y2 = y1; y1 = y;
                x[i] = (float)y;
            }
        }

        // ---------------------------------------------------------------- envelopes (onsetEnvelope / highEnvelope)

        /// <summary>Onset curve (10 ms grid) of the song low-passed at 150 Hz, rendered at 8 kHz. <paramref name="mono"/> must not be shared with the caller's data (it is the source, copied here).</summary>
        public static SongEnvelope OnsetEnvelope(float[] mono, int sampleRate)
        {
            const int SR = 8000, Hop = 80;
            var d = Resample(mono, sampleRate, SR);
            if (ReferenceEquals(d, mono)) d = (float[])mono.Clone();
            Biquad(d, false, 150.0, SR);
            int n = d.Length / Hop;
            var env = new float[n]; var on = new float[n];
            for (int i = 0; i < n; i++) { double e = 0; for (int j = 0; j < Hop; j++) { double v = d[i * Hop + j]; e += v * v; } env[i] = (float)Math.Sqrt(e / Hop); }
            for (int i = 1; i < n; i++) on[i] = Math.Max(0f, env[i] - env[i - 1]);
            return new SongEnvelope { On = on, Env = env };
        }

        /// <summary>Loudness curve (10 ms grid) of the song high-passed at 4 kHz, rendered at 22.05 kHz (hi-hats, snare rolls, risers).</summary>
        public static float[] HighEnvelope(float[] mono, int sampleRate)
        {
            const int SR = 22050, Hop = 220;
            var d = Resample(mono, sampleRate, SR);
            if (ReferenceEquals(d, mono)) d = (float[])mono.Clone();
            Biquad(d, true, 4000.0, SR);
            int n = d.Length / Hop;
            var env = new float[n];
            for (int i = 0; i < n; i++) { double e = 0; for (int j = 0; j < Hop; j++) { double v = d[i * Hop + j]; e += v * v; } env[i] = (float)Math.Sqrt(e / Hop); }
            return env;
        }

        // ---------------------------------------------------------------- sections (analyzeSections)

        /// <summary>
        /// Song parts per bar (4 beats): a bar is "quiet" when the kick on the beats is missing or the bass is gone; a quiet stretch is a
        /// breakdown, with a build-up before the drop when the high-band tension rises, and a drop when the bass returns. 1:1 with the original.
        /// </summary>
        public static SongSections AnalyzeSections(float[] bassOn, float[] bass, float[] high, double bpm, double phase)
        {
            double beatF = 6000.0 / bpm, barF = beatF * 4, start = phase * 100;
            int len0 = Math.Min(bass.Length, Math.Min(high.Length, bassOn.Length));
            int n = Math.Max(0, (int)Math.Floor((len0 - start) / barF));
            var K = new float[n]; var B = new float[n]; var Hh = new float[n]; var HO = new float[n];
            for (int b = 0; b < n; b++)
            {
                int a = (int)Math.Floor(start + b * barF), z = (int)Math.Floor(start + (b + 1) * barF);
                double sb = 0, sh = 0, ho = 0;
                for (int i = a; i < z; i++) { sb += bass[i]; sh += high[i]; if (i > 0) ho += Math.Max(0.0, (double)high[i] - high[i - 1]); }
                B[b] = (float)(sb / (z - a)); Hh[b] = (float)(sh / (z - a)); HO[b] = (float)ho;
                double k = 0;
                for (int q = 0; q < 4; q++)
                {
                    int c = (int)Math.Round(start + b * barF + q * beatF, MidpointRounding.AwayFromZero);   // Math.round of positive values
                    double m = 0; for (int i = Math.Max(0, c - 2); i <= Math.Min(len0 - 1, c + 3); i++) m = Math.Max(m, bassOn[i]);
                    k += m;
                }
                K[b] = (float)(k / 4);
            }
            double refK = Pct(K, 0.75), refB = Pct(B, 0.75), refH = Pct(Hh, 0.8), refHO = Pct(HO, 0.8);
            var E = new float[n];                                       // "tension": highs + snare/hat density
            for (int b = 0; b < n; b++) E[b] = (float)(Hh[b] / refH + 0.5 * HO[b] / refHO);
            Func<int, bool> quiet = b => K[b] < 0.3 * refK || B[b] < 0.4 * refB;
            var kind = new SongPart[n]; var buStart = new int[n]; var buLen = new int[n];
            var drops = new HashSet<int>();
            Action<int, int> markBuild = (k, e) => { for (int x = k; x < e; x++) { kind[x] = SongPart.Buildup; buStart[x] = k; buLen[x] = e - k; } };
            int bb = 0;
            while (bb < n)
            {
                if (!quiet(bb)) { bb++; continue; }
                int e = bb; while (e < n && quiet(e)) e++;
                int len = e - bb;
                if (e == n) { if (len >= 2) for (int x = bb; x < e; x++) kind[x] = SongPart.Breakdown; break; }   // outro
                int buFrom = -1;
                // build-up inside the quiet stretch: the tension rises clearly above its minimum towards the end
                double minE = double.PositiveInfinity; for (int x = bb; x < e; x++) minE = Math.Min(minE, E[x]);
                double top = E[e - 1], thr = minE + 0.25 * (top - minE);
                if (len >= 2 && top > minE * 1.3)
                {
                    int k = e - 1;
                    while (k > bb && E[k - 1] > thr && e - k < 16) k--;
                    buFrom = Math.Max(bb, k - 2);
                }
                // build-up with a running kick right before a short pause
                if (buFrom < 0 && len <= 3 && bb > 0)
                {
                    int k = bb - 1;
                    while (k > 0 && bb - k < 16 && !quiet(k - 1) && E[k - 1] <= E[k] * 1.08) k--;
                    if (bb - k >= 4 && E[bb - 1] > 1.35 * E[k]) buFrom = k;
                }
                if (buFrom < 0 && len >= 2 && len <= 8 && bb > 0) buFrom = bb;   // short break right before the drop
                double nextB = e + 1 < n && B[e + 1] != 0f ? B[e + 1] : B[e];
                double after = (B[e] + nextB) / 2;
                bool isDrop = (bb > 0 || buFrom >= 0) && after >= 0.7 * refB && (len >= 2 || buFrom >= 0);

                if (len >= 2) for (int x = bb; x < e; x++) kind[x] = SongPart.Breakdown;
                // the build-up effect only when a drop follows right after; otherwise a normal light change
                if (buFrom >= 0 && isDrop) markBuild(buFrom, e);
                else if (buFrom >= 0) for (int x = buFrom; x < e; x++) kind[x] = SongPart.Normal;
                if (isDrop)
                {
                    drops.Add(e);
                    for (int d = e; d < Math.Min(n, e + 8); d++) if (!quiet(d)) kind[d] = SongPart.Drop;
                }
                bb = e;
            }
            return new SongSections { N = n, Kind = kind, BuStart = buStart, BuLen = buLen, Drops = drops, Bpm = bpm, Phase = phase };
        }

        // c[floor((len-1)*q)] || 1e-6 on the sorted copy
        static double Pct(float[] arr, double q)
        {
            var c = (float[])arr.Clone();
            Array.Sort(c);
            int i = (int)Math.Floor((c.Length - 1) * q);
            double v = i >= 0 && i < c.Length ? c[i] : 0.0;
            return v == 0.0 ? 1e-6 : v;
        }

        // ---------------------------------------------------------------- tempo (detectBpm)

        /// <summary>Linear interpolation into the onset curve; 0 past the end (the original's <c>at</c>).</summary>
        static double At(float[] a, double x)
        {
            int i = (int)Math.Floor(x);
            return i + 1 < a.Length ? a[i] + (a[i + 1] - (double)a[i]) * (x - i) : 0.0;
        }

        /// <summary>
        /// BPM and beat phase (seconds of the first beat) from the bass onset curve. Onsets relative to the local 1 s mean, +-10 ms
        /// tolerance, comb score over the 3 strongest 30 s windows with penalties for half and third beats (85-180 BPM, mild preference
        /// for 120-155), a doubling rule when half beats are nearly as strong, and a +-0.6 BPM fine tuning over the whole song.
        /// <paramref name="fallbackBpm"/> is returned for songs shorter than 10 s.
        /// </summary>
        public static (double bpm, double phase) DetectBpm(float[] on, double fallbackBpm)
        {
            int n = on.Length;
            if (n < 1000) return (fallbackBpm, 0.0);
            // onsets relative to the local mean (1 s) so quiet and loud parts count the same
            var ps = new double[n + 1];
            for (int i = 0; i < n; i++) ps[i + 1] = ps[i] + on[i];
            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                int lo = Math.Max(0, i - 50), hi = Math.Min(n, i + 50);
                o[i] = (float)Math.Max(0.0, on[i] - 1.5 * (ps[hi] - ps[lo]) / (hi - lo));
            }
            // +-10 ms tolerance: every value becomes the maximum of its neighbours (beats never sit exactly on the grid)
            var raw = (float[])o.Clone();
            for (int i = 1; i < n - 1; i++) o[i] = Math.Max(raw[i - 1], Math.Max(raw[i], raw[i + 1]));
            // the 3 sections (30 s each) with the strongest beat: intros without a kick drop out
            int WIN = Math.Min(3000, n);
            var wins = new List<int>();
            var cand = new List<(double e, int st)>();
            for (int st = 0; st + WIN <= n; st += 500) { double e = 0; for (int i = st; i < st + WIN; i++) e += o[i]; cand.Add((e, st)); }
            cand = StableSortDesc(cand);
            foreach (var c in cand)
            {
                bool far = true; foreach (int w in wins) if (Math.Abs(w - c.st) < WIN) { far = false; break; }
                if (far) wins.Add(c.st);
                if (wins.Count == 3) break;
            }
            // comb score: beats strong, half beats in between weak (prevents half / double tempo)
            Func<double, int, int, (double score, double phase)> comb = (T, st, len) =>
            {
                double P = 6000.0 / T, best = -1e9, bestPh = 0;
                for (double ph = 0; ph < P; ph += 1)
                {
                    double on1 = 0, off = 0, tri = 0; int cnt = 0;
                    for (double x = st + ph; x < st + len - P; x += P)
                    {
                        on1 += At(o, x); off += At(o, x + P / 2); tri += At(o, x + P / 3) + At(o, x + 2 * P / 3); cnt++;
                    }
                    if (cnt == 0) continue;
                    double sc = (on1 - 0.3 * off - 0.3 * tri) / cnt;   // penalise half and third beats: no half or 2/3 tempo
                    if (sc > best) { best = sc; bestPh = st + ph; }
                }
                return (best, bestPh);
            };
            double bestT = fallbackBpm, bestS = -1e9;
            for (double T = 85; T <= 180; T += 0.5)
            {
                double sc = 0;
                foreach (int st in wins) sc += comb(T, st, WIN).score;
                sc *= 1 + 0.12 * Math.Exp(-Math.Pow(Math.Log(T / 135) / Math.Log(2), 2) / 0.05);   // mild preference for 120-155
                if (sc > bestS) { bestS = sc; bestT = T; }
            }
            // half tempo detected? then the half beats are almost as strong as the beats -> double it
            if (bestT * 2 <= 185)
            {
                double on1 = 0, off = 0;
                foreach (int st in wins)
                {
                    double ph = comb(bestT, st, WIN).phase, P = 6000.0 / bestT;
                    for (double x = ph; x < st + WIN - P; x += P) { on1 += At(o, x); off += At(o, x + P / 2); }
                }
                if (on1 > 0 && off / on1 > 0.9) bestT *= 2;
            }
            // fine tuning over the whole song so nothing drifts away
            double fine = bestT, phase = 0, bestF = -1e9;
            for (double T = bestT - 0.6; T <= bestT + 0.6; T += 0.02)
            {
                double P = 6000.0 / T;
                for (double ph = 0; ph < P; ph += 0.5)
                {
                    double sc = 0;
                    for (double x = ph; x < n - 1; x += P) sc += At(o, x);
                    if (sc > bestF) { bestF = sc; fine = T; phase = ph / 100; }
                }
            }
            return (Math.Floor(fine * 100 + 0.5) / 100, phase);
        }

        // Array.prototype.sort is stable (ES2019): descending by energy, ties keep their order
        static List<(double e, int st)> StableSortDesc(List<(double e, int st)> l)
        {
            var idx = new int[l.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            Array.Sort(idx, (a, b) => { int c = l[b].e.CompareTo(l[a].e); return c != 0 ? c : a.CompareTo(b); });
            var r = new List<(double e, int st)>(l.Count);
            foreach (int i in idx) r.Add(l[i]);
            return r;
        }

        // ---------------------------------------------------------------- whole song

        /// <summary>
        /// The original's playNext analysis: bass envelope, BPM, highs, sections. <paramref name="stage"/> reports 1 (BPM) and 2 (drops)
        /// like the status texts "erkenne BPM" / "erkenne Drops". A failing section step leaves <see cref="SongAnalysis.Sections"/> null.
        /// </summary>
        public static SongAnalysis Analyze(float[] interleaved, int channels, int sampleRate, double fallbackBpm, Action<int> stage = null)
        {
            var mono = ToMono(interleaved, channels);
            stage?.Invoke(1);
            var bass = OnsetEnvelope(mono, sampleRate);
            var (bpm, phase) = DetectBpm(bass.On, fallbackBpm);
            stage?.Invoke(2);
            SongSections sec = null;
            try { sec = AnalyzeSections(bass.On, bass.Env, HighEnvelope(mono, sampleRate), bpm, phase); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[AfterHour] OwnSongs: section detection failed, no light show sections: " + e.Message); sec = null; }
            return new SongAnalysis { Bpm = bpm, Phase = phase, Duration = (double)mono.Length / sampleRate, Sections = sec };
        }

        // ---------------------------------------------------------------- playback position maths (fitRate / section / timeline)

        /// <summary>
        /// fitRate: the detected tempo folded by powers of two into 0.69..1.45 of the run tempo (halved / doubled tempos), and the playback
        /// rate that makes the song run at the run tempo (1 for Original Tempo). Returns the folded "beat tempo".
        /// </summary>
        public static double FitRate(double songBpm, double runBpm, bool original, out double rate)
        {
            double b = songBpm;
            while (runBpm / b > 1.45) b *= 2;
            while (runBpm / b < 0.69) b /= 2;
            rate = original ? 1.0 : runBpm / b;
            return b;
        }

        /// <summary>Section info for the lights (the original's <c>Music.section()</c> result).</summary>
        public struct SectionInfo { public SongPart Kind; public float Prog; public int DropId, BuId; public int Bar; public double BarFraction; }

        /// <summary>Music.section() for a song time in seconds: kind, build-up progress, drop id (first beat of a drop start) and build-up id.</summary>
        public static SectionInfo SectionAt(SongSections a, double songTime)
        {
            var r = new SectionInfo { Kind = SongPart.Normal, DropId = -1, BuId = -1 };
            if (a == null || a.N == 0) return r;
            double bl = 60.0 / a.Bpm, tb = (songTime - a.Phase) / bl;
            int bar = (int)Math.Floor(tb / 4);
            r.Bar = bar; r.BarFraction = tb / 4 - bar;
            if (bar < 0 || bar >= a.N) return r;
            var kind = a.Kind[bar];
            r.Kind = kind;
            if (kind == SongPart.Buildup) { r.Prog = (float)Math.Min(1.0, (bar - a.BuStart[bar] + (tb / 4 - bar)) / a.BuLen[bar]); r.BuId = a.BuStart[bar]; }
            if (a.Drops.Contains(bar) && tb - bar * 4 < 1) r.DropId = bar;
            return r;
        }

        /// <summary>The kind name the lights use ("normal", "breakdown", "buildup", "drop").</summary>
        public static string KindName(SongPart k)
        {
            switch (k) { case SongPart.Breakdown: return "breakdown"; case SongPart.Buildup: return "buildup"; case SongPart.Drop: return "drop"; default: return "normal"; }
        }
    }
}

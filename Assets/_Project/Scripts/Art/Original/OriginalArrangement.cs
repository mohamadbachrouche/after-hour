using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// The song arrangement the lights follow (CLUB_PARTS ~817 and TrackArrangement.section ~793 of After_Hour.html):
    /// 16 bars Groove, 8 Bridge (breakdown), 8 Build-up, 16 Drop, 8 Bridge, 4 Build-up, 8 Drop. Used as the fallback
    /// clock of <see cref="OriginalLights"/> when no music reports its position (MusicPos.Running = false).
    /// </summary>
    public static class OriginalArrangement
    {
        /// <summary>What the lights need to know about the music right now (the original's <c>musicSec</c>).</summary>
        public struct Section
        {
            public string Kind;      // normal | breakdown | buildup | drop
            public float Prog;       // build-up progress 0..1
            public int DropId;       // id of the drop during its first beat, else -1
            public int BuId;         // id of the running build-up, else -1
        }

        static readonly (string kind, int bars)[] Parts =
        {
            ("normal", 16), ("breakdown", 8), ("buildup", 8), ("drop", 16), ("normal", 8), ("buildup", 4), ("drop", 8),
        };
        const int Total = 68;

        /// <summary>TrackArrangement.section(beats).</summary>
        public static Section At(double beats)
        {
            int bar = (int)System.Math.Floor(beats / 4.0);
            int b = ((bar % Total) + Total) % Total, start = 0, idx = 0;
            for (int i = 0; i < Parts.Length; i++) { if (b < start + Parts[i].bars) { idx = i; break; } start += Parts[i].bars; }
            var p = Parts[idx];
            int inBar = b - start, startBar = bar - inBar;
            double barFrac = beats / 4.0 - bar;
            return new Section
            {
                Kind = p.kind,
                Prog = p.kind == "buildup" ? (float)System.Math.Min(1.0, (inBar + barFrac) / p.bars) : 0f,
                DropId = p.kind == "drop" && inBar == 0 && beats - bar * 4 < 1 ? startBar : -1,
                BuId = p.kind == "buildup" ? startBar : -1,
            };
        }

        /// <summary>Section from the audio layer's position (ClubAudio.Music.section()).</summary>
        public static Section From(MusicPos m)
        {
            string kind = string.IsNullOrEmpty(m.PartKind) ? "normal" : m.PartKind;
            float inPart = m.PartProgress * m.PartBeats;
            return new Section
            {
                Kind = kind,
                Prog = kind == "buildup" ? Mathf.Clamp01(m.PartProgress) : 0f,
                DropId = kind == "drop" && inPart < 1f ? m.PartId : -1,
                BuId = kind == "buildup" ? m.PartId : -1,
            };
        }
    }
}

using System;
using AfterHour.Art.Original;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>
    /// Beat clock of the playing track (the original's ClubAudio.beatPosition + Music.section()). Follows the audio
    /// through dspTime (not frame time), turns the sidecar's arrangement into a <see cref="MusicPos"/> for the lights
    /// and raises <c>arena.Events.RaiseBeat()</c> on every beat and <c>RaiseDrop()</c> on the first beat of a drop
    /// part. It only raises presentation events and never touches the simulation, so these ticks are not
    /// deterministic and must not drive gameplay. <see cref="At"/> is pure so tests can check it without audio.
    /// </summary>
    public sealed class MusicClock
    {
        const int MaxCatchUpBeats = 4;
        /// <summary>Part ids are unique across loops and tracks: serial * IdSerialStride + pass * totalBars + startBar.</summary>
        const int IdSerialStride = 100000;

        Arena _arena;
        MusicSidecar _sc;
        double _dspStart;
        int _serial;
        bool _running;
        long _lastBeat = -1;

        public bool Running => _running;
        public int Bpm => _sc != null ? _sc.bpm : 0;
        /// <summary>The last sampled position (updated by <see cref="Tick"/>).</summary>
        public MusicPos Current { get; private set; }

        public void Bind(Arena arena) { _arena = arena; }

        /// <summary>Starts counting a track. <paramref name="dspStart"/> is the dspTime at which its sample 0 plays.</summary>
        public void Begin(MusicSidecar sidecar, double dspStart)
        {
            _sc = sidecar;
            _dspStart = dspStart;
            _serial++;
            _running = true;
            _lastBeat = -1;
            Current = At(_sc, 0, _serial);
        }

        public void Stop() { _running = false; Current = default; }

        long _extBeat = -1; int _extDrop = -1, _extSerial = -1;

        /// <summary>
        /// Same beat / drop events for a position that does not come from a rendered track (the player's own song, <see cref="OwnSongs"/>):
        /// a beat event for every whole beat of <paramref name="p"/> and a drop event on the first beat of a drop start
        /// (the original's dropId). <paramref name="source"/> changes with every new song so the beat counter restarts.
        /// </summary>
        public void TickExternal(in MusicPos p, int source)
        {
            Current = p;
            if (source != _extSerial) { _extSerial = source; _extBeat = -1; _extDrop = -1; }
            long beat = (long)Math.Floor(p.Beat);
            long first = _extBeat + 1;
            if (beat - first >= MaxCatchUpBeats) first = beat - MaxCatchUpBeats + 1;
            for (long b = first; b <= beat; b++)
            {
                if (_arena == null) break;
                _arena.Events.RaiseBeat();
            }
            if (p.PartKind == "drop" && p.PartProgress * p.PartBeats < 1f && p.PartId != _extDrop) { _extDrop = p.PartId; _arena?.Events.RaiseDrop(); }
            _extBeat = beat;
        }

        /// <summary>Position at an audio-system time (AudioSettings.dspTime). Not Running when no track is playing.</summary>
        public MusicPos Sample(double dspNow)
        {
            if (!_running || _sc == null) return default;
            return At(_sc, dspNow - _dspStart, _serial);
        }

        /// <summary>Call every frame with the audio-system time: updates <see cref="Current"/> and raises beat / drop events.</summary>
        public void Tick(double dspNow)
        {
            if (!_running || _sc == null) return;
            var p = At(_sc, dspNow - _dspStart, _serial);
            Current = p;
            long beat = (long)Math.Floor(p.Beat);
            long first = _lastBeat + 1;
            if (beat - first >= MaxCatchUpBeats) first = beat - MaxCatchUpBeats + 1;   // hitch: don't machine-gun events
            for (long b = first; b <= beat; b++)
            {
                if (_arena == null) break;
                _arena.Events.RaiseBeat();
                if (IsDropStart(_sc, (int)(b % _sc.TotalBeats))) _arena.Events.RaiseDrop();
            }
            _lastBeat = beat;
        }

        // ---------------------------------------------------------------- pure helpers

        /// <summary>Beats elapsed after <paramref name="seconds"/> at a tempo.</summary>
        public static double BeatAt(double seconds, double bpm) => seconds * bpm / 60.0;

        /// <summary>Whole-beat index after <paramref name="seconds"/> at a tempo.</summary>
        public static int BeatIndexAt(double seconds, double bpm) => (int)Math.Floor(BeatAt(seconds, bpm) + 1e-9);

        /// <summary>Position inside the loop in beats (wraps at totalBeats).</summary>
        public static double BeatInLoop(double beatPosition, int totalBeats)
        {
            double m = beatPosition % totalBeats;
            return m < 0 ? m + totalBeats : m;
        }

        /// <summary>The part containing a bar of the loop (index into <c>parts</c>), or -1.</summary>
        public static int PartIndexAtBar(MusicSidecar sc, int barInLoop)
        {
            for (int i = 0; i < sc.parts.Length; i++)
                if (barInLoop >= sc.parts[i].startBar && barInLoop < sc.parts[i].startBar + sc.parts[i].bars) return i;
            return -1;
        }

        /// <summary>True when <paramref name="beatInLoop"/> is the first beat of a drop part.</summary>
        public static bool IsDropStart(MusicSidecar sc, int beatInLoop)
        {
            for (int i = 0; i < sc.parts.Length; i++)
                if (sc.parts[i].startBar * 4 == beatInLoop && sc.parts[i].kind == "drop") return true;
            return false;
        }

        /// <summary>
        /// The light show's view of the music <paramref name="seconds"/> after the track started (continues across loops).
        /// Part progress is beats into the part over its beats, which for a build-up equals the original's
        /// <c>prog = (inBar + beatFraction) / bars</c>. Part ids are unique across loops and tracks (<paramref name="serial"/>).
        /// </summary>
        public static MusicPos At(MusicSidecar sc, double seconds, int serial = 0)
        {
            double beat = Math.Max(0.0, BeatAt(seconds, sc.bpm));
            int total = sc.TotalBeats;
            long pass = (long)Math.Floor(beat / total);
            double inLoop = beat - pass * total;
            int bar = (int)Math.Floor(inLoop / 4.0);
            int idx = PartIndexAtBar(sc, bar);
            if (idx < 0) idx = 0;
            var part = sc.parts[idx];
            int partBeats = part.bars * 4;
            return new MusicPos
            {
                Running = true,
                Bpm = sc.bpm,
                Seconds = Math.Max(0.0, seconds),
                Beat = beat,
                Step = (long)Math.Floor(beat * 4.0),
                PartKind = part.kind,
                PartName = part.name,
                PartId = (int)(serial * IdSerialStride + pass * sc.totalBars + part.startBar),
                PartProgress = (float)Math.Min(1.0, (inLoop - part.startBar * 4) / partBeats),
                PartBeats = partBeats,
            };
        }
    }
}

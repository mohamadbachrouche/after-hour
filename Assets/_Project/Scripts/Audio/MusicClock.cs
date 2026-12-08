using System;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Audio
{
    /// <summary>Where the music currently is (for lights and shake): kind, progress through it, silence flag.</summary>
    public struct SectionInfo
    {
        public SectionKind Kind;
        public string Name;
        public int StartBeat, LengthBeats;
        /// <summary>0..1 through the section (original <c>prog</c>).</summary>
        public float Progress;
        /// <summary>True during the last beat of a build-up (the short silence before the drop).</summary>
        public bool Silent;
        /// <summary>Increases by one at every drop start (original <c>dropId</c>: changes when a drop begins).</summary>
        public int DropId;
    }

    /// <summary>
    /// Beat clock of the music. Reads the sidecar, follows the audio via dspTime (not frame time) and
    /// raises <c>arena.Events.RaiseBeat()</c> on every beat and <c>RaiseDrop()</c> when a drop section
    /// starts. It only raises presentation events and never touches the simulation, so beat/drop ticks
    /// are NOT deterministic and must not drive gameplay. The static helpers are pure for unit tests.
    /// </summary>
    public sealed class MusicClock
    {
        const int MaxCatchUpBeats = 4;

        Arena _arena;
        MusicSidecar _sc;
        double _dspStart, _loopSeconds;
        bool _running;
        long _lastBeat = -1;
        int _dropCount;

        public bool Running => _running;
        public int Bpm => _sc != null ? _sc.bpm : 0;
        /// <summary>Beats since the track started (continues across loops; 0 before the start).</summary>
        public double BeatPosition { get; private set; }
        /// <summary>Whole beats since start.</summary>
        public long BeatIndex => (long)Math.Floor(BeatPosition);
        /// <summary>Fraction inside the current beat (0..1), like the original <c>frac</c>.</summary>
        public float BeatFraction => (float)(BeatPosition - Math.Floor(BeatPosition));
        public SectionInfo CurrentSection { get; private set; }

        public void Bind(Arena arena) { _arena = arena; }

        /// <summary>Starts counting. <paramref name="dspStart"/> is the dspTime at which sample 0 plays.</summary>
        public void Begin(MusicSidecar sidecar, double dspStart, double loopSeconds)
        {
            _sc = sidecar;
            _dspStart = dspStart;
            _loopSeconds = loopSeconds > 0 ? loopSeconds : sidecar.loopSeconds;
            _running = true;
            _lastBeat = -1; _dropCount = 0; BeatPosition = 0;
            CurrentSection = SectionAt(_sc, 0, _dropCount);
        }

        public void Stop() { _running = false; }

        /// <summary>Call every frame with the audio-system time (AudioSettings.dspTime).</summary>
        public void Tick(double dspNow)
        {
            if (!_running || _sc == null) return;
            double elapsed = dspNow - _dspStart;
            if (elapsed < 0) { BeatPosition = 0; return; }
            double secPerBeat = _loopSeconds / _sc.totalBeats;
            BeatPosition = elapsed / secPerBeat;
            long beat = (long)Math.Floor(BeatPosition);
            long first = _lastBeat + 1;
            if (beat - first >= MaxCatchUpBeats) first = beat - MaxCatchUpBeats + 1;   // hitch: don't machine-gun events
            for (long b = first; b <= beat; b++)
            {
                int inLoop = (int)(b % _sc.totalBeats);
                bool drop = IsDropStart(_sc, inLoop);
                if (drop) _dropCount++;
                CurrentSection = SectionAt(_sc, inLoop + (b == beat ? BeatFraction : 0f), _dropCount);
                if (_arena != null)
                {
                    _arena.Events.RaiseBeat();
                    if (drop) _arena.Events.RaiseDrop();
                }
            }
            _lastBeat = beat;
            CurrentSection = SectionAt(_sc, BeatInLoop(BeatPosition, _sc.totalBeats), _dropCount);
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

        /// <summary>True when <paramref name="beatInLoop"/> is the first beat of a drop section.</summary>
        public static bool IsDropStart(MusicSidecar sc, int beatInLoop)
        {
            for (int i = 0; i < sc.sections.Length; i++)
                if (sc.sections[i].startBeat == beatInLoop && sc.sections[i].Kind == SectionKind.Drop) return true;
            return false;
        }

        /// <summary>Section containing a (possibly fractional) beat position inside the loop.</summary>
        public static SectionInfo SectionAt(MusicSidecar sc, double beatInLoop, int dropId = 0)
        {
            beatInLoop = BeatInLoop(beatInLoop, Math.Max(1, sc.totalBeats));
            for (int i = 0; i < sc.sections.Length; i++)
            {
                var s = sc.sections[i];
                if (beatInLoop >= s.startBeat && beatInLoop < s.startBeat + s.lengthBeats)
                {
                    float prog = (float)((beatInLoop - s.startBeat) / s.lengthBeats);
                    var kind = s.Kind;
                    return new SectionInfo
                    {
                        Kind = kind, Name = s.name, StartBeat = s.startBeat, LengthBeats = s.lengthBeats, Progress = prog,
                        Silent = kind == SectionKind.Buildup && beatInLoop >= s.startBeat + s.lengthBeats - 1,
                        DropId = dropId,
                    };
                }
            }
            return new SectionInfo { Kind = SectionKind.Normal, Name = "", LengthBeats = 1, DropId = dropId };
        }
    }
}

using System;
using System.Collections.Generic;

namespace AfterHour.Core
{
    /// <summary>
    /// Delayed actions in simulation time (replaces Phaser's time.delayedCall). Runs as an arena
    /// system, so delays pause with the game and scale with the fixed step. Ties run in insertion order
    /// (deterministic).
    /// </summary>
    public sealed class SimScheduler : IArenaSystem
    {
        struct Job { public float At; public long Seq; public Action Act; public int Tag; }
        readonly Arena _arena;
        readonly List<Job> _jobs = new List<Job>();
        readonly List<Job> _due = new List<Job>();
        long _seq;
        public int Order => -50;

        public SimScheduler(Arena arena) { _arena = arena; }

        /// <summary>Runs <paramref name="act"/> after <paramref name="delay"/> simulated seconds. Tag lets you cancel groups.</summary>
        public void After(float delay, Action act, int tag = 0)
            => _jobs.Add(new Job { At = _arena.SimTime + Math.Max(0f, delay), Seq = _seq++, Act = act, Tag = tag });

        public void Cancel(int tag) => _jobs.RemoveAll(j => j.Tag == tag);
        public void Clear() => _jobs.Clear();
        public int Pending => _jobs.Count;

        public void SimTick(float dt)
        {
            float now = _arena.SimTime;
            _due.Clear();
            for (int i = _jobs.Count - 1; i >= 0; i--)
                if (_jobs[i].At <= now) { _due.Add(_jobs[i]); _jobs.RemoveAt(i); }
            if (_due.Count == 0) return;
            _due.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.Seq.CompareTo(b.Seq));
            foreach (var j in _due) j.Act();
        }
    }

    /// <summary>Scheduler tags used to cancel groups of delayed actions.</summary>
    public static class SchedTag
    {
        public const int None = 0, Wave = 1, Boss = 2, Player = 3, Spawn = 4;
    }
}

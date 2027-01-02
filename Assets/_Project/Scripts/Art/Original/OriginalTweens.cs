using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>Phaser easing functions used by the original (Linear default, Quad, Sine, Back).</summary>
    public static class Ease
    {
        public static float Linear(float k) => k;
        public static float QuadIn(float k) => k * k;
        public static float QuadOut(float k) => k * (2f - k);
        public static float SineOut(float k) => Mathf.Sin(k * Mathf.PI * 0.5f);
        public static float SineInOut(float k) => 0.5f * (1f - Mathf.Cos(Mathf.PI * k));
        public static float QuadInOut(float k) => k < 0.5f ? 2f * k * k : -1f + (4f - 2f * k) * k;
        /// <summary>Phaser Back.Out (overshoot 1.70158).</summary>
        public static float BackOut(float k) { k -= 1f; return k * k * (2.70158f * k + 1.70158f) + 1f; }
    }

    /// <summary>
    /// Minimal Phaser tween manager: duration, delay, ease, yoyo, repeat (extra plays, -1 = forever) and an update
    /// callback receiving the eased progress 0..1. Ticked by the Original stage with the presentation delta, so a
    /// paused game pauses its tweens (tweens.pauseAll). Why: the original drives every effect with tweens; this keeps
    /// the ported timings readable and independent of Unity coroutines or animators.
    /// </summary>
    public sealed class OriginalTweens
    {
        sealed class Tw
        {
            public float Delay, Dur, T; public Func<float, float> Ease; public Action<float> Update; public Action Done;
            public bool Yoyo; public int Repeat; public bool Dead; public object Owner;
        }

        readonly List<Tw> _list = new List<Tw>(128);
        readonly List<Tw> _add = new List<Tw>(16);
        public bool Paused;
        public int Count => _list.Count + _add.Count;

        /// <summary>Starts a tween. <paramref name="owner"/> lets <see cref="Kill"/> stop all tweens of an object.</summary>
        public void Add(float duration, Action<float> update, Action done = null, float delay = 0f, Func<float, float> ease = null,
            bool yoyo = false, int repeat = 0, object owner = null)
            => _add.Add(new Tw { Dur = Mathf.Max(0.0001f, duration), Update = update, Done = done, Delay = delay, Ease = ease ?? Ease_Linear, Yoyo = yoyo, Repeat = repeat, Owner = owner });

        static readonly Func<float, float> Ease_Linear = Ease.Linear;

        public void Kill(object owner) { foreach (var t in _list) if (t.Owner == owner) t.Dead = true; foreach (var t in _add) if (t.Owner == owner) t.Dead = true; }

        public void Clear() { _list.Clear(); _add.Clear(); }

        /// <summary>Callbacks that already failed: the same code is started again and again, so each is reported once.</summary>
        readonly HashSet<System.Reflection.MethodInfo> _failed = new HashSet<System.Reflection.MethodInfo>();

        void Report(string what, Delegate callback, Exception e)
        {
            if (callback == null || _failed.Add(callback.Method))
                Debug.LogError("[AfterHour] tween " + what + " failed (" + callback?.Method.DeclaringType?.Name + "." + callback?.Method.Name + "): " + e);
        }

        public void Tick(float dt)
        {
            if (Paused) return;
            if (_add.Count > 0) { _list.AddRange(_add); _add.Clear(); }
            for (int i = 0; i < _list.Count; i++)
            {
                var t = _list[i];
                if (t.Dead) continue;
                t.T += dt;
                float el = t.T - t.Delay;
                if (el < 0f) continue;
                float cycle = t.Dur * (t.Yoyo ? 2f : 1f);
                int plays = t.Repeat < 0 ? int.MaxValue : t.Repeat + 1;
                bool done = t.Repeat >= 0 && el >= cycle * plays;
                float inCycle = done ? cycle : el % cycle;
                float k = inCycle / t.Dur;
                if (k > 1f) k = 2f - k;        // yoyo back half
                if (done && t.Yoyo) k = 0f;
                k = Mathf.Clamp01(k);
                try { t.Update?.Invoke(t.Ease(k)); } catch (Exception e) { Report("update", t.Update, e); t.Dead = true; }
                if (done) { t.Dead = true; try { t.Done?.Invoke(); } catch (Exception e) { Report("done", t.Done, e); } }
            }
            _list.RemoveAll(t => t.Dead);
        }
    }
}

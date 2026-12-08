using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// Deterministic random number generator (xorshift128+), one per arena.
    /// Why: UnityEngine.Random is global state; several arenas running side by side
    /// (ML training) must not disturb each other, and a seed must replay a run exactly.
    /// </summary>
    public sealed class SimRandom
    {
        ulong _s0, _s1;

        public SimRandom(int seed) { Reseed(seed); }

        public void Reseed(int seed)
        {
            // splitmix64 to expand the seed into two non-zero states
            ulong z = (ulong)(uint)seed + 0x9E3779B97F4A7C15UL;
            _s0 = Mix(ref z); _s1 = Mix(ref z);
            if (_s0 == 0 && _s1 == 0) _s1 = 1;
        }

        static ulong Mix(ref ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            ulong x = z;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }

        public ulong NextULong()
        {
            ulong s1 = _s0, s0 = _s1;
            _s0 = s0;
            s1 ^= s1 << 23;
            _s1 = s1 ^ s0 ^ (s1 >> 17) ^ (s0 >> 26);
            return _s1 + s0;
        }

        /// <summary>Uniform float in [0,1).</summary>
        public float Value => (NextULong() >> 40) * (1f / (1UL << 24));

        /// <summary>Uniform float in [min,max).</summary>
        public float Range(float min, float max) => min + (max - min) * Value;

        /// <summary>Uniform int in [min,max) (max exclusive, like UnityEngine.Random).</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextULong() % (ulong)(max - min));

        public bool Chance(float p) => Value < p;

        public Vector2 InsideUnitCircle()
        {
            float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Value);
            return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
        }

        public Vector2 OnUnitCircle()
        {
            float a = Range(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>Picks an index by weight; returns -1 if all weights are zero.</summary>
        public int Weighted(float[] weights)
        {
            float sum = 0f; foreach (var w in weights) sum += Mathf.Max(0f, w);
            if (sum <= 0f) return -1;
            float r = Value * sum;
            for (int i = 0; i < weights.Length; i++) { r -= Mathf.Max(0f, weights[i]); if (r < 0f) return i; }
            return weights.Length - 1;
        }

        public void Shuffle<T>(System.Collections.Generic.IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }
    }
}

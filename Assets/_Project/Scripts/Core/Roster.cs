using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// All live entities of one arena, grouped by kind, ticked in a fixed order
    /// (player, partner, vampires, boss, projectiles, hazards, pickups) and removed at the end of a tick.
    /// Also offers the spatial queries brains need (closest enemy, enemies in radius).
    /// Why: one owner of entity lifetime per arena; no global FindObjectOfType.
    /// </summary>
    public sealed class Roster
    {
        readonly Arena _arena;
        readonly List<SimEntity>[] _byKind;
        readonly List<SimEntity> _pendingAdd = new List<SimEntity>();
        bool _ticking;

        public Roster(Arena arena)
        {
            _arena = arena;
            int n = System.Enum.GetValues(typeof(EntityKind)).Length;
            _byKind = new List<SimEntity>[n];
            for (int i = 0; i < n; i++) _byKind[i] = new List<SimEntity>();
        }

        public IReadOnlyList<SimEntity> Of(EntityKind k) => _byKind[(int)k];
        public int Count(EntityKind k) => _byKind[(int)k].Count;

        /// <summary>The (first) player body, or null.</summary>
        public SimEntity Player => _byKind[(int)EntityKind.Player].Count > 0 ? _byKind[(int)EntityKind.Player][0] : null;

        public void Add(SimEntity e)
        {
            if (_ticking) _pendingAdd.Add(e); else _byKind[(int)e.Kind].Add(e);
            _arena.Events.RaiseSpawned(e);
        }

        internal void TickAll(float dt)
        {
            _ticking = true;
            for (int k = 0; k < _byKind.Length; k++)
            {
                var list = _byKind[k];
                for (int i = 0; i < list.Count; i++) list[i].BeginTick();
            }
            for (int k = 0; k < _byKind.Length; k++)
            {
                var list = _byKind[k];
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (!e.Removed) e.SimTick(dt);
                }
            }
            _ticking = false;
            FlushAdds();
        }

        void FlushAdds()
        {
            foreach (var e in _pendingAdd) _byKind[(int)e.Kind].Add(e);
            _pendingAdd.Clear();
        }

        /// <summary>Destroys removed entities (their GameObjects) at the end of a tick.</summary>
        internal void Cleanup()
        {
            for (int k = 0; k < _byKind.Length; k++)
            {
                var list = _byKind[k];
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var e = list[i];
                    if (e == null) { list.RemoveAt(i); continue; }
                    if (!e.Removed) continue;
                    list.RemoveAt(i);
                    _arena.Events.RaiseRemoved(e);
                    DestroyGo(e.gameObject);
                }
            }
        }

        /// <summary>Removes and destroys everything (new run / tests).</summary>
        public void Clear(bool keepHeroes = false)
        {
            for (int k = 0; k < _byKind.Length; k++)
            {
                if (keepHeroes && (k == (int)EntityKind.Player || k == (int)EntityKind.Partner)) continue;
                foreach (var e in _byKind[k]) if (e != null) { _arena.Events.RaiseRemoved(e); DestroyGo(e.gameObject); }
                _byKind[k].Clear();
            }
            _pendingAdd.Clear();
        }

        /// <summary>Destroy that also works in EditMode tests (no play loop).</summary>
        static void DestroyGo(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
        }

        internal void SyncViews(float alpha)
        {
            for (int k = 0; k < _byKind.Length; k++)
            {
                var list = _byKind[k];
                for (int i = 0; i < list.Count; i++) if (list[i] != null) list[i].SyncTransform(alpha);
            }
        }

        // ---------------- queries ----------------
        /// <summary>Closest living entity of a kind to a point (within maxDist), or null.</summary>
        public SimEntity Closest(EntityKind kind, Vector2 p, float maxDist = float.MaxValue, System.Func<SimEntity, bool> filter = null)
        {
            SimEntity best = null; float bestSq = maxDist * maxDist;
            var list = _byKind[(int)kind];
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.Removed || (e is IDamageable d && !d.IsAlive)) continue;
                if (filter != null && !filter(e)) continue;
                float sq = (e.Position - p).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = e; }
            }
            return best;
        }

        /// <summary>Closest living hostile to the heroes (vampire or boss).</summary>
        public SimEntity ClosestHostile(Vector2 p, float maxDist = float.MaxValue)
        {
            var v = Closest(EntityKind.Vampire, p, maxDist, e => !(e is ITargetable t) || t.Targetable);
            var b = Closest(EntityKind.Boss, p, maxDist, e => !(e is ITargetable t) || t.Targetable);
            if (v == null) return b; if (b == null) return v;
            return (v.Position - p).sqrMagnitude <= (b.Position - p).sqrMagnitude ? v : b;
        }

        /// <summary>Fills <paramref name="results"/> with living entities of a kind inside a radius.</summary>
        public void InRadius(EntityKind kind, Vector2 p, float radius, List<SimEntity> results, bool addEntityRadius = true)
        {
            var list = _byKind[(int)kind];
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e.Removed || (e is IDamageable d && !d.IsAlive)) continue;
                float r = radius + (addEntityRadius ? e.Radius : 0f);
                if ((e.Position - p).sqrMagnitude <= r * r) results.Add(e);
            }
        }
    }

    /// <summary>Entities that can temporarily not be targeted (boss fleeing, vampire spawning in).</summary>
    public interface ITargetable { bool Targetable { get; } }
}

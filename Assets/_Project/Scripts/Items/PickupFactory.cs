using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Items
{
    /// <summary>
    /// A Pfandmarke lying on the floor. Gets pulled towards the player inside the magnet radius
    /// (Tuning.magnetRadius * (1 + stats.magnet)) and is collected within pickupRadius. Keeps lying
    /// around during the intermission (port of updateMarks).
    /// </summary>
    public sealed class MarkPickup : SimEntity
    {
        public override EntityKind Kind => EntityKind.Pickup;
        public override string VisualKey => "mark";
        public override Color VisualColor => new Color(0.35f, 0.63f, 1f);

        public override void Init(Arena arena, Vector2 pos) { base.Init(arena, pos); Radius = arena.Config.Tuning.pickupRadius; }

        public override void SimTick(float dt)
        {
            var p = Arena.Get<IPlayerInfo>()?.Body;
            if (p == null) return;
            var t = Arena.Config.Tuning;
            float radius = t.magnetRadius * (1f + Arena.Run.Stats.magnet);
            Vector2 d = p.Position - Position;
            float dist = d.magnitude;
            if (dist < radius && dist > 0.0001f) Position += d / dist * Mathf.Min(t.magnetSpeed * dt, dist);
            if (dist < t.pickupRadius)
            {
                Arena.Run.AddMarks(1);
                Arena.Events.RaiseCue(Cue.PickupCoin, Position);
                Remove();
            }
        }
    }

    /// <summary>
    /// Poison puddle left by a glowstick raver: lives toxicTime seconds and hurts the player while he
    /// stands inside the ellipse (rx 15, ry 6). The player's i-frames limit the damage rate.
    /// </summary>
    public sealed class ToxicPuddle : SimEntity
    {
        public override EntityKind Kind => EntityKind.Hazard;
        public override string VisualKey => "toxic";
        public override Color VisualColor => new Color(0.12f, 0.65f, 0.29f, 0.5f);
        float _until;

        public override void Init(Arena arena, Vector2 pos)
        {
            base.Init(arena, pos);
            _until = arena.SimTime + arena.Config.Enemies.toxicTime;
        }

        public override void SimTick(float dt)
        {
            if (Arena.SimTime > _until) { Remove(); return; }
            var p = Arena.Get<IPlayerInfo>()?.Body;
            if (p == null || Arena.Phase != RunPhase.Playing) return;
            var e = Arena.Config.Enemies;
            float dx = (p.Position.x - Position.x) / e.toxicRx, dy = (p.Position.y - Position.y) / e.toxicRy;
            if (dx * dx + dy * dy < 1f) Arena.Get<ICombat>()?.HurtPlayer(e.toxicDamage);
        }
    }

    /// <summary>The golden chest after a boss wave; RunFlow opens it when the player walks into it.</summary>
    public sealed class ChestPickup : SimEntity
    {
        public override EntityKind Kind => EntityKind.Prop;
        public override string VisualKey => "chest";
        public override Color VisualColor => new Color(1f, 0.84f, 0.16f);
        public override void SimTick(float dt) { }
    }

    /// <summary>
    /// Creates marks, toxic puddles and the chest, and applies the end-of-wave mark rules.
    /// </summary>
    public sealed class PickupFactory : IPickupFactory
    {
        readonly Arena _a;
        public PickupFactory(Arena arena) { _a = arena; }

        T Spawn<T>(string name, Vector2 pos) where T : SimEntity
        {
            var go = new GameObject(name);
            go.transform.SetParent(_a.transform, false);
            var e = go.AddComponent<T>();
            e.Init(_a, pos);
            _a.Roster.Add(e);
            return e;
        }

        public void DropMark(Vector2 pos) => Spawn<MarkPickup>("Mark", pos);
        public void SpawnToxic(Vector2 pos) => Spawn<ToxicPuddle>("Toxic", pos);
        public ChestPickup SpawnChest(Vector2 pos) => Spawn<ChestPickup>("Chest", pos);

        public int LyingMarks
        {
            get
            {
                int n = 0; var l = _a.Roster.Of(EntityKind.Pickup);
                for (int i = 0; i < l.Count; i++) if (l[i] is MarkPickup && !l[i].Removed) n++;
                return n;
            }
        }

        /// <summary>
        /// autoCollect: every lying mark is added to the run (returns +n). Otherwise, unless keepAll
        /// (Goldene Pfandflasche), round(n * lossFraction) random marks vanish (returns -lost).
        /// </summary>
        public int EndOfWaveMarks(bool autoCollect, bool keepAll, float lossFraction)
        {
            var lying = new List<MarkPickup>();
            var l = _a.Roster.Of(EntityKind.Pickup);
            for (int i = 0; i < l.Count; i++) if (l[i] is MarkPickup m && !m.Removed) lying.Add(m);
            if (lying.Count == 0) return 0;
            if (autoCollect)
            {
                _a.Run.AddMarks(lying.Count);
                var body = _a.Get<IPlayerInfo>()?.Body;
                _a.Events.RaiseCue(Cue.PickupCoin, body != null ? body.Position : lying[0].Position);
                var hp = body != null ? body.Position : lying[0].Position;
                _a.Events.RaiseFloatText("float.pfand", lying.Count, hp + new Vector2(0f, -26f), 0x5aa0ff);   // presentation only
                foreach (var m in lying) { _a.Events.RaiseMarkRemoving(m, "collect"); m.Remove(); }
                return lying.Count;
            }
            if (keepAll) return 0;
            int lost = SimMath.Round(lying.Count * lossFraction);
            _a.Rng.Shuffle(lying);
            for (int i = 0; i < lost; i++) { _a.Events.RaiseMarkRemoving(lying[i], "lost"); lying[i].Remove(); }
            var bp = _a.Get<IPlayerInfo>()?.Body;
            if (lost > 0 && bp != null) _a.Events.RaiseFloatText("float.pfandLost", lost, bp.Position + new Vector2(0f, -26f), 0x8a8890);   // presentation only
            return -lost;
        }

        public void ClearHazards()
        {
            var l = _a.Roster.Of(EntityKind.Hazard);
            for (int i = 0; i < l.Count; i++) if (l[i] is ToxicPuddle) l[i].Remove();
        }
    }
}

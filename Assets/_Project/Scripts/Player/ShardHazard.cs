using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// Glass shard left on the floor by the Scherben item: the first vampire that steps on it takes
    /// damage and the shard disappears (port of the shards loop in updateTimedEffects).
    /// </summary>
    public sealed class ShardHazard : SimEntity
    {
        public override EntityKind Kind => EntityKind.Hazard;
        public override Team Team => Team.Heroes;
        public override string VisualKey => "shard";
        public override Color VisualColor => new Color(0.75f, 0.91f, 1f);

        public override void SimTick(float dt)
        {
            var a = Arena;
            var list = a.Roster.Of(EntityKind.Vampire);
            float r = a.Config.Tuning.shardRadius;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is HostileBody h) || !h.IsAlive || !h.Targetable) continue;
                if ((h.Position - Position).sqrMagnitude >= r * r) continue;
                a.Events.RaiseSpark(Position, 0xbfe8ff);   // presentation only
                a.Get<ICombat>()?.DamageHostile(h, a.Config.Tuning.shardDamage, HitKind.Shard);
                Remove();
                return;
            }
        }
    }
}

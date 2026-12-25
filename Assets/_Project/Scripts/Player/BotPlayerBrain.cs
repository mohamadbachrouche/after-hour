using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Player
{
    /// <summary>
    /// A simple kiting bot for tests, autoplay and as the baseline opponent of ML training: keeps a
    /// distance to the closest hostile, strafes, avoids walls, shoots the closest hostile with the
    /// pistols, dashes away from danger and fires the Q ability when crowded. Uses only the arena RNG,
    /// so a seed replays the same run. Stays idle in the intermission (the run flow decides there).
    /// </summary>
    public sealed class BotPlayerBrain : IPlayerBrain, IRunResettable
    {
        /// <summary>Kite band around the closest hostile (px). Larger Aggression = closer.</summary>
        public float KiteMin = 90f, KiteMax = 120f;
        /// <summary>Scales the kite band: below 1 keeps more distance, above 1 fights closer.</summary>
        public float Aggression = 1f;
        public float DashDistance = 25f, CrowdRadius = 120f;
        public int UltCrowd = 4;

        /// <summary>
        /// Training/evaluation: also gives the partner random orders (half follow, a quarter hold, a quarter focus), so a
        /// neural partner learns them. Off by default (no extra random numbers are drawn).
        /// </summary>
        public bool GiveOrders;
        public float OrderMin = 6f, OrderMax = 14f;

        float _strafeSign = 1f, _nextFlip, _nextOrder;

        /// <summary>New run: SimTime restarts at 0, so the timers must too (the bot stopped changing its strafe direction).</summary>
        public void ResetForRun() { _strafeSign = 1f; _nextFlip = 0f; _nextOrder = 0f; }

        public PlayerCommand Decide(HeroBody body, float dt)
        {
            var cmd = new PlayerCommand { AimPoint = body.Position + body.Facing * 50f };
            var arena = body.Arena;
            if (arena == null || arena.Phase != RunPhase.Playing) return cmd;
            var pos = body.Position;

            HostileBody closest = null; float cd = float.MaxValue; int crowd = 0;
            var desired = Vector2.zero;
            for (int k = 0; k < 2; k++)
            {
                var list = arena.Roster.Of(k == 0 ? EntityKind.Vampire : EntityKind.Boss);
                for (int i = 0; i < list.Count; i++)
                {
                    if (!(list[i] is HostileBody h) || !h.IsAlive || !h.Targetable) continue;
                    float d = Vector2.Distance(pos, h.Position);
                    if (d < cd) { cd = d; closest = h; }
                    if (d <= CrowdRadius) crowd++;
                    if (d < 100f && d > 0.01f) desired += (pos - h.Position) / d * ((100f - d) / 100f);   // repel from every close hostile
                }
            }

            if (GiveOrders && arena.SimTime >= _nextOrder)
            {
                float r = arena.Rng.Value;
                cmd.Order = r < 0.5f ? PartnerOrder.Follow : r < 0.75f ? PartnerOrder.Hold : PartnerOrder.Focus;
                _nextOrder = arena.SimTime + arena.Rng.Range(OrderMin, OrderMax);
            }

            var stats = arena.Run.Stats;
            if (closest != null)
            {
                var away = (pos - closest.Position).normalized;
                float min = KiteMin / Mathf.Max(0.1f, Aggression), max = KiteMax / Mathf.Max(0.1f, Aggression);
                if (cd < min) desired += away;
                else if (cd > max) desired -= away * 0.6f;
                else
                {
                    if (arena.SimTime >= _nextFlip) { _strafeSign = arena.Rng.Chance(0.5f) ? 1f : -1f; _nextFlip = arena.SimTime + arena.Rng.Range(1.5f, 3.5f); }
                    desired += new Vector2(-away.y, away.x) * _strafeSign * 0.8f;
                }
                cmd.Move = PickDirection(arena, pos, desired);

                cmd.AimPoint = closest.Position;
                float range = arena.Config.Tuning.pistolRange * stats.pistolRange + 10f;
                cmd.Fire = cd <= range;
                if (body is IPlayerInfo info && info.UsingKatana) cmd.SwapWeapon = true;   // the bot fights with pistols only

                bool danger = cd < DashDistance || ProjectileNear(arena, pos, 45f);
                if (danger) cmd.Space = true;
                string q = arena.Run.AbilityQ;
                if (q == "ult") cmd.Q = arena.Run.UltPoints >= stats.ultCost && crowd >= UltCrowd;
                else cmd.Q = crowd >= Mathf.Max(2, UltCrowd - 1);
            }
            return cmd;
        }

        static bool ProjectileNear(Arena arena, Vector2 pos, float r)
        {
            var list = arena.Roster.Of(EntityKind.Projectile);
            for (int i = 0; i < list.Count; i++)
                if (list[i].Team == Team.Vampires && !list[i].Removed && (list[i].Position - pos).sqrMagnitude < r * r) return true;
            return false;
        }

        /// <summary>Best of 16 headings: follows the desired direction but avoids walls and obstacles.</summary>
        static Vector2 PickDirection(Arena arena, Vector2 pos, Vector2 desired)
        {
            if (desired.sqrMagnitude < 0.0004f) return Vector2.zero;
            var want = desired.normalized;
            float best = float.NegativeInfinity; var bestDir = Vector2.zero;
            float r = arena.Config.Tuning.playerRadius + 2f;
            for (int i = 0; i < 16; i++)
            {
                var dir = SimMath.FromAngle(i * Mathf.PI / 8f);
                float score = Vector2.Dot(dir, want);
                if (!arena.Geometry.IsFree(pos + dir * 14f, r)) score -= 3f;
                else if (!arena.Geometry.IsFree(pos + dir * 32f, r)) score -= 1f;
                if (score > best) { best = score; bestDir = dir; }
            }
            return bestDir;
        }
    }
}

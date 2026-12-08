using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Partner
{
    /// <summary>
    /// Pure, side-effect free helpers of the AI partner (stats per wave, follow point, target scoring,
    /// wall-avoiding steering). Kept static and free of scene state so EditMode tests and a future
    /// ML agent can reuse the exact same numbers as the scripted brain.
    /// </summary>
    public static class PartnerLogic
    {
        static readonly float[] TurnSigns = { 1f, -1f };

        /// <summary>Partner HP in a wave: maxHp + hpPerWave * (wave - 1).</summary>
        public static float MaxHpForWave(PartnerConfig c, int wave) => c.maxHp + c.hpPerWave * (Mathf.Max(1, wave) - 1);

        /// <summary>Partner bullet damage in a wave: damage + floor(wave / damagePerWaves).</summary>
        public static float DamageForWave(PartnerConfig c, int wave)
            => c.damage + (c.damagePerWaves > 0f ? Mathf.Floor(Mathf.Max(1, wave) / c.damagePerWaves) : 0f);

        /// <summary>
        /// Where a following partner wants to stand. Inside the follow band and without a threat it stays
        /// put; with a threat it tucks in behind the player (opposite side of the threat).
        /// </summary>
        public static Vector2 FollowPoint(Vector2 player, Vector2 partner, bool hasThreat, Vector2 threat, float followMin, float followMax)
        {
            float mid = (followMin + followMax) * 0.5f;
            if (hasThreat)
            {
                var away = player - threat;
                if (away.sqrMagnitude < 1e-4f) away = player - partner;
                if (away.sqrMagnitude < 1e-4f) away = Vector2.left;
                var anchor = player + away.normalized * mid;
                // already close enough to the ideal spot: do not jitter
                return (anchor - partner).sqrMagnitude < 8f * 8f ? partner : anchor;
            }
            var off = partner - player;
            float d = off.magnitude;
            if (d >= followMin && d <= followMax) return partner;
            if (d < 1e-3f) off = Vector2.left; else off /= d;
            return player + off * mid;
        }

        /// <summary>Lower is better. Closest to the partner wins, threats near the player are preferred.</summary>
        public static float ScoreTarget(float distToPartner, float distToPlayer) => distToPartner + 0.5f * distToPlayer;

        /// <summary>Index of the best candidate (lowest score) or -1.</summary>
        public static int PickBest(IReadOnlyList<Vector2> candidates, Vector2 partner, Vector2 player, float range)
        {
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float dp = Vector2.Distance(candidates[i], partner);
                if (dp > range) continue;
                float s = ScoreTarget(dp, Vector2.Distance(candidates[i], player));
                if (s < bestScore) { bestScore = s; best = i; }
            }
            return best;
        }

        /// <summary>Sum of repulsion from enemies closer than keepAway (zero if none).</summary>
        public static Vector2 Repulsion(Vector2 self, IReadOnlyList<Vector2> enemies, float keepAway)
        {
            var sum = Vector2.zero;
            for (int i = 0; i < enemies.Count; i++)
            {
                var off = self - enemies[i];
                float d = off.magnitude;
                if (d >= keepAway) continue;
                if (d < 1e-3f) { off = Vector2.right; d = 1e-3f; }
                sum += off / d * (1f - d / keepAway + 0.25f);
            }
            return sum;
        }

        /// <summary>Rotates the wanted direction away from walls: tries 0, +-45, +-90, +-135 degrees.</summary>
        public static Vector2 AvoidWalls(ArenaGeometry geo, Vector2 pos, Vector2 dir, float radius, float lookahead)
        {
            if (dir.sqrMagnitude < 1e-6f) return dir;
            var n = dir.normalized;
            if (geo.IsFree(pos + n * lookahead, radius)) return dir;
            for (int k = 1; k <= 3; k++)
                foreach (float sign in TurnSigns)
                {
                    var r = Quaternion.Euler(0, 0, sign * 45f * k) * new Vector3(n.x, n.y, 0f);
                    var v = new Vector2(r.x, r.y);
                    if (geo.IsFree(pos + v * lookahead, radius)) return v * dir.magnitude;
                }
            return dir;
        }
    }
}

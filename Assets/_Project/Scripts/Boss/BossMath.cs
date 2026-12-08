using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Boss
{
    /// <summary>Throw styles of the boss's record discs (kurz / mittel / weit / gemischt).</summary>
    public enum DiscStyle { Kurz = 0, Mittel = 1, Weit = 2, Gemischt = 3 }

    /// <summary>
    /// Pure, stateless formulas of the boss fight (fight index, hp/damage multipliers, attack lists,
    /// disc styles, pillar cover). Static and arena-free so EditMode tests and the ML environment can
    /// call them directly; ported from fight / bossHpMul / bossDmgMul / bossAttacks / bossDiscs / behindPillar.
    /// </summary>
    public static class BossMath
    {
        /// <summary>0..3: wave 10/20/30/40 and every endless boss wave uses the last fight.</summary>
        public static int FightIndex(int wave, int bossEvery = 10)
            => Mathf.Min(3, Mathf.Max(0, wave / bossEvery - 1));

        /// <summary>Endless boss cycles beyond wave 40 (n of bossHpMul / bossDmgMul).</summary>
        public static int EndlessCycles(int wave, int bossEvery = 10)
            => Mathf.Max(0, wave / bossEvery - 4);

        public static float HpMul(BossConfig c, int wave, int bossEvery = 10)
            => 1f + c.endlessHpPerCycle * EndlessCycles(wave, bossEvery);

        /// <summary>BOSS.dmgMul[fight] * (1 + endlessDmgPerCycle * n).</summary>
        public static float DmgMul(BossConfig c, int wave, int bossEvery = 10)
            => c.dmgMul[FightIndex(wave, bossEvery)] * (1f + c.endlessDmgPerCycle * EndlessCycles(wave, bossEvery));

        public static int MaxHp(BossConfig c, int wave, int bossEvery = 10)
            => SimMath.Round(c.hp[FightIndex(wave, bossEvery)] * HpMul(c, wave, bossEvery));

        public static string[] AttackList(BossConfig c, int fight)
            => fight <= 0 ? c.fight1 : fight == 1 ? c.fight2 : fight == 2 ? c.fight3 : c.fight4;

        /// <summary>Attack number <paramref name="index"/> of the cycled list of a fight.</summary>
        public static BossAttack AttackAt(BossConfig c, int fight, int index)
        {
            var l = AttackList(c, fight);
            if (l == null || l.Length == 0) return BossAttack.None;
            switch (l[index % l.Length])
            {
                case "discs": return BossAttack.Discs;
                case "scratch": return BossAttack.Scratch;
                case "bass": return BossAttack.Bass;
                case "crowd": return BossAttack.Crowd;
                default: return BossAttack.None;
            }
        }

        /// <summary>Seconds between attack starts: (1.9 on fight 1 else 2.6) * pace[fight].</summary>
        public static float AttackGap(BossConfig c, int fight)
            => (fight == 0 ? c.attackGapFirstFight : c.attackGap) * c.pace[Mathf.Clamp(fight, 0, c.pace.Length - 1)];

        public static int DiscCount(BossConfig c, DiscStyle s, int fight) => c.discCount[(int)s] + (fight >= 2 ? 1 : 0);
        public static float DiscSpread(BossConfig c, DiscStyle s) => c.discSpread[(int)s];
        public static float DiscSpeed(BossConfig c, DiscStyle s) => s == DiscStyle.Weit ? c.discSpeedFar : c.discSpeed;

        /// <summary>Out-time before the boomerang turns around; "gemischt" cycles short/medium/far.</summary>
        public static float DiscOut(BossConfig c, DiscStyle s, int k)
            => s == DiscStyle.Kurz ? c.discOut[0] : s == DiscStyle.Mittel ? c.discOut[1] : s == DiscStyle.Weit ? c.discOut[2] : c.discOut[k % 3];

        public static float ScratchTime(BossConfig c, int fight) => fight >= 2 ? c.scratchTimeLate : c.scratchTime;

        /// <summary>Is the line from a ring centre to a player's feet covered by the lower half of a pillar?</summary>
        public static bool BehindPillar(IList<Vector2> pillars, float x0, float y0, float x1, float y1)
        {
            for (int i = 0; i < pillars.Count; i++)
            {
                float px = pillars[i].x, py = pillars[i].y;
                for (int s = 1; s <= 19; s++)
                {
                    float f = s * 0.05f;
                    float x = x0 + (x1 - x0) * f, y = y0 + (y1 - y0) * f;
                    if (x >= px - 2 && x <= px + 35 && y >= py + 14 && y <= py + 50) return true;
                }
            }
            return false;
        }
    }
}

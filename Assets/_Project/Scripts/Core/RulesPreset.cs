using System;

namespace AfterHour.Core
{
    /// <summary>Which rule set a run uses. AfterHour = the current rules (default), Classic = Philipp's web game.</summary>
    public enum RulesPreset { AfterHour, Classic }

    /// <summary>
    /// Applies a rules preset to a freshly loaded <see cref="GameConfig"/> before the arena is created.
    /// Classic restores the original web game (After_Hour.html): max alive 20 + 2 × wave, type unlocks at waves
    /// 11 / 21 / 31, no wave bands, elites, traits or wave events, rewards × 1, no endless HP growth, no AI partner and the armchair at its original place
    /// (<see cref="PartnerConfig.enabledByDefault"/> = false; the shell also forces solo). Why in Core: the balance probe,
    /// the tests and the game must use the same definition of "original rules".
    /// </summary>
    public static class RulesPresets
    {
        public static RulesPreset Parse(string s)
            => string.Equals(s, "classic", StringComparison.OrdinalIgnoreCase) ? RulesPreset.Classic : RulesPreset.AfterHour;

        public static string Id(RulesPreset p) => p == RulesPreset.Classic ? "classic" : "afterhour";

        /// <summary>Changes <paramref name="c"/> in place and returns it.</summary>
        public static GameConfig Apply(GameConfig c, RulesPreset p)
        {
            if (c == null || p == RulesPreset.AfterHour) return c;
            var w = c.Waves;
            w.maxAliveBase = w.origMaxAliveBase; w.maxAlivePerWave = w.origMaxAlivePerWave;
            w.typeUnlockWave = (int[])w.origTypeUnlockWave.Clone();
            w.xpMul = 1f; w.marksMul = 1f; w.rewardMulEarly = 1f;
            foreach (var b in w.bands)
            {
                b.hpMul = 1f; b.dmgMul = 1f; b.speedMul = 1f; b.eliteChance = 0f; b.traitChance = 0f;
                b.typeWeightMul = new float[] { 1, 1, 1, 1 };
                b.tags = new string[0];
            }
            w.endlessEliteChancePerWave = 0f; w.endlessHpPerWave = 0f;
            w.events = new WaveEventDef[0];
            c.Partner.enabledByDefault = false;
            // armchair back where the original has it (the AfterHour preset moved it one floor tile right)
            var ar = c.Arena;
            float dx = ar.origArmchairPos.x - ar.armchairPos.x, dy = ar.origArmchairPos.y - ar.armchairPos.y;
            ar.armchairPos = ar.origArmchairPos;
            for (int i = 0; i < ar.boxes.Length; i++)
                if (ar.boxes[i].id == "armchair") { ar.boxes[i].x += dx; ar.boxes[i].y += dy; }
            return c;
        }
    }
}

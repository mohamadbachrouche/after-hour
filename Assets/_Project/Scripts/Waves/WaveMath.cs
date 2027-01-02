using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Waves
{
    /// <summary>Trait ids used in waves.json (see WavesConfig.traits).</summary>
    public static class TraitIds
    {
        public const string Armoured = "armoured", Fast = "fast", Shielded = "shielded",
            Regenerating = "regenerating", Splitter = "splitter", Bloodlink = "bloodlink";
    }

    /// <summary>
    /// Pure wave formulas (spawn interval, group size, HP scale with bands/endless, events, exit weights).
    /// Why separate from WaveDirector: no scene or arena needed, so EditMode tests and the ML
    /// environment can check the numbers directly.
    /// </summary>
    public static class WaveMath
    {
        public static int Steps(WavesConfig c, int wave) => Mathf.Max(0, wave - c.totalWaves);

        public static int MaxAlive(WavesConfig c, int wave) => c.MaxAlive(wave);

        /// <summary>Fraction (0..1) of the wave timer that has elapsed.</summary>
        public static float Progress(float timeLeft, float duration)
            => duration <= 0f ? 0f : Mathf.Clamp01(1f - timeLeft / duration);

        /// <summary>Seconds until the next spawn group: base interval, shortened by progress and events.</summary>
        public static float SpawnInterval(WavesConfig c, int wave, float progress, float eventMul = 1f)
            => c.SpawnInterval(wave) * (1f - c.intervalProgressCut * progress) * eventMul;

        public static int GroupSize(WavesConfig c, int wave, float progress, float eventBonus = 0f)
            => c.GroupSize(wave) + Mathf.FloorToInt(progress * c.groupProgressBonus) + Mathf.FloorToInt(eventBonus);

        /// <summary>Total HP factor of a wave: 1.05^10 steps x band x endless growth x danger (target death rate).</summary>
        public static float HpFactor(WavesConfig c, int wave)
            => c.DangerHp(wave) * c.HpScale(wave) * c.Band(wave).hpMul * (1f + c.endlessHpPerWave * Steps(c, wave));

        public static bool EventActive(WavesConfig c, WaveEventDef e, int wave)
        {
            if (wave <= c.totalWaves)
            {
                if (e.waves != null) foreach (var w in e.waves) if (w == wave) return true;
                return false;
            }
            if (e.endlessEvery <= 0) return false;
            int off = ((e.endlessOffset % e.endlessEvery) + e.endlessEvery) % e.endlessEvery;
            return wave % e.endlessEvery == off;
        }

        public static List<WaveEventDef> ActiveEvents(WavesConfig c, int wave)
        {
            var list = new List<WaveEventDef>();
            if (c.events != null) foreach (var e in c.events) if (EventActive(c, e, wave)) list.Add(e);
            return list;
        }

        public static float EventIntervalMul(IList<WaveEventDef> ev) { float m = 1f; foreach (var e in ev) m *= e.spawnIntervalMul; return m; }
        public static float EventSpeedMul(IList<WaveEventDef> ev) { float m = 1f; foreach (var e in ev) m *= e.speedMul; return m; }
        public static float EventGroupBonus(IList<WaveEventDef> ev) { float m = 0f; foreach (var e in ev) m += e.groupBonus; return m; }
        public static bool AnyBlackout(IList<WaveEventDef> ev) { foreach (var e in ev) if (e.blackout) return true; return false; }

        public static bool TypeUnlocked(WavesConfig c, int typeIndex, int wave)
            => c.typeUnlockWave == null || typeIndex >= c.typeUnlockWave.Length || wave >= c.typeUnlockWave[typeIndex];

        /// <summary>Probability that a spawned vampire is an elite (band chance + endless growth, capped).</summary>
        public static float EliteChance(WavesConfig c, int wave)
        {
            float p = c.Band(wave).eliteChance;
            int steps = Steps(c, wave);
            if (steps > 0) p += c.endlessEliteChancePerWave * steps;
            return Mathf.Min(p, Mathf.Max(c.endlessEliteChanceMax, c.Band(wave).eliteChance));
        }

        /// <summary>Exit pick weights: far exits are likelier (0.35 + (distance/100)^2).</summary>
        public static float[] ExitWeights(WavesConfig c, Vector2[] exits, Vector2 player)
        {
            var w = new float[exits.Length];
            for (int i = 0; i < exits.Length; i++)
            {
                float d = Vector2.Distance(exits[i], player) / c.exitWeightDistDiv;
                w[i] = c.exitWeightBase + d * d;
            }
            return w;
        }

        /// <summary>Localization keys for the intermission screen of a wave.</summary>
        public static List<string> ModifierKeys(GameConfig cfg, int wave)
        {
            var c = cfg.Waves;
            var keys = new List<string>();
            var band = c.Band(wave);
            if (band.tags != null) keys.AddRange(band.tags);
            foreach (var e in ActiveEvents(c, wave)) keys.Add("event." + e.id);
            for (int i = 0; i < cfg.Enemies.types.Length; i++)
                if (c.typeUnlockWave != null && i < c.typeUnlockWave.Length && c.typeUnlockWave[i] == wave && wave > 1)
                    keys.Add("mod.unlock." + cfg.Enemies.types[i].id);
            return keys;
        }
    }
}

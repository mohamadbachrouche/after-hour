using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Waves
{
    /// <summary>Outcome of one spawn roll: which type and which upgrades it gets.</summary>
    public struct SpawnRoll
    {
        public string TypeId;
        public VampireSpawnOptions Opts;
    }

    /// <summary>
    /// Pure random decisions of the wave director (type, elite, trait) using the arena RNG.
    /// Why separate: deterministic for a seed and testable without scenes.
    /// </summary>
    public static class SpawnRoller
    {
        /// <summary>Type weights: def.weight x band.typeWeightMul x event boost; locked types get 0.</summary>
        public static float[] TypeWeights(GameConfig cfg, int wave, IList<WaveEventDef> events)
        {
            var types = cfg.Enemies.types; var c = cfg.Waves; var band = c.Band(wave);
            var w = new float[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                if (!WaveMath.TypeUnlocked(c, i, wave)) continue;
                float mul = band.typeWeightMul != null && i < band.typeWeightMul.Length ? band.typeWeightMul[i] : 1f;
                w[i] = types[i].weight * mul;
                if (events != null)
                    foreach (var e in events)
                        if (!string.IsNullOrEmpty(e.forceType) && e.forceType == types[i].id) w[i] *= e.forceTypeWeightMul;
            }
            return w;
        }

        public static int PickType(GameConfig cfg, int wave, IList<WaveEventDef> events, SimRandom rng)
        {
            int i = rng.Weighted(TypeWeights(cfg, wave, events));
            return i < 0 ? 0 : i;
        }

        /// <summary>Unlocked trait ids with weights, picked randomly; "" when none is unlocked.</summary>
        public static string PickTrait(WavesConfig c, int wave, SimRandom rng)
        {
            if (c.traits == null) return "";
            var ids = new List<string>(); var ws = new List<float>();
            foreach (var t in c.traits) if (wave >= t.unlockWave) { ids.Add(t.id); ws.Add(t.weight); }
            if (ids.Count == 0) return "";
            int i = rng.Weighted(ws.ToArray());
            return i < 0 ? "" : ids[i];
        }

        public static SpawnRoll Roll(GameConfig cfg, int wave, IList<WaveEventDef> events, SimRandom rng)
        {
            var c = cfg.Waves; var band = c.Band(wave);
            float evSpeed = events != null ? WaveMath.EventSpeedMul(events) : 1f;
            var o = VampireSpawnOptions.Default;
            o.SpeedMul = evSpeed;
            int ti = PickType(cfg, wave, events, rng);
            if (rng.Chance(WaveMath.EliteChance(c, wave)))
            {
                o.Elite = true; o.HpMul = c.eliteHpMul; o.DmgMul = c.eliteDmgMul; o.RewardMul = c.eliteRewardMul;
                o.Scale = c.eliteScale; o.SpeedMul = c.eliteSpeedMul * evSpeed;
                o.Trait = PickTrait(c, wave, rng);
            }
            else if (rng.Chance(band.traitChance)) o.Trait = PickTrait(c, wave, rng);
            return new SpawnRoll { TypeId = cfg.Enemies.types[ti].id, Opts = o };
        }
    }
}

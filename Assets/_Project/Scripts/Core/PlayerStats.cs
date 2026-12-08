using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// The player's derived game values (port of statsFromRun in the web game): raw stat sums from
    /// level-up picks and owned items turned into multipliers, plus boolean/numeric item effects.
    /// Field names match the original so the port can be checked line by line.
    /// </summary>
    public sealed class PlayerStats
    {
        // ---- raw sums (for the stats sheet), indexed by EconomyConfig.statKeys
        public float[] Raw;

        // ---- derived values
        public int maxHp; public float regen, lifesteal, dmgMul, katanaDmg, pistolDmg, fireRate, katanaRate, crit,
            pistolRange, katanaRange, armor, speed, luck, interest, dodge, critDmg, elemMul, dashCd, dashDist,
            ultGain, ultDmg, ultRadius, bossDmg, magnet, knock, markChance;

        // ---- item effects (names = original `s.xxx` flags; bool flags are stored as float 0/1)
        public float fan, pierce, ricochet, markBonus, dashCharges = 1, ultCost = 40, discount, standArmor;
        public bool backSlash, dashCut, freeReroll, waveAttack, doubleShot, whirl, bassDash, ultEcho, chain, strobe,
            secondLife, bladeStorm, bloodMoon, dropBass, shadow, burn, hail, goldFlask, danceKing, autoCollect,
            shards, poppers, afterhour, fog, disco, awareness, laser, unbreakable;

        public float RawOf(EconomyConfig eco, string key) { int i = eco.StatIndex(key); return i >= 0 ? Raw[i] : 0f; }

        static readonly Dictionary<string, FieldInfo> Fields = new Dictionary<string, FieldInfo>();
        static FieldInfo FieldFor(string name)
        {
            if (!Fields.TryGetValue(name, out var f)) { f = typeof(PlayerStats).GetField(name); Fields[name] = f; }
            return f;
        }

        /// <summary>Applies one item effect ("set"/"add") to a flag field by name.</summary>
        public void ApplyEffect(ItemEffect e)
        {
            var f = FieldFor(e.flag);
            if (f == null) { Debug.LogWarning("[AfterHour] unknown item effect " + e.flag); return; }
            if (f.FieldType == typeof(bool)) f.SetValue(this, e.value != 0f);
            else if (f.FieldType == typeof(float))
                f.SetValue(this, e.op == "add" ? (float)f.GetValue(this) + e.value : e.value);
        }
    }

    /// <summary>A level-up pick: upgrade id + rarity tier (0..4).</summary>
    [System.Serializable]
    public struct UpgradePick { public string id; public int tier; public UpgradePick(string i, int t) { id = i; tier = t; } }

    /// <summary>
    /// Pure stat calculation (statsFromRun / rawFromRun / armorFactor). Static and side-effect free so
    /// it can be unit-tested and reused by the training environment.
    /// </summary>
    public static class StatsCalculator
    {
        public static PlayerStats Compute(GameConfig cfg, IList<UpgradePick> picks, ICollection<string> owned)
        {
            var eco = cfg.Economy; var t = cfg.Tuning;
            var s = new PlayerStats { Raw = new float[eco.statKeys.Length], ultCost = t.ultCost };
            s.Raw[eco.StatIndex("maxHp")] = t.baseMaxHp;
            if (picks != null)
                foreach (var p in picks)
                {
                    var up = eco.Upgrade(p.id); if (up == null) continue;
                    int i = eco.StatIndex(up.stat); if (i >= 0) s.Raw[i] += EconomyConfig.UpgradeValue(up, p.tier);
                }
            if (owned != null)
                foreach (var it in eco.items)
                {
                    if (!owned.Contains(it.id)) continue;
                    foreach (var e in it.effects) s.ApplyEffect(e);
                    foreach (var sv in it.stats) { int i = eco.StatIndex(sv.stat); if (i >= 0) s.Raw[i] += sv.value; }
                }
            float R(string k) => s.Raw[eco.StatIndex(k)];
            s.maxHp = Mathf.Max(1, SimMath.Round(R("maxHp")));
            s.regen = Mathf.Max(0, R("regen"));
            s.lifesteal = Mathf.Max(0, R("lifesteal") / 100f) * (s.bloodMoon ? 2 : 1);
            s.dmgMul = Mathf.Max(t.minDmgMul, 1 + R("dmgPct") / 100f);
            s.katanaDmg = R("meleeDmg");
            s.pistolDmg = R("rangedDmg");
            s.fireRate = Mathf.Max(t.minFireRate, 1 + R("atkSpeed") / 100f);
            s.katanaRate = s.fireRate;
            s.crit = Mathf.Max(0, R("crit") / 100f);
            s.pistolRange = Mathf.Max(t.minPistolRange, 1 + R("range") / 100f);
            s.katanaRange = Mathf.Max(t.minKatanaRange, 1 + R("range") / 200f);
            s.armor = R("armor");
            s.speed = Mathf.Max(t.minSpeed, 1 + R("speed") / 100f);
            s.luck = R("luck") / 100f;
            s.interest = Mathf.Max(0, R("interest")) / 100f;
            s.dodge = Mathf.Min(t.maxDodge, Mathf.Max(0, R("dodge") / 100f));
            s.critDmg = R("critDmg") / 100f;
            s.elemMul = 1 + R("elemPct") / 100f;
            s.dashCd = t.dashCooldown * (1 - Mathf.Min(t.maxDashCdReduction, -R("dashCdPct") / 100f));
            s.dashDist = 1 + R("dashDist") / 100f;
            s.ultGain = R("ultGain") / 100f;
            s.ultDmg = 1 + R("ultDmg") / 100f;
            s.ultRadius = 1 + R("ultRadius") / 100f;
            s.bossDmg = 1 + R("bossDmg") / 100f;
            s.magnet = R("magnet") / 100f;
            s.knock = R("knock") / 100f;
            s.markChance = Mathf.Min(1f, t.baseMarkChance * (1 + Mathf.Max(-100f, R("luck")) / 100f));
            return s;
        }

        /// <summary>Brotato armour: 15 armour = half damage; negative armour increases damage.</summary>
        public static float ArmorFactor(float a, float halfAt = 15f)
            => a >= 0 ? 1f / (1f + a / halfAt) : (halfAt - 2f * a) / (halfAt - a);

        /// <summary>Damage the player takes after armour (min 1, rounded like the original).</summary>
        public static int PlayerDamageTaken(float dmg, float armour, float halfAt = 15f)
            => Mathf.Max(1, SimMath.Round(dmg * ArmorFactor(armour, halfAt)));
    }
}

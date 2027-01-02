using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// All tunable numbers of the game. The JSON files in Assets/_Project/Config/ are the source of
    /// truth; the field defaults below are the original web-game values and are only used to
    /// (re)generate those files (Tools > AfterHour > Export Default Config).
    /// Why JSON: one shared source for the game, the tests and the future ML training environment;
    /// tuning never needs a code change. Units: web pixels, seconds, per-second rates.
    /// </summary>
    [Serializable]
    public partial class GameConfig
    {
        public ArenaConfig Arena = new ArenaConfig();
        public TuningConfig Tuning = new TuningConfig();
        public EnemiesConfig Enemies = new EnemiesConfig();
        public WavesConfig Waves = new WavesConfig();
        public BossConfig Boss = new BossConfig();
        public AbilitiesConfig Abilities = new AbilitiesConfig();
        public EconomyConfig Economy = new EconomyConfig();
        public PartnerConfig Partner = new PartnerConfig();

        /// <summary>File name per section (inside the config folder).</summary>
        public static readonly string[] Files = { "arena.json", "tuning.json", "enemies.json", "waves.json", "boss.json", "abilities.json", "economy.json", "partner.json" };

        object Section(int i) => i switch
        {
            0 => Arena, 1 => Tuning, 2 => Enemies, 3 => Waves, 4 => Boss, 5 => Abilities, 6 => Economy, _ => Partner
        };

        /// <summary>Builds a config from JSON texts (same order as <see cref="Files"/>; null = keep defaults).</summary>
        public static GameConfig FromJson(IList<string> texts)
        {
            var c = new GameConfig();
            for (int i = 0; i < Files.Length && i < texts.Count; i++)
                if (!string.IsNullOrEmpty(texts[i])) JsonUtility.FromJsonOverwrite(texts[i], c.Section(i));
            c.Economy.BuildIndex();
            return c;
        }

        /// <summary>Loads all sections from a folder on disk (editor, tests, training tools).</summary>
        public static GameConfig LoadFromFolder(string folder)
        {
            var texts = new string[Files.Length];
            for (int i = 0; i < Files.Length; i++)
            {
                var p = Path.Combine(folder, Files[i]);
                texts[i] = File.Exists(p) ? File.ReadAllText(p) : null;
            }
            return FromJson(texts);
        }

        /// <summary>Writes all sections as JSON (used by the editor exporter).</summary>
        public void SaveToFolder(string folder)
        {
            Directory.CreateDirectory(folder);
            for (int i = 0; i < Files.Length; i++)
                File.WriteAllText(Path.Combine(folder, Files[i]), JsonUtility.ToJson(Section(i), true));
        }

        public static GameConfig Defaults() { var c = new GameConfig(); c.Economy.BuildIndex(); return c; }
    }

    // =====================================================================================
    /// <summary>Arena layout in web pixels (640 x 360), taken 1:1 from the original.</summary>
    [Serializable]
    public class ArenaConfig
    {
        public float width = 640, height = 360;
        public Vector2 playerSpawn = new Vector2(320, 230);
        public Vector2 partnerSpawn = new Vector2(290, 240);
        public Vector2 chestPos = new Vector2(320, 214);
        public float chestRadius = 20f;
        /// <summary>Solid boxes (x,y,w,h). DJ booth does not block bullets ("bullets fly over the booth").</summary>
        public ObstacleBox[] boxes =
        {
            B("wall_top", 0, 0, 640, 30), B("wall_left", 0, 0, 12, 360), B("wall_right", 628, 0, 12, 360), B("wall_bottom", 0, 348, 640, 12),
            B("dj_booth", 236, 0, 168, 102, false),
            B("speaker_l", 194, 30, 28, 34), B("speaker_r", 418, 30, 28, 34),
            B("corner_l", 12, 28, 50, 40), B("corner_r", 578, 28, 50, 40),
            B("bar_counter", 572, 108, 22, 160), B("bar_back", 610, 88, 18, 204),
            B("stool_1", 552, 130, 14, 12), B("stool_2", 552, 172, 14, 12), B("stool_3", 552, 214, 14, 12), B("stool_4", 552, 256, 14, 12),
            // pillars: collision block at (px, py+20, 33, 27)
            B("pillar_0", 135, 128, 33, 27), B("pillar_1", 135, 230, 33, 27), B("pillar_2", 472, 128, 33, 27), B("pillar_3", 472, 230, 33, 27),
            B("sofa", 13, 152, 32, 86), B("armchair", 77, 121, 34, 24),
        };
        public ObstacleCircle[] circles = new ObstacleCircle[0];
        /// <summary>Exit spawn points (EXITS[].spawn) and their EXIT-sign positions.</summary>
        public Vector2[] exits = { new Vector2(108, 42), new Vector2(532, 42), new Vector2(108, 330), new Vector2(532, 330) };
        public Vector2[] exitSigns = { new Vector2(108, 4), new Vector2(532, 4), new Vector2(108, 353), new Vector2(532, 353) };
        /// <summary>Pillar art anchors (PILLARS) — bass rings are blocked behind them.</summary>
        public Vector2[] pillars = { new Vector2(135, 108), new Vector2(135, 210), new Vector2(472, 108), new Vector2(472, 210) };
        public Rect barZone = new Rect(515, 90, 97, 202);
        public Vector2 sofaPos = new Vector2(13, 150), armchairPos = new Vector2(77, 114);
        public float lampY = 13f, axis = 323f;
        public float[] lampX = { 163, 203, 243, 283, 323, 363, 403, 443, 483 };
        /// <summary>Clamp rectangle for ability targets (x 20..620, y 30..334).</summary>
        public Rect abilityClamp = new Rect(20, 30, 600, 304);

        static ObstacleBox B(string id, float x, float y, float w, float h, bool bullets = true)
            => new ObstacleBox { id = id, x = x, y = y, w = w, h = h, blocksProjectiles = bullets };

        public ArenaGeometry BuildGeometry()
        {
            var g = new ArenaGeometry(new Rect(0, 0, width, height));
            g.Boxes.AddRange(boxes); g.Circles.AddRange(circles);
            return g;
        }
    }

    // =====================================================================================
    /// <summary>Player, weapon and general combat numbers (TUNING + stat formulas).</summary>
    [Serializable]
    public class TuningConfig
    {
        [Header("Test mode / Frau Muschel (settings of the original)")]
        public float testDamageMul = 10f;       // test mode: factor on all hero damage
        public float autoAimKatanaMargin = 6f;  // px added to the katana radius when the auto-aim looks for a target
        [Header("Player")]
        public float playerSpeed = 105f;
        public float playerRadius = 6f;
        public float baseMaxHp = 100f;
        public float hurtInvuln = 0.6f;
        public float dodgeInvuln = 0.3f;
        public float blockInvuln = 0.6f;
        public float weaponSwitchCooldown = 0.2f;
        public float playerKnockSpeed = 220f, playerKnockTime = 0.14f;
        public float standStillSpeed = 5f;
        [Header("Pistols")]
        public float pistolDamage = 2f, pistolCooldown = 0.278f, bulletSpeed = 300f, pistolRange = 134f;
        public float pistolHandOffset = 12f, fanSpread = 0.16f, bulletRadius = 1.5f;
        [Header("Katana")]
        public float katanaDamage = 4f, katanaCooldown = 1.0f, katanaRadius = 30f, katanaArc = Mathf.PI / 2f, katanaReachBonus = 12f;
        public int whirlEvery = 4;
        [Header("Dash")]
        public float dashDuration = 0.15f, dashSpeed = 450f, dashCooldown = 5f, dashMinCooldown = 1f, dashCutDamage = 5f, dashCutRadius = 16f;
        [Header("Ult (pressure wave)")]
        public float ultRadius = 135f, ultDamage = 24f, ultDuration = 0.42f, ultCost = 40f, ultEchoDelay = 1f;
        [Header("Wave shot (Kick-Drum)")]
        public float waveShotSpeed = 260f, waveShotRange = 210f, waveShotCooldown = 1f, waveShotRadius = 7f;
        [Header("Pickups")]
        public float magnetRadius = 42f, magnetSpeed = 200f, pickupRadius = 7f;
        [Header("Damage formulas")]
        public float armourHalfAt = 15f;                 // 15 armour = half damage (Brotato)
        public float knockback = 70f, knockTime = 0.08f;
        public float lifestealCooldown = 0.1f;
        public float baseCritMultiplier = 2f;
        public float blastEllipseY = 0.65f;              // blasts are ellipses (y squashed)
        [Header("Timed item effects")]
        public float discoEvery = 5f, discoDamage = 8f;
        public float fogEvery = 8f, fogRadius = 55f, fogSlowTime = 2f, fogSlowMul = 0.5f;
        public float shardEvery = 10f, shardDamage = 10f, shardRadius = 10f;
        public float poppersEvery = 15f, poppersTime = 3f, poppersMul = 1.4f;
        public float laserEvery = 3f, laserDamage = 15f, laserWidth = 10f, laserLength = 700f;
        public float dropBassEvery = 8f, dropBassRadius = 80f, dropBassDamage = 10f;
        public float strobeEvery = 6f, strobeSlowTime = 1.5f, strobeSlowMul = 0.5f;
        public float danceKingEvery = 2f, danceKingMul = 1.3f;
        public float bloodMoonTime = 3f, bloodMoonSpeed = 1.15f;
        public float chainRadius = 34f, chainDamage = 2f;
        public float burnDps = 2f, burnTime = 3f;
        public float bassDashRadius = 40f, bassDashDamage = 8f;
        public float shadowTime = 1f;
        public float secondLifeInvuln = 1.5f, secondLifeBlastRadius = 90f, secondLifeBlastDamage = 10f;
        public float unbreakableInvuln = 3f;
        public float hailEvery = 3f;  // every 3rd volley
        [Header("Stat clamps (statsFromRun)")]
        public float minFireRate = 0.25f, minPistolRange = 0.3f, minKatanaRange = 0.5f, minSpeed = 0.3f, maxDodge = 0.6f, maxDashCdReduction = 0.6f, minDmgMul = 0.1f, maxDiscount = 0.9f;
        public float baseMarkChance = 0.4f;
    }

    // =====================================================================================
    /// <summary>One vampire type (ENEMIES table).</summary>
    [Serializable]
    public class EnemyDef
    {
        public string id;
        public float hp, speed, damage;
        public int marks, ult, xp;
        public float radius;
        public float weight;
        public bool zigzag, toxic, knock, ranged;
        public float visualScale = 1f;
        public Color color = Color.white;
    }

    [Serializable]
    public class EnemiesConfig
    {
        public EnemyDef[] types =
        {
            new EnemyDef { id = "raver", hp = 5, speed = 40, damage = 10, marks = 1, ult = 1, xp = 1, radius = 8, weight = 1f, color = new Color(0.55f, 0.35f, 0.95f) },
            new EnemyDef { id = "raver_glow", hp = 4, speed = 72, damage = 8, marks = 1, ult = 2, xp = 2, radius = 7, weight = 0.7f, zigzag = true, toxic = true, visualScale = 0.9f, color = new Color(0.2f, 1f, 0.45f) },
            new EnemyDef { id = "raver_tank", hp = 16, speed = 26, damage = 15, marks = 5, ult = 3, xp = 3, radius = 11, weight = 0.35f, knock = true, visualScale = 1.35f, color = new Color(0.95f, 0.25f, 0.3f) },
            new EnemyDef { id = "raver_thrower", hp = 8, speed = 36, damage = 6, marks = 2, ult = 4, xp = 2, radius = 8, weight = 0.3f, ranged = true, color = new Color(1f, 0.65f, 0.15f) },
        };
        [Header("Zigzag (glowstick raver)")]
        public float zigzagFreq = 8f, zigzagAmp = 0.9f;
        [Header("Thrower")]
        public float fleeDist = 110f, strafeDist = 160f, strafeMul = 0.6f, throwRange = 210f;
        public float firstThrowMin = 2.5f, firstThrowRand = 2f, throwMin = 3.8f, throwRand = 1.2f;
        public float bottleFlight = 0.95f, bottleLead = 0.15f, bottleHitRadius = 13f, bottleArc = 50f;
        [Header("Toxic puddle (glowstick raver death)")]
        public float toxicTime = 4.5f, toxicRx = 15f, toxicRy = 6f, toxicDamage = 4f;
        [Header("Attack slots (only this many melee vampires attack at once; 0 = off)")]
        public int attackSlots = 4;             // around the player
        public int partnerAttackSlots = 3;      // around each partner (slots per hero)
        public float slotWaitRadius = 70f;      // px from the player: vampires without a slot wait on this ring
        public float slotWaitBand = 24f;        // ring thickness before they chase again
        public float slotHysteresis = 12f;      // px a holder may be farther than a rival and keep its slot
        public bool slotOwnerOnly = false;      // a slot holder only hurts the hero whose slot it holds (not any hero it touches)
        [Header("Spawn")]
        public float spawnFadeIn = 0.3f;
        public float separation = 1f;
        [Header("Hypnosis / death")]
        public float danceSpeed = 60f;
        public float dustTime = 0.38f;          // turnToDust: seconds a dead vampire takes to crumble
        public float dustShadowTime = 0.4f;     // turnToDust: seconds its shadow takes to fade

        public EnemyDef Get(string id) { foreach (var t in types) if (t.id == id) return t; return types[0]; }
        public int IndexOf(string id) { for (int i = 0; i < types.Length; i++) if (types[i].id == id) return i; return 0; }
    }

    // =====================================================================================
    /// <summary>A band of waves sharing the same upgrades (new late-game scaling, SPEC §3.2).</summary>
    [Serializable]
    public class WaveBand
    {
        public int fromWave, toWave;            // inclusive
        public float hpMul = 1f, dmgMul = 1f, speedMul = 1f;
        public float eliteChance;               // per spawned vampire
        public float traitChance;               // non-elites with one random trait
        public float[] typeWeightMul = { 1, 1, 1, 1 };   // per EnemiesConfig.types index
        public string[] tags = new string[0];   // localization keys shown on the intermission screen
    }

    /// <summary>Optional vampire trait (elites always get one).</summary>
    [Serializable]
    public class TraitDef
    {
        public string id;                       // armoured, fast, shielded, regenerating, splitter, bloodlink
        public int unlockWave = 1;
        public float weight = 1f;
        public float value;                     // meaning depends on trait
        public float value2;
    }

    /// <summary>Special wave rule (blackout, rush, tank wave...).</summary>
    [Serializable]
    public class WaveEventDef
    {
        public string id;                       // blackout, rush, tankwave, glowparty
        public int[] waves = new int[0];        // explicit waves within the 40-wave run
        public int endlessEvery;                // in endless mode: every N waves (offset by endlessOffset)
        public int endlessOffset;
        public float spawnIntervalMul = 1f, speedMul = 1f, groupBonus;
        public string forceType = "";           // weight boost for this type
        public float forceTypeWeightMul = 1f;
        public bool blackout;
    }

    /// <summary>
    /// Target death rate of a group of waves: of 100 players who reach the group, how many should lose their run in it.
    /// The curve was measured with the human-like test player (tools/headless/balance.py): at danger[i], deathPct[i] of them died.
    /// Changing targetDeathPct is enough, the game looks up the danger that belongs to it.
    /// </summary>
    [Serializable]
    public class DeathRateGroup
    {
        public int fromWave, toWave;            // inclusive
        public float targetDeathPct;
        public float[] danger = new float[0], deathPct = new float[0];   // measured points with scripted vampires, both rising
        public float[] dangerNetwork = new float[0], deathPctNetwork = new float[0];   // and with the network playing the vampires

        /// <summary>The danger for the target, straight lines between the measured points, limited to them.</summary>
        public float Danger(bool network) => network && dangerNetwork.Length > 0 ? Lookup(dangerNetwork, deathPctNetwork) : Lookup(danger, deathPct);

        float Lookup(float[] danger, float[] deathPct)
        {
            int n = Mathf.Min(danger.Length, deathPct.Length);
            if (n == 0) return 0f;
            if (targetDeathPct <= deathPct[0]) return danger[0];
            for (int i = 1; i < n; i++)
                if (targetDeathPct <= deathPct[i])
                    return Mathf.Lerp(danger[i - 1], danger[i], Mathf.InverseLerp(deathPct[i - 1], deathPct[i], targetDeathPct));
            return danger[n - 1];
        }
    }

    [Serializable]
    public class WavesConfig
    {
        public int totalWaves = 40;
        public int bossEvery = 10;
        public float durationShort = 30f, durationLong = 45f; public int longFromWave = 21;
        [Header("Spawn formula")]
        public float firstSpawnDelay = 1.2f, telegraphTime = 1f, endDelay = 1.1f;
        public float intervalBase = 2.0f, intervalPerWave = 0.04f, intervalMin = 0.55f, intervalProgressCut = 0.5f;
        public int groupBase = 1, groupEveryWaves = 5; public float groupProgressBonus = 2f;
        /// <summary>NEW: max alive = maxAliveBase + maxAlivePerWave * wave (original: 20 + 2w).</summary>
        public float maxAliveBase = 10f, maxAlivePerWave = 1f;
        public float spawnJitterX = 14f, spawnJitterY = 4f;
        public float exitWeightBase = 0.35f, exitWeightDistDiv = 100f;
        [Header("Type unlocks (NEW: earlier than original 11/21/31)")]
        public int[] typeUnlockWave = { 1, 22, 14, 6 };       // raver, glow, tank, thrower
        [Header("HP scaling (original): 1.05^10 per 10 waves")]
        public float hpStepBase = 1.6288946f; public int hpStepWaves = 10;
        public float endlessDmgPerWave = 0.05f;
        public float endlessHpPerWave = 0.06f;
        [Header("Rewards (compensate for fewer vampires)")]
        public float xpMul = 1.15f, marksMul = 1.2f;
        public float rewardMulEarly = 0.85f; public int rewardMulFullFromWave = 12;
        [Header("Elites")]
        public float eliteHpMul = 2.5f, eliteDmgMul = 1.25f, eliteScale = 1.35f, eliteRewardMul = 3f, eliteSpeedMul = 1.05f;
        [Header("Splitter children")]
        public float splitChildScale = 0.7f, splitChildReward = 0.5f;   // size and reward multipliers
        public WaveBand[] bands =
        {
            new WaveBand { fromWave = 1, toWave = 5, hpMul = 1.0f, dmgMul = 1.0f, tags = new string[0] },
            new WaveBand { fromWave = 6, toWave = 10, hpMul = 1.15f, dmgMul = 1.0f, eliteChance = 0.0f, traitChance = 0f, tags = new[] { "mod.hp_up" } },
            new WaveBand { fromWave = 11, toWave = 15, hpMul = 1.3f, dmgMul = 1.1f, eliteChance = 0.04f, traitChance = 0.05f, tags = new[] { "mod.hp_up", "mod.dmg_up", "mod.elites" } },
            new WaveBand { fromWave = 16, toWave = 20, hpMul = 1.45f, dmgMul = 1.15f, speedMul = 1.03f, eliteChance = 0.06f, traitChance = 0.08f, typeWeightMul = new float[] { 1, 1, 1.3f, 1.3f }, tags = new[] { "mod.hp_up", "mod.dmg_up", "mod.elites", "mod.traits" } },
            new WaveBand { fromWave = 21, toWave = 25, hpMul = 1.6f, dmgMul = 1.25f, speedMul = 1.05f, eliteChance = 0.08f, traitChance = 0.12f, typeWeightMul = new float[] { 1, 1.3f, 1.5f, 1.5f }, tags = new[] { "mod.hp_up", "mod.dmg_up", "mod.speed_up", "mod.elites", "mod.traits" } },
            new WaveBand { fromWave = 26, toWave = 30, hpMul = 1.8f, dmgMul = 1.35f, speedMul = 1.08f, eliteChance = 0.11f, traitChance = 0.18f, typeWeightMul = new float[] { 1, 1.6f, 1.8f, 1.8f }, tags = new[] { "mod.hp_up", "mod.dmg_up", "mod.speed_up", "mod.elites_more", "mod.traits_more" } },
            new WaveBand { fromWave = 31, toWave = 35, hpMul = 2.0f, dmgMul = 1.45f, speedMul = 1.1f, eliteChance = 0.14f, traitChance = 0.25f, typeWeightMul = new float[] { 1, 2f, 2f, 2f }, tags = new[] { "mod.hp_up", "mod.dmg_up", "mod.speed_up", "mod.elites_more", "mod.traits_more" } },
            new WaveBand { fromWave = 36, toWave = 40, hpMul = 2.25f, dmgMul = 1.6f, speedMul = 1.12f, eliteChance = 0.18f, traitChance = 0.32f, typeWeightMul = new float[] { 1, 2.2f, 2.2f, 2.2f }, tags = new[] { "mod.hp_up", "mod.dmg_up", "mod.speed_up", "mod.elites_more", "mod.traits_more" } },
            new WaveBand { fromWave = 41, toWave = 9999, hpMul = 2.25f, dmgMul = 1.6f, speedMul = 1.12f, eliteChance = 0.2f, traitChance = 0.4f, typeWeightMul = new float[] { 1, 2.5f, 2.5f, 2.5f }, tags = new[] { "mod.endless" } },
        };
        /// <summary>Reward multiplier for a wave: ramps from rewardMulEarly to 1 (then times xpMul / marksMul).</summary>
        public float RewardRamp(int wave)
            => Mathf.Lerp(rewardMulEarly, 1f, Mathf.Clamp01((wave - 1f) / Mathf.Max(1, rewardMulFullFromWave - 1)));
        public float WaveDuration(int wave) => wave < longFromWave ? durationShort : durationLong;
        public bool IsBossWave(int wave) => wave > 0 && wave % bossEvery == 0;
        public int MaxAlive(int wave) => Mathf.FloorToInt((maxAliveBase + maxAlivePerWave * wave) * DangerSpawn(wave));
        public float SpawnInterval(int wave) => Mathf.Max(intervalMin, intervalBase - wave * intervalPerWave) / DangerSpawn(wave);
        public int GroupSize(int wave) => groupBase + wave / groupEveryWaves;
        [Header("Balance: target death rate per group of waves")]
        public DeathRateGroup[] deathRates = new DeathRateGroup[0];      // none = danger 0 = the plain numbers above
        /// <summary>What one step of danger does to the vampires (factors, multiplied once per step) and to the boss.</summary>
        public float dangerHpMul = 1.5f, dangerDmgMul = 1.15f, dangerSpeedMul = 1.05f, dangerSpawnMul = 1.1f;
        public float dangerSpeedMax = 1.6f;      // vampires never get faster than this factor through danger
        /// <summary>The team network lets go of a player below this share of health and presses fully above the other one.</summary>
        public float letGoBelowHp = 0.25f, pressAboveHp = 0.7f;
        /// <summary>Set when the team network plays the vampires of this arena.</summary>
        [NonSerialized] public bool NetworkVampires;
        /// <summary>How dangerous a wave is beyond the plain numbers; 0 = plain numbers, endless waves use the last group.</summary>
        public float Danger(int wave)
        {
            if (deathRates == null || deathRates.Length == 0) return 0f;
            foreach (var g in deathRates) if (wave <= g.toWave) return g.Danger(NetworkVampires);
            return deathRates[deathRates.Length - 1].Danger(NetworkVampires);
        }
        public float DangerHp(int wave) => Mathf.Pow(dangerHpMul, Danger(wave));
        public float DangerDamage(int wave) => Mathf.Pow(dangerDmgMul, Danger(wave));
        public float DangerSpeed(int wave) => Mathf.Min(dangerSpeedMax, Mathf.Pow(dangerSpeedMul, Danger(wave)));
        public float DangerSpawn(int wave) => Mathf.Pow(dangerSpawnMul, Danger(wave));
        public float HpScale(int wave) => Mathf.Pow(hpStepBase, (wave - 1) / hpStepWaves);
        public WaveBand Band(int wave) { foreach (var b in bands) if (wave >= b.fromWave && wave <= b.toWave) return b; return bands[bands.Length - 1]; }
        public float endlessEliteChancePerWave = 0.005f, endlessEliteChanceMax = 0.5f;
        public TraitDef[] traits =
        {
            new TraitDef { id = "armoured", unlockWave = 11, weight = 1f, value = 0.4f },          // 40 % damage reduction
            new TraitDef { id = "fast", unlockWave = 11, weight = 1f, value = 1.35f },             // speed multiplier
            new TraitDef { id = "shielded", unlockWave = 14, weight = 1f, value = 1f },            // hits absorbed
            new TraitDef { id = "regenerating", unlockWave = 18, weight = 0.8f, value = 0.04f },   // fraction of max HP per second
            new TraitDef { id = "splitter", unlockWave = 21, weight = 0.7f, value = 2f, value2 = 0.4f }, // children, HP fraction
            new TraitDef { id = "bloodlink", unlockWave = 25, weight = 0.6f, value = 60f, value2 = 1.5f }, // radius, heal per second
        };
        public WaveEventDef[] events =
        {
            new WaveEventDef { id = "blackout", waves = new[] { 7, 17, 27, 37 }, endlessEvery = 10, endlessOffset = 7, blackout = true },
            new WaveEventDef { id = "rush", waves = new[] { 13, 23, 33, 39 }, endlessEvery = 10, endlessOffset = 3, spawnIntervalMul = 0.6f, speedMul = 1.15f, groupBonus = 1 },
            new WaveEventDef { id = "tankwave", waves = new[] { 16, 26, 36 }, endlessEvery = 10, endlessOffset = 6, forceType = "raver_tank", forceTypeWeightMul = 5f, spawnIntervalMul = 1.2f },
            new WaveEventDef { id = "glowparty", waves = new[] { 24, 34 }, endlessEvery = 10, endlessOffset = 4, forceType = "raver_glow", forceTypeWeightMul = 5f },
        };
    }

    // =====================================================================================
    /// <summary>Boss "Count 909" (the original name; the 3D port called him Bvici): fights at waves 10/20/30/40.</summary>
    [Serializable]
    public class BossConfig
    {
        public string displayName = "Count 909";
        public float[] hp = { 300, 550, 850, 1300 };
        public float[] dmgMul = { 1f, 1.2f, 1.4f, 1.6f };
        public float[] pace = { 1f, 0.85f, 0.72f, 0.6f };
        public float contact = 15, disc = 12, bass = 20, scratch = 18;
        public Vector2 home = new Vector2(320, 66), coffin = new Vector2(263, 60);
        public float floorY = 150f, radius = 15f;
        public float introDelayFromDj = 0.9f, introDelayFromCoffin = 1.7f;
        public float jumpTime = 0.65f, jumpDelay = 0.3f, firstAttackDelay = 1.2f;
        public float jumpArc = 40f;              // jump height in px (intro jump and jump back to the desk)
        public float coffinLeaveTime = 0.8f;     // coffin -> desk walk (300 ms delay + 500 ms)
        public float attackGapFirstFight = 1.9f, attackGap = 2.6f;
        public float wanderSpeed = 50f, wanderRetarget = 3f; public Rect wanderArea = new Rect(60, 120, 460, 190);
        [Header("Attacks per fight (cycled)")]
        public string[] fight1 = { "discs" };
        public string[] fight2 = { "discs", "discs", "scratch" };
        public string[] fight3 = { "discs", "bass", "discs", "scratch" };
        public string[] fight4 = { "discs", "bass", "scratch", "discs", "crowd" };
        [Header("Discs (boomerang records)")]
        public int[] discCount = { 5, 3, 2, 4 };                 // kurz, mittel, weit, gemischt
        public float[] discSpread = { 0.4f, 0.35f, 0.18f, 0.3f };
        public float[] discOut = { 0.35f, 0.6f, 1.0f };
        public float discSpeed = 220f, discSpeedFar = 260f, discReturnSpeed = 280f, discSteer = 4f, discHitRadius = 11f, discMaxLife = 4f;
        public float discCatchRadius = 14f;      // distance to the boss at which a returning disc disappears
        [Header("Bass drop")]
        public float bassTelegraph = 0.9f, bassRingTime = 1.5f, bassRingRadius = 420f, bassRingWidth = 8f, bassSecondRingDelay = 0.45f;
        [Header("Scratch dash")]
        public float scratchTelegraph = 0.65f, scratchSpeed = 420f, scratchTime = 0.85f, scratchTimeLate = 1.0f;
        [Header("Crowd call")]
        public int crowdBase = 2;
        [Header("Defeat")]
        public int rewardXp = 20, rewardMarks = 30; public float rewardUlt = 10;
        public float fleeJumpTime = 0.5f;        // jump back to the desk after the defeat
        public float fleeDelay = 0.4f, fleeTime = 0.38f, endWaveDelay = 0.7f, petrifyTime = 2.6f;
        [Header("Endless")]
        public float endlessDmgPerCycle = 0.2f, endlessHpPerCycle = 0.6f;
    }

    // =====================================================================================
    [Serializable]
    public class AbilitiesConfig
    {
        public string[] qIds = { "ult", "subwoofer", "hypnose" };
        public string[] spaceIds = { "dash", "bats", "mist", "surf" };
        public float subwooferCd = 10f, subwooferRadius = 55f, subwooferDamage = 8f, subwooferPulseGap = 0.6f; public int subwooferPulses = 3;
        public float hypnoseCd = 9f, hypnoseRadius = 85f, hypnoseTime = 2.5f;
        public float batsCd = 6f, batsTime = 1.2f, batsSpeedMul = 1.6f, batsRadius = 18f, batsDamage = 4f;
        public float mistCd = 5f, mistRange = 90f, mistRadius = 55f, mistSlowTime = 2f;
        public float surfCd = 7f, surfRange = 110f, surfTime = 0.6f, surfRadius = 50f, surfDamage = 10f;
    }

    // =====================================================================================
    [Serializable]
    public class StatValue { public string stat; public float value; }
    [Serializable]
    public class ItemEffect { public string flag; public string op; public float value; }

    /// <summary>Shop item ("Pfand-Effekt"): one-off purchase with stat changes and special effects.</summary>
    [Serializable]
    public class ItemDef
    {
        public string id; public int rarity; public string nameDe; public string element; public string descDe;
        public int price; public StatValue[] stats = new StatValue[0]; public ItemEffect[] effects = new ItemEffect[0];
    }

    /// <summary>Level-up upgrade: one of the 13 base stats.</summary>
    [Serializable]
    public class UpgradeDef { public string id; public string stat; public float baseValue; public bool full; }

    [Serializable]
    public class EconomyConfig
    {
        public string[] rarities = { "common", "uncommon", "rare", "legend", "mythic" };
        public Color[] rarityColors = { new Color32(163, 163, 171, 255), new Color32(40, 230, 110, 255), new Color32(60, 140, 255, 255), new Color32(176, 92, 255, 255), new Color32(255, 48, 64, 255) };
        /// <summary>Rarity weights: before first boss / until 2nd boss / afterwards.</summary>
        public float[] rarityWeights0 = { 90, 9, 1, 0, 0 };
        public float[] rarityWeights1 = { 40, 50, 9, 1, 0 };
        public float[] rarityWeights2 = { 10, 20, 30, 35, 5 };
        public int shopSlots = 4, levelOffers = 4;
        public int rerollBase = 5, rerollStep = 2, levelRerollBase = 2, levelRerollStep = 2;
        public int xpBase = 10, xpPerLevel = 5;
        public float lyingLossFraction = 0.4f;
        public string[] statKeys = { "maxHp", "regen", "lifesteal", "dmgPct", "meleeDmg", "rangedDmg", "atkSpeed", "crit", "range", "armor", "speed", "luck", "interest", "dodge", "critDmg", "elemPct", "dashCdPct", "dashDist", "ultGain", "ultDmg", "ultRadius", "bossDmg", "magnet", "knock" };
        public UpgradeDef[] upgrades =
        {
            U("u_hp", "maxHp", 10), U("u_regen", "regen", 5), U("u_steal", "lifesteal", 1, true), U("u_dmg", "dmgPct", 4),
            U("u_kdmg", "meleeDmg", 1, true), U("u_pdmg", "rangedDmg", 1, true), U("u_atk", "atkSpeed", 5), U("u_crit", "crit", 2),
            U("u_range", "range", 10), U("u_armor", "armor", 1, true), U("u_speed", "speed", 3), U("u_luck", "luck", 5), U("u_interest", "interest", 3),
        };
        public ItemDef[] items = new ItemDef[0];   // filled from economy.json (extracted from the web game)

        static UpgradeDef U(string id, string stat, float b, bool full = false) => new UpgradeDef { id = id, stat = stat, baseValue = b, full = full };

        [NonSerialized] Dictionary<string, ItemDef> _items;
        [NonSerialized] Dictionary<string, int> _statIndex;
        public void BuildIndex()
        {
            _items = new Dictionary<string, ItemDef>();
            foreach (var it in items) _items[it.id] = it;
            _statIndex = new Dictionary<string, int>();
            for (int i = 0; i < statKeys.Length; i++) _statIndex[statKeys[i]] = i;
        }
        public ItemDef Item(string id) => _items != null && _items.TryGetValue(id, out var it) ? it : null;
        public int StatIndex(string key) => _statIndex != null && _statIndex.TryGetValue(key, out var i) ? i : -1;
        public UpgradeDef Upgrade(string id) { foreach (var u in upgrades) if (u.id == id) return u; return null; }

        public float[] RarityWeightsForWave(int wave, int bossEvery)
            => wave < bossEvery ? rarityWeights0 : wave < bossEvery * 2 ? rarityWeights1 : rarityWeights2;

        /// <summary>Upgrade value at tier 0..4: full ones scale 1..5x, others ceil(base*(tier+1)/2).</summary>
        public static float UpgradeValue(UpgradeDef u, int tier)
            => u.full ? u.baseValue * (tier + 1) : Mathf.Ceil(u.baseValue * (tier + 1) / 2f);

        public int XpNeeded(int level) => xpBase + level * xpPerLevel;
    }

    // =====================================================================================
    /// <summary>AI partner (NEW, SPEC §3.3).</summary>
    [Serializable]
    public class PartnerConfig
    {
        public bool enabledByDefault = true;
        public float maxHp = 80f, hpPerWave = 4f, speed = 100f, radius = 6f;
        public float damage = 2f, damagePerWaves = 5f;  // +1 damage every N waves
        public float cooldown = 0.42f, bulletSpeed = 300f, range = 150f, spread = 0.05f;
        public float followMin = 30f, followMax = 70f, keepAwayFromEnemies = 45f;
        public float respawnTime = 15f, hurtInvuln = 0.6f;
        public float holdRadius = 12f;
        public float targetSwitchCooldown = 0.5f;
    }
}

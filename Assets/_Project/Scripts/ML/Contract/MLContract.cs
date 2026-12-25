using UnityEngine;

namespace AfterHour.ML
{
    /// <summary>The four learnable roles. Each role is one ML-Agents behaviour (one policy).</summary>
    public enum AgentRole { Vampire = 0, Boss = 1, Partner = 2, Player = 3 }

    /// <summary>Why an episode ended (training arena loop and terminal rewards).</summary>
    public enum EpisodeEndReason { PlayerDied, Won, WaveGoal, TimeLimit }

    /// <summary>
    /// Single source of truth for the sizes of the ML interface: observation vector length, action
    /// space, behaviour names and decision periods per role. Pure constants (no ML-Agents types) so
    /// the contract can be unit-tested and read by docs/ML_CONTRACT.md without the AFTERHOUR_ML define.
    /// </summary>
    public static class MLContract
    {
        // ---- shared building blocks of the observation vectors (floats per block)
        public const int RayCount = 8;                  // wall rays, every 45 degrees
        public const float RayLength = 200f;            // px, ray distance is normalised by this
        public const float RayStep = 10f;               // px, march step
        public const float RelScale = 400f;             // px, relative positions are divided by this and clamped to -1..1
        public const float VelScale = 150f;             // px/s, velocities are divided by this and clamped
        public const int HostileSlots = 6;              // nearest hostiles for heroes
        public const int HostileFeatures = 8;
        public const int ProjectileSlots = 4;           // nearest enemy projectiles for heroes
        public const int ProjectileFeatures = 5;
        public const int HeroSelfFeatures = 7;
        public const int OtherHeroFeatures = 4;
        public const int WaveFeatures = 5;
        public const int HeroCommon = HeroSelfFeatures + OtherHeroFeatures + HostileSlots * HostileFeatures
                                    + ProjectileSlots * ProjectileFeatures + RayCount + WaveFeatures;

        public const int PlayerExtras = 4;
        // partner v6 (2026-12-20): the scripted partner sees which vampires threaten the PLAYER and checks walls; the
        // network did not, so it could not protect the player. Extras: orders/focus (7) + threats to the player
        // (ThreatSlots x ThreatFeatures) + line of sight to its own hostile slots (HostileSlots) + crowding around the player (2).
        public const int ThreatSlots = 4, ThreatFeatures = 5;
        public const float ThreatRadius = 100f;         // px around the player: "a vampire that threatens the player"
        // + hold point (rel x, rel y, order is "hold"), 2026-12-24: without it the network could not follow the hold order
        public const int PartnerHold = 3;
        public const int PartnerExtras = 7 + ThreatSlots * ThreatFeatures + HostileSlots + 2 + PartnerHold;
        public const int VampireSelf = 10, VampireHeroSlots = 2, VampireHeroFeatures = 6, VampireAllySlots = 4, VampireAllyFeatures = 3, VampireWave = 3;
        // v3 (2026-12-24): what the rules allow right now (attack slot, may throw), elite, own speed, player velocity + facing
        public const int VampireRules = 8;
        public const int BossSelf = 13, BossHeroSlots = 2, BossHeroFeatures = 6, BossAddSlots = 3, BossAddFeatures = 3, BossWave = 3;

        public const int VampireObs = VampireSelf + VampireHeroSlots * VampireHeroFeatures + VampireAllySlots * VampireAllyFeatures + RayCount + VampireWave + VampireRules;
        public const int BossObs = BossSelf + BossHeroSlots * BossHeroFeatures + 1 + BossAddSlots * BossAddFeatures + RayCount + BossWave;
        public const int PartnerObs = HeroCommon + PartnerExtras;
        public const int PlayerObs = HeroCommon + PlayerExtras;

        // ---- action spaces: continuous count + discrete branch sizes
        public const int VampireContinuous = 2;
        public static readonly int[] VampireBranches = { 2 };                // 0 = no, 1 = throw
        public const int BossContinuous = 2;
        public static readonly int[] BossBranches = { 5 };                   // BossAttack: None, Discs, Scratch, Bass, Crowd
        public const int PartnerContinuous = 4;                              // move x,y, aim x,y
        public static readonly int[] PartnerBranches = { 2 };                // fire
        public const int PlayerContinuous = 4;                               // move x,y, aim x,y
        public static readonly int[] PlayerBranches = { 2, 2, 2, 2 };        // fire, space, q, swap weapon

        /// <summary>Aim vectors are scaled to this many pixels in front of the body.</summary>
        public const float AimDistance = 100f;

        public static int ObservationSize(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return VampireObs;
                case AgentRole.Boss: return BossObs;
                case AgentRole.Partner: return PartnerObs;
                default: return PlayerObs;
            }
        }

        public static int ContinuousSize(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return VampireContinuous;
                case AgentRole.Boss: return BossContinuous;
                case AgentRole.Partner: return PartnerContinuous;
                default: return PlayerContinuous;
            }
        }

        public static int[] Branches(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return VampireBranches;
                case AgentRole.Boss: return BossBranches;
                case AgentRole.Partner: return PartnerBranches;
                default: return PlayerBranches;
            }
        }

        /// <summary>ML-Agents behaviour name (must match the key in ml/config/*.yaml).</summary>
        public static string BehaviorName(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return "AfterHourVampire";
                case AgentRole.Boss: return "AfterHourBoss";
                case AgentRole.Partner: return "AfterHourPartner";
                default: return "AfterHourPlayer";
            }
        }

        /// <summary>Academy steps (fixed ticks, 50 Hz) between two decisions of an agent.</summary>
        public static int DecisionPeriod(AgentRole r)
        {
            switch (r)
            {
                case AgentRole.Vampire: return 10;
                case AgentRole.Boss: return 5;
                case AgentRole.Partner: return 5;
                default: return 4;
            }
        }
    }
}

using System;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Boss;
using AfterHour.Partner;

namespace AfterHour.ML
{
    /// <summary>
    /// Documented reward shaping per role (weights are constants, see docs/ML_CONTRACT.md).
    /// Terms are computed from run statistics and arena events, not from agent internals, so the same
    /// numbers can be reproduced in tests. Vampires and the boss are rewarded for hurting the heroes
    /// (adversarial), the partner for keeping the player alive, the player for surviving and clearing waves.
    /// </summary>
    public static class RewardSpec
    {
        // ---- player
        public const float PlayerKill = 0.10f, PlayerEliteKill = 0.30f, PlayerBossKill = 3f;
        public const float PlayerDamageDealt = 0.002f;       // per hp
        public const float PlayerDamageTaken = -0.01f;       // per hp
        public const float PlayerWaveClear = 1f, PlayerWaveClearPerWave = 0.1f;
        public const float PlayerLevelUp = 0.05f, PlayerMark = 0.002f;
        public const float PlayerDeath = -2f, PlayerWin = 5f, PlayerTimeLimit = 0f;
        public const float PlayerStepPenalty = -0.0002f;     // per decision, discourages stalling
        // ---- partner
        // v2 (2026-12-19): the first partner was paid for ANY team kill (+0.05; the bot player makes ~130 per
        // episode) and for standing near the player, so it learned to stand there (kills 26 -> 3 per episode).
        // Now only its own kills and damage pay; team kills give nothing; the proximity bonus is 5x smaller.
        public const float PartnerKill = 0f;                  // any kill of the team (was 0.05: reward hacking)
        public const float PartnerOwnKill = 0.1f;             // kill made by the partner itself
        public const float PartnerDamageDealt = 0.003f;       // per hp the partner itself deals
        // v4 (partner v6): extra credit for hurting / killing a vampire that is within MLContract.ThreatRadius of the player;
        // v5 (partner v7): doubled, and going down costs twice as much (v6 still let the player die more than the script)
        public const float PartnerThreatDamage = 0.02f;       // per hp on a threat to the player (on top of PartnerDamageDealt; v4: 0.01)
        public const float PartnerThreatKill = 0.4f;          // per threat killed (on top of PartnerOwnKill; v4: 0.2)
        // v3 (2026-12-20): partner v3 killed as much as the script but the player died more often (58 % vs 43 %),
        // so protecting the player weighs 3x / 2x more.
        public const float PartnerPlayerDamageTaken = -0.03f; // per hp the player loses (protect the player; v2: -0.01)
        public const float PartnerDown = -1f;                 // v4: -0.5
        public const float PartnerWaveClear = 0.5f, PartnerPlayerDeath = -4f, PartnerWin = 3f;   // player death v2: -2
        // v6 (partner v8): the script fights ~50 px from the player, v6 ~110 px (probe_partner, 2026-12-21): a clear band
        // 30..80 px, 10x stronger (v2-v5: ±0.0002 within 40..180 px)
        // reward v7 (partner v9) tried 0.005: it came closer (68 px) but fought less and the player died more (47 % vs
        // v8's 42 %), so the constants stay at v6, the reward of the kept partner v8
        public const float PartnerNearBonus = 0.002f;        // per decision while 40..180 px from the player, else the negative
        public const float PartnerNearMin = 30f, PartnerNearMax = 80f;
        // ---- vampire
        public const float VampireHeroDamage = 0.01f;         // per hp the player loses (team credit)
        // v4 (2026-12-25): own hits pay the vampire that landed them; with the team reward alone the vampires of v3 leaned on others
        public const float VampireOwnHit = 0.02f;             // per hp this vampire itself landed (contact or bottle)
        public const float VampireHeroDeath = 1f;
        // v3 (2026-12-24): dying costs less and time costs more; with -0.2 / -0.0001 the team hung back in the early waves
        public const float VampireOwnDeath = -0.05f;
        public const float VampireWaveCleared = -0.5f;
        public const float VampireApproach = 0.0005f;         // per px closer to the hero chase point
        public const float VampireStepPenalty = -0.001f;
        // ---- boss
        public const float BossHeroDamage = 0.02f;
        public const float BossHeroDeath = 2f;
        public const float BossHpLoss = -1f;                  // per fraction of max hp lost
        public const float BossDefeated = -3f;
        public const float BossStepPenalty = -0.0001f;

        /// <summary>Reward added once when an episode ends, on top of the running terms.</summary>
        public static float Terminal(AgentRole role, EpisodeEndReason why)
        {
            switch (role)
            {
                case AgentRole.Player:
                    return why == EpisodeEndReason.PlayerDied ? PlayerDeath : why == EpisodeEndReason.Won ? PlayerWin : PlayerTimeLimit;
                case AgentRole.Partner:
                    return why == EpisodeEndReason.PlayerDied ? PartnerPlayerDeath : why == EpisodeEndReason.Won ? PartnerWin : 0f;
                case AgentRole.Vampire:
                    return why == EpisodeEndReason.PlayerDied ? VampireHeroDeath : 0f;
                default:
                    return why == EpisodeEndReason.PlayerDied ? BossHeroDeath : 0f;
            }
        }

        /// <summary>Per-decision shaping: distance closed to the target (px, positive = closer).</summary>
        /// <summary>Team part of the vampire reward: hero damage (team credit) and cleared waves.</summary>
        public static float VampireTeam(int heroDamageTaken, int wavesCleared) =>
            heroDamageTaken * VampireHeroDamage + wavesCleared * VampireWaveCleared;

        public static float Approach(float previousDistance, float distance) => (previousDistance - distance) * VampireApproach;

        /// <summary>Partner positional shaping relative to the player.</summary>
        // position reward (partner v10): the scripted partner stands ~50 px behind the player, on the side away from the
        // nearest threat (PartnerLogic.FollowPoint). +bonus on that spot, falling to -bonus at 2x PartnerPositionRange.
        public const float PartnerPositionBonus = 0.003f, PartnerPositionRange = 60f;
        public static float PartnerPosition(float distanceToFollowPoint) =>
            PartnerPositionBonus * Mathf.Clamp(1f - distanceToFollowPoint / PartnerPositionRange, -1f, 1f);

        // orders (2026-12-24): hold pays for standing on the ordered spot (stronger than the follow position), focus pays
        // extra for hurting the focused enemy
        public const float PartnerHoldBonus = 0.01f, PartnerHoldRange = 40f;
        public const float PartnerFocusDamage = 0.02f;        // per hp on the focused enemy (on top of the other terms)
        public static float PartnerHold(float distanceToHoldPoint) =>
            PartnerHoldBonus * Mathf.Clamp(1f - distanceToHoldPoint / PartnerHoldRange, -1f, 1f);

        public static float PartnerProximity(float distanceToPlayer)
            => distanceToPlayer >= PartnerNearMin && distanceToPlayer <= PartnerNearMax ? PartnerNearBonus : -PartnerNearBonus;

        /// <summary>Constant per-decision cost for a role.</summary>
        public static float StepPenalty(AgentRole role)
        {
            switch (role)
            {
                case AgentRole.Player: return PlayerStepPenalty;
                case AgentRole.Vampire: return VampireStepPenalty;
                case AgentRole.Boss: return BossStepPenalty;
                default: return 0f;
            }
        }
    }

    /// <summary>
    /// Collects the running reward of one agent: every call to <see cref="Collect"/> returns the reward
    /// earned since the previous call, from deltas of the arena's run statistics plus wave events.
    /// Define-free and unit-testable. Dispose it to unsubscribe from the arena events.
    /// </summary>
    public sealed class RewardTracker : IDisposable
    {
        readonly Arena _arena;
        readonly AgentRole _role;
        readonly SimEntity _self;
        RunState _run;
        int _kills, _elite, _boss, _dmgTaken, _marks, _level;
        float _dmgDealt, _bossHp = 1f;
        int _waves, _wavesSeen;
        bool _partnerWasDown, _selfDead;
        int _pKills; float _pDmg;   // the partner's own kills / damage (PartnerSpawner)
        float _ownHit;   // damage the observed vampire landed itself
        float _threatDmg, _focusDmg; int _threatKills;   // partner hits / kills on vampires near the player (events)

        /// <summary>
        /// Vampires in a team (MA-POCA group): the team terms (hero damage, wave cleared) go to the group
        /// reward through <see cref="VampireTeamReward"/>, so the individual tracker keeps only the step penalty.
        /// </summary>
        public bool TeamTermsExternal;

        public RewardTracker(Arena arena, AgentRole role, SimEntity self)
        {
            _arena = arena; _role = role; _self = self;
            arena.Events.WaveCleared += OnWave;
            if (role == AgentRole.Partner) { arena.Events.DamageDealt += OnDamage; arena.Events.EntityKilled += OnKilled; }
            Rebase();
        }

        public void Dispose()
        {
            if (_arena == null || _arena.Events == null) return;
            _arena.Events.WaveCleared -= OnWave;
            _arena.Events.DamageDealt -= OnDamage; _arena.Events.EntityKilled -= OnKilled;
        }

        bool NearPlayer(SimEntity victim)
        {
            var p = _arena.Get<IPlayerInfo>()?.Body;
            return p != null && victim is HostileBody && (victim.Position - p.Position).sqrMagnitude <= MLContract.ThreatRadius * MLContract.ThreatRadius;
        }

        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            if (hit.Source != DamageSource.Partner) return;
            if (NearPlayer(victim)) _threatDmg += applied;
            var info = _arena.Get<IPlayerInfo>();
            if (info != null && info.PartnerOrder == PartnerOrder.Focus && victim == info.FocusTarget) _focusDmg += applied;
        }
        void OnKilled(SimEntity victim, DamageInfo hit) { if (hit.Source == DamageSource.Partner && NearPlayer(victim)) _threatKills++; }

        void OnWave(int w) { _waves++; }

        void Rebase()
        {
            _run = _arena.Run;
            _threatDmg = _focusDmg = 0f; _threatKills = 0;
            _kills = _run.Kills; _elite = _run.EliteKills; _boss = _run.BossKills; _dmgTaken = _run.DamageTaken;
            _marks = _run.MarksEarned; _level = _run.Level; _dmgDealt = _run.DamageDealt;
            _wavesSeen = _waves;
            _bossHp = (_self as BossBody)?.HpFraction ?? 1f;
            _partnerWasDown = (_self as PartnerBody)?.IsDown ?? false;
            _ownHit = (_self as AfterHour.Enemies.VampireBody)?.HeroDamage ?? 0f;
            var ps = _arena.Get<PartnerSpawner>();
            _pKills = ps != null ? ps.Kills : 0; _pDmg = ps != null ? ps.DamageDealt : 0f;
        }

        /// <summary>Reward accumulated since the last call (also resets the baseline after a new run started).</summary>
        public float Collect()
        {
            if (!ReferenceEquals(_run, _arena.Run)) { Rebase(); return 0f; }
            var r = _run;
            int dKills = r.Kills - _kills, dElite = r.EliteKills - _elite, dBoss = r.BossKills - _boss;
            int dTaken = r.DamageTaken - _dmgTaken, dMarks = r.MarksEarned - _marks, dLevel = r.Level - _level;
            float dDealt = r.DamageDealt - _dmgDealt;
            int dWaves = _waves - _wavesSeen;
            _kills = r.Kills; _elite = r.EliteKills; _boss = r.BossKills; _dmgTaken = r.DamageTaken;
            _marks = r.MarksEarned; _level = r.Level; _dmgDealt = r.DamageDealt; _wavesSeen = _waves;

            float sum = RewardSpec.StepPenalty(_role);
            switch (_role)
            {
                case AgentRole.Player:
                    sum += dKills * RewardSpec.PlayerKill + dElite * RewardSpec.PlayerEliteKill + dBoss * RewardSpec.PlayerBossKill;
                    sum += dDealt * RewardSpec.PlayerDamageDealt + dTaken * RewardSpec.PlayerDamageTaken;
                    sum += dLevel * RewardSpec.PlayerLevelUp + dMarks * RewardSpec.PlayerMark;
                    if (dWaves > 0) sum += dWaves * (RewardSpec.PlayerWaveClear + RewardSpec.PlayerWaveClearPerWave * r.Wave);
                    break;
                case AgentRole.Partner:
                    sum += dKills * RewardSpec.PartnerKill + dTaken * RewardSpec.PartnerPlayerDamageTaken;
                    var spawner = _arena.Get<PartnerSpawner>();
                    if (spawner != null)
                    {
                        // own kills / damage; never negative when the spawner resets its counters for a new run
                        sum += Mathf.Max(0, spawner.Kills - _pKills) * RewardSpec.PartnerOwnKill;
                        sum += Mathf.Max(0f, spawner.DamageDealt - _pDmg) * RewardSpec.PartnerDamageDealt;
                        _pKills = spawner.Kills; _pDmg = spawner.DamageDealt;
                    }
                    sum += _threatDmg * RewardSpec.PartnerThreatDamage + _threatKills * RewardSpec.PartnerThreatKill;
                    sum += _focusDmg * RewardSpec.PartnerFocusDamage;
                    _threatDmg = _focusDmg = 0f; _threatKills = 0;
                    sum += dWaves * RewardSpec.PartnerWaveClear;
                    var pb = _self as PartnerBody;
                    bool down = pb != null && pb.IsDown;
                    if (down && !_partnerWasDown) sum += RewardSpec.PartnerDown;
                    _partnerWasDown = down;
                    break;
                case AgentRole.Vampire:
                    if (!TeamTermsExternal) sum += RewardSpec.VampireTeam(dTaken, dWaves);
                    if (_self is AfterHour.Enemies.VampireBody vb) { sum += (vb.HeroDamage - _ownHit) * RewardSpec.VampireOwnHit; _ownHit = vb.HeroDamage; }
                    break;
                case AgentRole.Boss:
                    sum += dTaken * RewardSpec.BossHeroDamage;
                    var bb = _self as BossBody;
                    if (bb != null)
                    {
                        float hp = bb.HpFraction;
                        sum += (hp - _bossHp) * -RewardSpec.BossHpLoss * (hp < _bossHp ? 1f : 0f);
                        _bossHp = hp;
                    }
                    sum += dBoss * RewardSpec.BossDefeated;
                    break;
            }
            return sum;
        }

        /// <summary>True once (edge) when the observed body died while the run was playing (vampire/boss own-death term).</summary>
        public bool ConsumeOwnDeath()
        {
            bool dead = _self == null || _self.Removed || (_self is HostileBody h && !h.IsAlive);
            if (!dead || _selfDead) return false;
            _selfDead = true;
            return _arena.Phase == RunPhase.Playing;
        }
    }

    /// <summary>
    /// Shared reward of the vampire team (MA-POCA group reward): hero damage and cleared waves of one arena,
    /// counted once for the whole team instead of once per vampire. Define-free and unit-testable; the
    /// AFTERHOUR_ML brain swapper adds <see cref="Collect"/> to the group every tick and
    /// <see cref="RewardSpec.Terminal"/> (player died) when the episode ends. Dispose it to unsubscribe.
    /// </summary>
    public sealed class VampireTeamReward : IDisposable
    {
        readonly Arena _arena;
        RunState _run;
        int _dmgTaken, _waves, _wavesSeen;

        public VampireTeamReward(Arena arena)
        {
            _arena = arena;
            arena.Events.WaveCleared += OnWave;
            Rebase();
        }

        public void Dispose() { if (_arena != null && _arena.Events != null) _arena.Events.WaveCleared -= OnWave; }

        void OnWave(int w) { _waves++; }

        void Rebase() { _run = _arena.Run; _dmgTaken = _run.DamageTaken; _wavesSeen = _waves; }

        /// <summary>Team reward since the last call (resets the baseline after a new run started).</summary>
        public float Collect()
        {
            if (!ReferenceEquals(_run, _arena.Run)) { Rebase(); return 0f; }
            int dTaken = _run.DamageTaken - _dmgTaken, dWaves = _waves - _wavesSeen;
            _dmgTaken = _run.DamageTaken; _wavesSeen = _waves;
            return RewardSpec.VampireTeam(dTaken, dWaves);
        }
    }
}

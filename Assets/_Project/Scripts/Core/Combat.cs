using System.Collections.Generic;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// The damage rules of the game, ported from damageEnemy / damageBoss / killEnemy / blast of the
    /// web version: player stat multipliers, element bonus, König der Tanzfläche, crits, lifesteal,
    /// knockback, burn, kill rewards (ult points, XP, Pfandmarken with the new reward multipliers),
    /// Staubexplosion chain damage. One instance per arena.
    /// Why central: every weapon, ability, item and the partner go through the same rules, so balancing
    /// and tests have exactly one place to look.
    /// </summary>
    public sealed class Combat : ICombat
    {
        readonly Arena _a;
        float _stealReady;
        readonly List<SimEntity> _tmp = new List<SimEntity>();

        public Combat(Arena arena) { _a = arena; }

        GameConfig Cfg => _a.Config;
        PlayerStats S => _a.Run.Stats;
        float Now => _a.SimTime;
        IPlayerInfo Player => _a.Get<IPlayerInfo>();

        // ------------------------------------------------------------------ hero → hostile
        public float DamageHostile(HostileBody e, float baseDamage, string kind, float? knockAngle = null)
        {
            if (e == null || !e.IsAlive || (e.IsBoss && !e.Targetable)) return 0f;
            var s = S;
            e.LastHitKind = kind;
            float dmg = baseDamage * s.dmgMul * (_a.TestMode ? Cfg.Tuning.testDamageMul : 1f);
            if (e.IsBoss) dmg *= s.bossDmg;
            bool elem = HitKind.IsElement(kind);
            if (elem) dmg *= s.elemMul;
            var p = Player;
            if (s.danceKing && p != null && p.KingRed) dmg *= Cfg.Tuning.danceKingMul;
            bool crit = false;
            if ((kind != HitKind.Burn || e.IsBoss) && _a.Rng.Chance(s.crit)) { dmg *= Cfg.Tuning.baseCritMultiplier + s.critDmg; crit = true; }
            if (!elem && kind != HitKind.Chain && s.lifesteal > 0 && Now >= _stealReady && _a.Rng.Chance(s.lifesteal))
            {
                _stealReady = Now + Cfg.Tuning.lifestealCooldown;
                p?.Body?.Heal(1);
            }
            dmg = SimMath.Round1(dmg);
            var hit = new DamageInfo { Amount = dmg, IsCrit = crit, Source = SourceOf(kind), Attacker = p?.Body };
            float applied = e.TakeDamage(hit);
            _a.Run.DamageDealt += applied;
            _a.Events.RaiseDamage(e, hit, applied);
            if (kind != HitKind.Burn) _a.Events.RaiseCue(crit ? Cue.KatanaHit : Cue.EnemyHit, e.Position);
            if (knockAngle.HasValue && !e.KnockImmune && !e.IsBoss)
            {
                float k = Cfg.Tuning.knockback * (1 + (kind == HitKind.Pistol ? s.knock : 0f));
                e.KnockVel = SimMath.FromAngle(knockAngle.Value, k);
                e.KnockUntil = Now + Cfg.Tuning.knockTime;
            }
            if (kind == HitKind.Pistol && s.burn && !e.IsBoss) { e.BurnUntil = Now + Cfg.Tuning.burnTime; e.NextBurn = Now + 1f; }
            if (e.Hp <= 0f && !e.IsBoss) Kill(e, true);
            return applied;
        }

        public float DamageHostileByPartner(HostileBody e, float damage, float knockAngle)
        {
            if (e == null || !e.IsAlive || (e.IsBoss && !e.Targetable)) return 0f;
            var hit = new DamageInfo { Amount = SimMath.Round1(damage), Source = DamageSource.Partner };
            e.LastHitKind = HitKind.Partner;
            float applied = e.TakeDamage(hit);
            _a.Events.RaiseDamage(e, hit, applied);
            _a.Events.RaiseCue(Cue.EnemyHit, e.Position);
            if (!e.KnockImmune && !e.IsBoss)
            {
                e.KnockVel = SimMath.FromAngle(knockAngle, Cfg.Tuning.knockback * 0.6f);
                e.KnockUntil = Now + Cfg.Tuning.knockTime;
            }
            if (e.Hp <= 0f && !e.IsBoss) Kill(e, true);
            return applied;
        }

        static DamageSource SourceOf(string kind) => kind switch
        {
            HitKind.Pistol => DamageSource.PlayerGun,
            HitKind.Katana => DamageSource.PlayerKatana,
            HitKind.Partner => DamageSource.Partner,
            _ => DamageSource.PlayerAbility,
        };

        // ------------------------------------------------------------------ kills & rewards
        public void Kill(HostileBody e, bool reward)
        {
            if (e == null || e.Dying) return;
            e.Hp = Mathf.Min(e.Hp, 0f);
            var killHit = new DamageInfo { Source = SourceOf(e.LastHitKind ?? ""), Amount = 0 };
            e.OnKilled(reward);
            _a.Events.RaiseKilled(e, killHit);
            _a.Events.RaiseCue(e.IsBoss ? Cue.BossDeath : Cue.EnemyDeath, e.Position);
            if (!reward || e.IsBoss) return;
            var run = _a.Run; var s = S; var w = Cfg.Waves;
            run.Kills++;
            float ramp = w.RewardRamp(Mathf.Max(1, run.Wave));
            float rewardMul = e is IRewardScaled rs ? rs.RewardMul : 1f;
            if (e.LastHitKind != HitKind.Ult) Player?.AddUlt(e.RewardUlt);
            // XP: fractional part is rolled so the expected value is exact
            float xp = e.RewardXp * w.xpMul * ramp * rewardMul;
            run.GainXp(RollInt(xp));
            // Pfandmarken: base 40 % chance (luck), amount * (1 + markBonus) * new multipliers
            float amount = _a.Rng.Chance(s.markChance) ? e.RewardMarks * (1 + s.markBonus) * w.marksMul * ramp * rewardMul : 0f;
            int n = RollInt(amount);
            var pickups = _a.Get<IPickupFactory>();
            for (int i = 0; i < n; i++)
                pickups?.DropMark(e.Position + new Vector2(_a.Rng.Range(-6f, 6f), _a.Rng.Range(-4f, 4f)));
            Player?.OnKill(e);
            if (s.chain)
            {
                var at = e.Position;
                _a.Scheduler.After(0.06f, () =>
                {
                    _tmp.Clear();
                    _a.Roster.InRadius(EntityKind.Vampire, at, Cfg.Tuning.chainRadius, _tmp, false);
                    foreach (var o in _tmp) if (o != e && o is HostileBody h) DamageHostile(h, Cfg.Tuning.chainDamage, HitKind.Chain);
                }, SchedTag.Wave);
            }
        }

        int RollInt(float v) { int n = Mathf.FloorToInt(v); return n + (_a.Rng.Chance(v - n) ? 1 : 0); }

        // ------------------------------------------------------------------ blasts
        public void Blast(Vector2 c, float R, float dmg, float dur, bool big, string kind)
        {
            _a.Events.RaiseCue(big ? Cue.Ult : Cue.Subwoofer, c);
            if (big) _a.Events.RaiseShake(0.012f, 0.22f);
            _a.Events.RaiseBlast(c, R, dur, big, kind);
            float ey = Cfg.Tuning.blastEllipseY;
            _tmp.Clear();
            var list = _a.Roster.Of(EntityKind.Vampire);
            for (int i = 0; i < list.Count; i++) _tmp.Add(list[i]);
            foreach (var o in _tmp)
            {
                if (!(o is HostileBody h) || !h.IsAlive) continue;
                float d = SimMath.EllipseDist(h.Position, c, ey);
                if (d > R) continue;
                float a = SimMath.Angle(c, h.Position);
                _a.Scheduler.After(d / R * dur * 0.6f, () => DamageHostile(h, dmg, kind, a), SchedTag.Wave);
            }
            var bosses = _a.Roster.Of(EntityKind.Boss);
            for (int i = 0; i < bosses.Count; i++)
            {
                if (!(bosses[i] is HostileBody b) || !b.IsAlive) continue;
                float d = SimMath.EllipseDist(b.Position, c, ey);
                if (d <= R + 16f) _a.Scheduler.After(d / R * dur * 0.6f, () => DamageHostile(b, dmg, HitKind.Blast), SchedTag.Wave);
            }
        }

        // ------------------------------------------------------------------ hostile → hero
        public float EnemyDamage(float baseDamage)
        {
            int steps = Mathf.Max(0, _a.Run.Wave - Cfg.Waves.totalWaves);
            return SimMath.Round(baseDamage * (1 + Cfg.Waves.endlessDmgPerWave * steps));
        }

        public bool HurtPlayer(float damage, bool knockback = false, Vector2 from = default)
        {
            var body = Player?.Body;
            if (body == null || _a.Phase != RunPhase.Playing) return false;
            return body.Hurt(damage, from, knockback);
        }
    }

    /// <summary>Hostiles with a reward multiplier (elites).</summary>
    public interface IRewardScaled { float RewardMul { get; } }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Boss
{
    /// <summary>Where the boss is in his story arc; the art layer shows the DJ / coffin / statue from this.</summary>
    public enum BossDecor { Dj, Leaving, Fight, Coffin, Stone }

    /// <summary>
    /// Arena system that runs the boss story: stands at the DJ desk, on boss waves jumps to the dance
    /// floor and fights, after fights 1-3 flees into his coffin, after the last one turns to stone.
    /// Also hands out the data the HUD needs (HpFraction, Fighting). Register: arena.Get&lt;BossDirector&gt;().
    /// Ported from bossLeavesCoffin / startBossFight / defeatBoss and the boss branch of startWave.
    /// Boss events: RaiseBossPhase(fight+1) when a fight starts, RaiseBossPhase(0) when the bar should hide;
    /// messages "boss.intro", "boss.crowd", "boss.flees", "boss.petrified".
    /// </summary>
    public sealed class BossDirector : IArenaSystem
    {
        readonly Arena _a;
        readonly List<SimEntity> _tmp = new List<SimEntity>();
        BossDecor _decor = BossDecor.Dj;

        public int Order => 30;
        public BossBody Boss { get; private set; }
        public event Action<BossDecor> DecorChanged;

        public BossDirector(Arena arena)
        {
            _a = arena;
            arena.Events.WaveStarted += OnWaveStarted;
            arena.Events.PhaseChanged += OnPhaseChanged;
        }

        public BossDecor Decor
        {
            get => _decor;
            private set { if (_decor == value) return; _decor = value; DecorChanged?.Invoke(value); }
        }

        /// <summary>True while the fighting boss is on the floor (boss bar visible).</summary>
        public bool Fighting => Boss != null && !Boss.Removed && (Boss.Mode == BossMode.Jumping || Boss.Mode == BossMode.Fighting);
        /// <summary>0..1 boss health for the bar (0 when no boss).</summary>
        public float HpFraction => Fighting ? Boss.HpFraction : 0f;
        public float Hp => Fighting ? Boss.Hp : 0f;
        public float MaxHp => Fighting ? Boss.MaxHp : 0f;
        public string DisplayName => _a.Config.Boss.displayName;

        public void SimTick(float dt) { }

        // ------------------------------------------------------------------ wave hooks
        void OnWaveStarted(int wave)
        {
            if (wave <= 1) ResetForRun();
            var c = _a.Config.Boss;
            if (Decor == BossDecor.Stone) { RemoveBody(); Decor = BossDecor.Coffin; }   // endless: statue fades, he rises again
            if (Decor == BossDecor.Coffin) LeaveCoffin();
            if (!_a.Config.Waves.IsBossWave(wave)) return;
            float delay = Decor == BossDecor.Dj ? c.introDelayFromDj : c.introDelayFromCoffin;
            _a.Scheduler.After(delay, StartFight, SchedTag.Boss);
        }

        void OnPhaseChanged(RunPhase from, RunPhase to)
        {
            if (to != RunPhase.GameOver) return;
            ResetForRun();
        }

        /// <summary>Ends a running fight without reward (wave jump): boss, attacks and scheduled steps are gone, he is back at the DJ desk.</summary>
        public void AbortFight() => ResetForRun();

        /// <summary>A saved run continues after <paramref name="lastWave"/>: after a boss wave he lies in his coffin (loadRun).</summary>
        public void RestoreAfterWave(int lastWave)
        {
            ResetForRun();
            if (_a.Config.Waves.IsBossWave(lastWave)) Decor = BossDecor.Coffin;
        }

        void ResetForRun()
        {
            _a.Scheduler.Cancel(SchedTag.Boss);
            ClearAttacks();
            RemoveBody();
            Decor = BossDecor.Dj;
            _a.Events.RaiseBossPhase(0);
        }

        void RemoveBody()
        {
            if (Boss != null) { Boss.CancelTween(); Boss.Remove(); }
            Boss = null;
        }

        void LeaveCoffin()
        {
            Decor = BossDecor.Leaving;
            _a.Events.RaiseCue(Cue.BossCoffin, _a.Config.Boss.coffin);
            _a.Scheduler.After(_a.Config.Boss.coffinLeaveTime, () => { if (Decor == BossDecor.Leaving) Decor = BossDecor.Dj; }, SchedTag.Boss);
        }

        // ------------------------------------------------------------------ fight
        void StartFight()
        {
            if (_a.Phase != RunPhase.Playing || Boss != null) return;
            var c = _a.Config.Boss;
            int wave = _a.Run.Wave;
            if (Decor == BossDecor.Leaving) Decor = BossDecor.Dj;
            Decor = BossDecor.Fight;
            var b = BossBody.Spawn(_a, c.home - new Vector2(0, 24), wave);
            b.Brain = new ScriptedBossBrain(_a, b.Fight);
            b.Defeated += OnDefeated;
            Boss = b;
            _a.Events.RaiseBossPhase(b.Fight + 1);
            _a.Events.RaiseCue(Cue.BossIntro, b.Position);
            _a.Events.RaiseShake(0.008f, 0.25f);
            _a.Events.RaiseMessage("boss.intro");
            b.StartJump(new Vector2(c.home.x, c.floorY), c.jumpDelay, c.jumpTime, () =>
            {
                if (b.Removed) return;
                b.Mode = BossMode.Fighting; b.Invulnerable = false; b.Busy = false;
                b.AttackNotBefore = _a.SimTime + c.firstAttackDelay;
                _a.Events.RaiseShake(0.01f, 0.22f);
                _a.Events.RaiseBlast(b.Position + new Vector2(0, 20), 50f, 0.3f, false, "boss_land");
            });
        }

        void OnDefeated(BossBody b)
        {
            var c = _a.Config.Boss;
            _a.Scheduler.Cancel(SchedTag.Boss);
            ClearAttacks();
            _a.Run.GainXp(c.rewardXp);
            _a.Run.BossKills++;
            _a.Events.RaiseBossPhase(0);
            var combat = _a.Get<ICombat>();
            // all remaining vampires die without reward
            _tmp.Clear();
            var list = _a.Roster.Of(EntityKind.Vampire);
            for (int i = 0; i < list.Count; i++) _tmp.Add(list[i]);
            foreach (var e in _tmp) if (e is HostileBody h && h.IsAlive) combat?.Kill(h, false);
            var pick = _a.Get<IPickupFactory>();
            for (int k = 0; k < c.rewardMarks; k++)
                pick?.DropMark(b.Position + new Vector2(_a.Rng.Range(-22f, 22f), 20f + _a.Rng.Range(-10f, 10f)));
            _a.Get<IPlayerInfo>()?.AddUlt(c.rewardUlt);
            _a.Events.RaiseShake(0.012f, 0.3f);
            combat?.Kill(b, false);   // raises EntityKilled + BossDeath cue

            if (_a.Run.Wave == _a.Config.Waves.totalWaves && !_a.Run.Endless)
            {
                Decor = BossDecor.Stone;
                b.Mode = BossMode.Statue;
                _a.Events.RaiseMessage("boss.petrified");
                _a.Scheduler.After(c.petrifyTime, () => { if (_a.Phase == RunPhase.Playing) _a.Get<IRunFlow>()?.BossDefeatedFinal(); }, SchedTag.Boss);
                return;
            }
            _a.Events.RaiseMessage("boss.flees");
            var desk = new Vector2(c.home.x, c.home.y - 24);
            b.StartTween(desk, c.fleeDelay, c.fleeJumpTime, c.jumpArc, false, () =>
            {
                _a.Events.RaiseCue(Cue.BossFlee, b.Position);
                b.StartTween(new Vector2(c.coffin.x, c.coffin.y - 24), 0f, c.fleeTime, 0f, true, () =>
                {
                    Decor = BossDecor.Coffin;
                    _a.Events.RaiseCue(Cue.BossCoffin, c.coffin);
                    RemoveBody();
                    _a.Scheduler.After(c.endWaveDelay, () => { if (_a.Phase == RunPhase.Playing) _a.Get<IRunFlow>()?.WaveCleared(); }, SchedTag.Boss);
                });
            });
        }

        /// <summary>Removes all boss discs and bass rings (defeat, game over).</summary>
        public void ClearAttacks()
        {
            var proj = _a.Roster.Of(EntityKind.Projectile);
            for (int i = 0; i < proj.Count; i++) if (proj[i] is DiscProjectile) proj[i].Remove();
            var haz = _a.Roster.Of(EntityKind.Hazard);
            for (int i = 0; i < haz.Count; i++) if (haz[i] is BassRing) haz[i].Remove();
        }
    }

    /// <summary>Registers the boss director in every arena.</summary>
    public static class BossInstaller
    {
        [ArenaInstaller(40)]
        public static void Install(Arena arena) => arena.Register(new BossDirector(arena));
    }
}

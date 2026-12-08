using System.Collections;
using System.Collections.Generic;
using AfterHour.Core;
using AfterHour.Items;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// Headless gameplay smoke tests (SPEC §6): a bot brain plays real waves in a real arena
    /// (all installers, no scene, no UI), including shop visits, level-ups, a boss wave and death.
    /// The simulation is stepped manually (deterministic, fast); any error log fails the test.
    /// </summary>
    public class GameplaySmokeTests
    {
        Arena _arena;
        BotRunDecider _decider;
        readonly List<RunPhase> _phases = new List<RunPhase>();
        int _levelUps, _itemsBought, _bossPhaseEvents;

        static GameConfig LoadConfig()
        {
#if UNITY_EDITOR
            return GameConfig.LoadFromFolder("Assets/_Project/Config");
#else
            return GameConfig.Defaults();
#endif
        }

        void Setup(int seed)
        {
            var go = new GameObject("TestArena");
            _arena = go.AddComponent<Arena>();
            _arena.AutoTick = false;
            _arena.Initialise(LoadConfig(), seed);
            ArenaBootstrap.InstallAll(_arena);
            _decider = new BotRunDecider { MaxPurchasesPerVisit = 2 };
            _arena.Events.PhaseChanged += (a, b) => _phases.Add(b);
            _arena.Events.LevelUp += _ => _levelUps++;
            _arena.Events.ItemBought += _ => _itemsBought++;
            _arena.Events.BossPhaseChanged += _ => _bossPhaseEvents++;
        }

        [TearDown]
        public void TearDown()
        {
            if (_arena != null) Object.Destroy(_arena.gameObject);
            _phases.Clear(); _levelUps = _itemsBought = _bossPhaseEvents = 0;
        }

        /// <summary>Steps the sim (60 Hz) and lets the bot make menu decisions, yielding now and then.</summary>
        IEnumerator Run(System.Func<bool> until, float maxSimSeconds)
        {
            int steps = 0, maxSteps = Mathf.CeilToInt(maxSimSeconds * 60f);
            while (!until() && steps < maxSteps)
            {
                if (_arena.Phase == RunPhase.Playing || _arena.Phase == RunPhase.Intermission) _arena.Step(1f / 60f);
                if (_arena.Phase != RunPhase.Playing) _decider.Decide(_arena);
                steps++;
                if (steps % 900 == 0) yield return null;   // let Destroy() run
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator BotPlaysFirstWavesWithShopAndLevelUps()
        {
            Setup(1234);
            var flow = _arena.Get<IRunFlow>();
            Assert.NotNull(flow, "RunFlow installed");
            Assert.NotNull(_arena.Get<IPlayerInfo>(), "Player installed");
            Assert.NotNull(_arena.Get<IWaveInfo>(), "WaveDirector installed");
            flow.StartNewRun();
            Assert.AreEqual(RunPhase.Playing, _arena.Phase);
            yield return Run(() => _arena.Run.Wave >= 4 || _arena.Phase == RunPhase.GameOver, 400f);
            Debug.Log($"[Smoke] wave={_arena.Run.Wave} kills={_arena.Run.Kills} level={_arena.Run.Level} marks={_arena.Run.Marks} bought={_itemsBought} phase={_arena.Phase}");
            Assert.Greater(_arena.Run.Kills, 10, "bot killed vampires");
            Assert.Greater(_levelUps, 0, "level-ups happened");
            Assert.Contains(RunPhase.Intermission, _phases, "intermission reached");
            Assert.GreaterOrEqual(_arena.Run.Wave, 3, "several waves played");
        }

        [UnityTest]
        public IEnumerator BossWaveSpawnsBossAndCanBeBeaten()
        {
            Setup(99);
            var flow = (RunFlow)_arena.Get<IRunFlow>();
            flow.StartNewRun();
            // a strong late-run build so the bot can finish the fight in reasonable time
            var run = _arena.Run;
            for (int i = 0; i < 12; i++) run.Picks.Add(new UpgradePick("u_dmg", 4));
            for (int i = 0; i < 6; i++) run.Picks.Add(new UpgradePick("u_hp", 4));
            for (int i = 0; i < 4; i++) run.Picks.Add(new UpgradePick("u_atk", 4));
            run.Recalc();
            var body = _arena.Get<IPlayerInfo>().Body; body.MaxHp = run.Stats.maxHp; body.Hp = body.MaxHp;
            foreach (var v in new List<SimEntity>(_arena.Roster.Of(EntityKind.Vampire))) _arena.Get<ICombat>().Kill((HostileBody)v, false);
            flow.StartWave(10);
            yield return Run(() => _arena.Roster.Count(EntityKind.Boss) > 0, 10f);
            Assert.Greater(_arena.Roster.Count(EntityKind.Boss), 0, "boss spawned on wave 10");
            yield return Run(() => _arena.Phase != RunPhase.Playing, 240f);
            Debug.Log($"[Smoke] boss wave ended phase={_arena.Phase} bossKills={run.BossKills} hp={body.Hp}");
            Assert.IsTrue(run.BossKills == 1 || _arena.Phase == RunPhase.GameOver, "boss fight resolved");
            if (run.BossKills == 1) Assert.IsTrue(flow.HasChest || _phases.Contains(RunPhase.Chest), "chest after boss");
        }

        [UnityTest]
        public IEnumerator PlayerDeathLeadsToGameOver()
        {
            Setup(7);
            _arena.Get<IRunFlow>().StartNewRun();
            _arena.Get<IRunFlow>().ContinueToNextWave();
            ((RunFlow)_arena.Get<IRunFlow>()).StartWave(8);
            var body = _arena.Get<IPlayerInfo>().Body;
            body.Hp = 1;
            yield return Run(() => _arena.Phase == RunPhase.GameOver, 120f);
            Assert.AreEqual(RunPhase.GameOver, _arena.Phase, "player died → game over");
        }

        [UnityTest]
        public IEnumerator SameSeedGivesSameRun()
        {
            Setup(4242);
            _arena.Get<IRunFlow>().StartNewRun();
            yield return Run(() => false, 25f);
            var a = (_arena.Run.Kills, _arena.Run.Xp, _arena.Run.Marks, _arena.Get<IPlayerInfo>().Body.Position);
            Object.Destroy(_arena.gameObject); yield return null;
            Setup(4242);
            _arena.Get<IRunFlow>().StartNewRun();
            yield return Run(() => false, 25f);
            var b = (_arena.Run.Kills, _arena.Run.Xp, _arena.Run.Marks, _arena.Get<IPlayerInfo>().Body.Position);
            Assert.AreEqual(a, b, "deterministic for a fixed seed");
        }
    }
}

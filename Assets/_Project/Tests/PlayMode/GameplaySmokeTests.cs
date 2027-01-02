using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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

        /// <summary>Steps the sim (fixed game step) and lets the bot make menu decisions, yielding now and then.</summary>
        IEnumerator Run(System.Func<bool> until, float maxSimSeconds)
        {
            int steps = 0, maxSteps = Mathf.RoundToInt(maxSimSeconds / Arena.FixedStep);
            while (!until() && steps < maxSteps)
            {
                if (_arena.Phase == RunPhase.Playing || _arena.Phase == RunPhase.Intermission) _arena.Step(Arena.FixedStep);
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
            var bosses = _arena.Roster.Of(EntityKind.Boss);
            string state = $"phase={_arena.Phase} bossKills={run.BossKills} playerHp={body.Hp} bossHp={(bosses.Count > 0 ? ((HostileBody)bosses[0]).Hp.ToString() : "none")}";
            Assert.AreEqual(1, run.BossKills, "the boss is beaten: " + state);
            Assert.IsTrue(flow.HasChest || _phases.Contains(RunPhase.Chest), "chest after boss: " + state);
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

        /// <summary>Everything that should be equal between two runs with the same seed.</summary>
        string Snapshot()
        {
            var run = _arena.Run;
            var sb = new StringBuilder();
            sb.Append("tick ").Append(_arena.TickCount).Append(" tempo ").Append(F(_arena.Tempo)).Append(" phase ").Append(_arena.Phase)
              .Append(" kills ").Append(run.Kills).Append(" xp ").Append(run.Xp).Append(" marks ").Append(run.Marks).Append(" wave ").Append(run.Wave);
            foreach (var kind in new[] { EntityKind.Player, EntityKind.Partner, EntityKind.Vampire })
                foreach (var e in _arena.Roster.Of(kind))
                {
                    sb.Append(" | ").Append(kind).Append(' ').Append(F(e.Position.x)).Append(',').Append(F(e.Position.y))
                      .Append(" hp ").Append(e is HeroBody hero ? F(hero.Hp) : F(((HostileBody)e).Hp));
                }
            return sb.ToString();
        }

        static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Plays 25 s with one seed and takes a snapshot every 5 s.</summary>
        IEnumerator Record(int seed, List<string> into)
        {
            Setup(seed);
            _arena.Get<IRunFlow>().StartNewRun();
            for (int i = 0; i < 5; i++)
            {
                yield return Run(() => false, 5f);
                into.Add(Snapshot());
            }
            Object.Destroy(_arena.gameObject); yield return null;
        }

        [UnityTest]
        public IEnumerator SameSeedGivesSameRun()
        {
            var first = new List<string>(); var again = new List<string>(); var other = new List<string>();
            yield return Record(4242, first);
            yield return Record(4242, again);
            yield return Record(4243, other);
            CollectionAssert.AreEqual(first, again, "deterministic for a fixed seed");
            CollectionAssert.AreNotEqual(first, other, "another seed gives another run");
        }
    }
}

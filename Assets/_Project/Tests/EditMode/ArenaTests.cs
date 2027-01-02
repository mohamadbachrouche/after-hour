using System;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using Object = UnityEngine.Object;

namespace AfterHour.Tests
{
    /// <summary>
    /// The arena basics everything else relies on: the fixed step of the project settings, the tempo that only changes in
    /// simulation steps, required services, and the entries of the shipped config that features depend on.
    /// </summary>
    public class ArenaTests
    {
        sealed class Marker { }

        GameObject _go;

        [TearDown]
        public void TearDown() { if (_go != null) Object.DestroyImmediate(_go); }

        static GameConfig Load() => GameConfig.LoadFromFolder("Assets/_Project/Config");

        Arena NewArena()
        {
            _go = new GameObject("ArenaTests");
            var a = _go.AddComponent<Arena>();
            a.AutoTick = false;
            a.Initialise(Load(), 5);
            return a;
        }

        [Test]
        public void ProjectRunsAtTheArenasFixedStep() => Assert.AreEqual(Arena.FixedStep, Time.fixedDeltaTime, 1e-6f);

        [Test]
        public void TempoEasesTowardsTheTargetOnlyInSteps()
        {
            var a = NewArena();
            a.Tempo = 1f;
            a.TargetTempo = 1.3f;
            Assert.AreEqual(1f, a.Tempo, "naming a target changes nothing by itself");
            a.Step(Arena.FixedStep);
            Assert.AreEqual(1f, a.Tempo, "the title screen does not tick");

            a.SetPhase(RunPhase.Playing);
            float last = a.Tempo;
            a.Step(Arena.FixedStep);
            Assert.Greater(a.Tempo, last, "one step moves it");
            Assert.Less(a.Tempo, 1.3f, "but not all the way");
            int steps = Mathf.RoundToInt(20f / Arena.FixedStep);
            for (int i = 0; i < steps; i++)
            {
                last = a.Tempo;
                a.Step(Arena.FixedStep);
                Assert.GreaterOrEqual(a.Tempo, last, "monotonic");
                Assert.LessOrEqual(a.Tempo, 1.3f + 1e-5f, "no overshoot");
            }
            Assert.AreEqual(1.3f, a.Tempo, 1e-3f, "reaches the target");

            a.Tempo = 0.9f;
            Assert.AreEqual(0.9f, a.Tempo, "assigning applies at once");
            Assert.AreEqual(0.9f, a.TargetTempo, "and is the new target");
        }

        [Test]
        public void RequireThrowsForAMissingServiceAndReturnsARegisteredOne()
        {
            var a = NewArena();
            Assert.Throws<InvalidOperationException>(() => a.Require<Marker>());
            var m = new Marker();
            a.Register(m);
            Assert.AreSame(m, a.Require<Marker>());
        }

        [Test]
        public void InstallAllProvidesTheCoreServices()
        {
            var a = NewArena();
            ArenaBootstrap.InstallAll(a);
            Assert.IsNotNull(a.Get<ICombat>(), nameof(ICombat));
            Assert.IsNotNull(a.Get<IPlayerInfo>(), nameof(IPlayerInfo));
            Assert.IsNotNull(a.Get<IHeroSpawner>(), nameof(IHeroSpawner));
            Assert.IsNotNull(a.Get<IVampireFactory>(), nameof(IVampireFactory));
            Assert.IsNotNull(a.Get<IWaveInfo>(), nameof(IWaveInfo));
            Assert.IsNotNull(a.Get<IPickupFactory>(), nameof(IPickupFactory));
            Assert.IsNotNull(a.Get<IRunFlow>(), nameof(IRunFlow));
            Assert.IsNotNull(a.Get<IShopView>(), nameof(IShopView));
        }

        [Test]
        public void ShippedConfigHasPasswordsAndPlayProfiles()
        {
            var t = Load().Tuning;
            Assert.IsNotEmpty(t.testPassword, "testPassword");
            Assert.IsNotEmpty(t.muschelPassword, "muschelPassword");
            Assert.AreEqual(t.muschelPassword.ToLowerInvariant(), t.muschelPassword, "compared in lower case");
            Assert.Greater(t.playProfiles.Length, 0, "playProfiles");
        }
    }
}

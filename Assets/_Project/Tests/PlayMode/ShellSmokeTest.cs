using System.Collections;
using AfterHour.Core;
using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// Smoke test of the game shell: builds GameRoot in code (no scene), starts an autoplay run, plays ~5 s
    /// at timeScale 5 and checks that the run really progressed (ticks, vampires, kills) and nothing logged an error.
    /// </summary>
    public class ShellSmokeTest
    {
        GameObject _go;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_go != null) Object.Destroy(_go);
        }

        static GameConfigAsset LoadAsset()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
#else
            return null;
#endif
        }

        [UnityTest]
        public IEnumerator AutoplayRun_FiveSeconds_NoErrors()
        {
            _go = new GameObject("GameRoot");
            var root = _go.AddComponent<GameRoot>();
            root.Config = LoadAsset();       // null falls back to GameConfig.Defaults()
            root.Autoplay = true;
            root.Seed = 1234;

            yield return null;               // Start() boots the shell
            Assert.IsTrue(root.Booted, "GameRoot did not boot");
            Assert.IsNotNull(root.Arena);
            Assert.IsNotNull(root.UI);
            Assert.IsNotNull(root.Rig);
            Assert.IsNotNull(root.Art);
            Assert.AreEqual(0.05f, root.Arena.WorldScale, 1e-6f);

            yield return null;
            Time.timeScale = 5f;             // the autoplay driver sets its own time scale when it starts
            var a = root.Arena;
            long ticks = a.TickCount;
            float start = Time.time;
            yield return new WaitForSecondsRealtime(5f);
            float elapsed = Time.time - start;
            long stepped = a.TickCount - ticks;

            var phase = root.Arena.Phase;
            Assert.AreNotEqual(RunPhase.Title, phase, "autoplay should have started a run");
            Assert.IsTrue(System.Enum.IsDefined(typeof(RunPhase), phase));
            Assert.Greater(elapsed, 5f, "game time runs faster than real time");
            Assert.Greater(stepped, (long)(0.25f * elapsed / Arena.FixedStep), $"the simulation keeps stepping: {stepped} ticks in {elapsed} s, phase {phase}");
            Assert.Greater(a.Roster.Count(EntityKind.Vampire) + a.Run.Kills, 0, "vampires were spawned");

            float until = Time.realtimeSinceStartup + 20f;
            while (a.Run.Kills == 0 && a.Phase != RunPhase.GameOver && Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(a.Run.Kills, 0, "the bot kills vampires, phase " + a.Phase);
            Assert.IsNotNull(root.UI.Canvas);
        }
    }
}

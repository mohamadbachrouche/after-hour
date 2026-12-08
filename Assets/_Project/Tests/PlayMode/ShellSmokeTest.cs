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
    /// at timeScale 5 and checks that nothing logged an error and the arena is in a sane phase.
    /// Must also pass while gameplay services of other workers are still missing.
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
            Time.timeScale = 5f;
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

            yield return new WaitForSecondsRealtime(5f);

            var phase = root.Arena.Phase;
            Assert.AreNotEqual(RunPhase.Title, phase, "autoplay should have started a run");
            Assert.IsTrue(System.Enum.IsDefined(typeof(RunPhase), phase));
            Assert.Greater(root.Arena.TickCount + (phase == RunPhase.GameOver || phase == RunPhase.Win ? 1 : 0), 0);
            Assert.IsNotNull(root.UI.Canvas);
        }
    }
}

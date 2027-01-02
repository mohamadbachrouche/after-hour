using System.Collections;
using AfterHour.Art.Original;
using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>Count 909 decor states (dj, leaving, fight, coffin, stone), a boss fight with defeat and the dance party build and behave without errors.</summary>
    public class OriginalBossVisualTests
    {
        GameObject _go;
        [TearDown] public void TearDown() { Time.timeScale = 1f; if (_go != null) Object.Destroy(_go); }

        GameRoot Boot()
        {
            _go = new GameObject("GameRoot");
            var root = _go.AddComponent<GameRoot>();
#if UNITY_EDITOR
            root.Config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
#endif
            root.Autoplay = true; root.Seed = 11;
            return root;
        }

        [UnityTest]
        public IEnumerator EveryDecorStateBuilds()
        {
            Boot();
            yield return null;
            var stage = _go.GetComponentInChildren<OriginalStage>();
            var boss = stage.Get<OriginalBoss>();
            var club = stage.Get<OriginalClub>();
            Assert.IsNotNull(boss); Assert.IsNotNull(club);
            foreach (BossDecor d in System.Enum.GetValues(typeof(BossDecor)))
            {
                boss.ShowDecor(d, true);
                yield return null; yield return null;
                bool djShown = d == BossDecor.Dj || d == BossDecor.Leaving;
                Assert.AreEqual(djShown, club.Boss.Visible, "DJ image visible in " + d);
            }
            boss.ShowDecor(BossDecor.Leaving, true);
            yield return new WaitForSeconds(1f);
            boss.ShowDecor(BossDecor.Dj, true);
            Assert.AreEqual(1f, club.Boss.Alpha);
            boss.FlashCoffin();
            yield return null;
        }

        [UnityTest]
        public IEnumerator BossFightAndDefeatRunWithoutErrors()
        {
            var root = Boot();
            yield return null;
            var a = root.Arena;
            a.Get<AfterHour.Items.RunFlow>().StartWave(10);
            float t = 0f;
            var bd = a.Get<BossDirector>();
            while (t < 6f && (bd.Boss == null || bd.Boss.Mode != BossMode.Fighting)) { t += Time.deltaTime; yield return null; }
            Assert.IsNotNull(bd.Boss, "boss fight started");
            Assert.IsNotNull(bd.Boss.transform.Find("Visual"), "boss has a visual");
            Assert.AreEqual(BossMode.Fighting, bd.Boss.Mode, "boss is fighting");
            bd.Boss.TakeDamage(new DamageInfo { Amount = 1e9f });
            Assert.AreEqual(1, a.Run.BossKills, "boss defeated");
            yield return new WaitForSeconds(2f);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator DancePartyAfterGameOver()
        {
            var root = Boot();
            yield return null;
            var a = root.Arena;
            var vf = a.Get<IVampireFactory>();
            for (int i = 0; i < 12; i++) vf.SpawnVampire("raver", new Vector2(200 + i * 20, 220), VampireSpawnOptions.Default);
            yield return null;
            a.Get<IRunFlow>().GameOver();
            yield return new WaitForSeconds(0.5f);
            var chars = _go.GetComponentInChildren<OriginalStage>().Get<OriginalCharacters>();
            int dancers = 0;
            foreach (var v in chars.Live) if (v is VampireVisual vv && vv.Dancing) dancers++;
            Assert.GreaterOrEqual(dancers, 12);
        }
    }
}

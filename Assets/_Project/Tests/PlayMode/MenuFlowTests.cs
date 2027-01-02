using System.Collections;
using AfterHour.Core;
using AfterHour.Items;
using AfterHour.Partner;
using AfterHour.UI;
using TMPro;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// Clicks through the real menus of the game shell: "next wave" in the shop, the gear between waves, continuing a
    /// saved run in its own tempo. Uses a memory save and restores the difficulty setting afterwards.
    /// </summary>
    public class MenuFlowTests
    {
        GameObject _go; GameRoot _root; RunFlow _flow;
        int _bpm; bool _original, _solo;

        [UnitySetUp] public IEnumerator SetUp()
        {
            _bpm = Settings.FixedBpm; _original = Settings.OriginalTempo; _solo = Settings.PlaySolo;
            _go = new GameObject("GameRoot");
            _root = _go.AddComponent<GameRoot>(); _root.Seed = 77;
#if UNITY_EDITOR
            _root.Config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
#endif
            yield return null;
            _root.Arena.AutoTick = false;
            _flow = _root.Arena.Get<RunFlow>(); _flow.Store = new MemoryRunStore();
        }

        [TearDown] public void TearDown()
        {
            Settings.Bpm = _bpm; Settings.OriginalTempo = _original; Settings.PlaySolo = _solo;
            if (_go != null) Object.Destroy(_go);
        }

        Transform Screen(string name)
        {
            foreach (var t in _root.UI.GetComponentsInChildren<Transform>(true)) if (t.name == name && t.parent.name == "Game") return t;
            Assert.Fail("screen " + name + " not found"); return null;
        }

        void Click(Transform screen, string label)
        {
            foreach (var b in screen.GetComponentsInChildren<OrigButton>()) if (b.Label.text == label) { b.OnPointerClick(Left()); return; }
            Assert.Fail("button '" + label + "' not found");
        }

        static PointerEventData Left() => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        [UnityTest] public IEnumerator ShopNextWave_StartsTheWave()
        {
            _flow.StartNewRun(); _flow.WaveCleared(); _flow.OpenShop();
            yield return null;
            Click(Screen("Shop"), Loc.T("shop.next"));
            Assert.AreEqual(RunPhase.Playing, _root.Arena.Phase); Assert.AreEqual(2, _root.Arena.Run.Wave);
        }

        [UnityTest] public IEnumerator GearBetweenWaves_OpensAndClosesTheMenu()
        {
            _flow.StartNewRun(); _flow.WaveCleared();
            yield return null;
            var gear = Screen("Hud").Find("Gear").GetComponent<IPointerClickHandler>();
            var pause = Screen("Pause").gameObject;
            gear.OnPointerClick(Left());
            Assert.IsTrue(_root.UI.InputBlocked, "the hero stands still under the menu");
            Assert.IsTrue(pause.activeSelf); Assert.IsTrue(pause.transform.Find("PauseItems").gameObject.activeSelf, "items are shown during a run");
            Assert.AreEqual(RunPhase.Intermission, _root.Arena.Phase);
            Click(pause.transform, Loc.T("pause.resume"));
            Assert.IsFalse(_root.UI.InputBlocked);
            Assert.IsFalse(pause.activeSelf); Assert.AreEqual(RunPhase.Intermission, _root.Arena.Phase);
        }

        [UnityTest] public IEnumerator Autoplay_LeavesTheSaveAndTheBestWaveAlone()
        {
            Object.Destroy(_go);
            yield return null;
            int best = new PlayerPrefsRunStore().BestWave;
            _go = new GameObject("AutoplayRoot");
            _root = _go.AddComponent<GameRoot>(); _root.Seed = 78; _root.Autoplay = true;
#if UNITY_EDITOR
            _root.Config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
#endif
            yield return null;
            _root.Arena.AutoTick = false;
            _flow = _root.Arena.Get<RunFlow>();
            Assert.IsInstanceOf<MemoryRunStore>(_flow.Store);
            _root.Arena.Run.Wave = best + 5;
            _flow.GameOver();
            yield return null;
            Assert.AreEqual(best, new PlayerPrefsRunStore().BestWave);
        }

        [UnityTest] public IEnumerator GameOverAfterAWin_ShowsTheWinAsBestWave()
        {
            int last = _root.Arena.Config.Waves.totalWaves;
            _flow.StartNewRun(); _root.Arena.Run.Wave = last;
            _flow.WaveCleared();
            Assert.AreEqual(RunPhase.Win, _root.Arena.Phase);
            _flow.StartNewRun(); _root.Arena.Run.Wave = 3;
            _flow.GameOver();
            yield return null;
            string expected = Loc.T("over.sub", GameOverText(3), GameOverText(last));
            var shown = new System.Collections.Generic.List<string>();
            foreach (var t in Screen("GameOver").GetComponentsInChildren<TextMeshProUGUI>()) shown.Add(t.text);
            CollectionAssert.Contains(shown, expected);
        }

        /// <summary>A number as the game-over screen writes it (bold, blue).</summary>
        static string GameOverText(int n) => "<b>" + OK.Tint(n.ToString(), OrigColors.Blue) + "</b>";

        [UnityTest] public IEnumerator GearDuringAWave_PausesAndResumes()
        {
            _flow.StartNewRun();
            yield return null;
            Screen("Hud").Find("Gear").GetComponent<IPointerClickHandler>().OnPointerClick(Left());
            Assert.AreEqual(RunPhase.Paused, _root.Arena.Phase);
            Click(Screen("Pause"), Loc.T("pause.resume"));
            Assert.AreEqual(RunPhase.Playing, _root.Arena.Phase);
        }

        [UnityTest] public IEnumerator Continue_UsesTheTempoOfTheSaveAndTheSoloSetting()
        {
            Settings.Bpm = 160; Settings.PlaySolo = false;
            _root.UI.StartRunForTour();
            _flow.WaveCleared();
            Assert.IsNotNull(_root.Arena.Get<PartnerSpawner>().Partner);
            _root.Arena.SetPhase(RunPhase.Title);
            Settings.Bpm = 130; Settings.PlaySolo = true;
            yield return null;
            _root.UI.ContinueRun();
            Assert.AreEqual(RunPhase.Intermission, _root.Arena.Phase);
            Assert.AreEqual(160, _root.Arena.Run.BpmPreset); Assert.AreEqual(160, Settings.Bpm);
            Assert.AreEqual(Arena.TempoForBpm(160f), _root.Arena.Tempo, 1e-4f);
            Assert.IsNull(_root.Arena.Get<PartnerSpawner>().Partner, "solo setting applies to the continued run");
        }
    }
}

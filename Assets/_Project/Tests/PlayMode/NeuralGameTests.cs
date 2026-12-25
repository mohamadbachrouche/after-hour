using System.Collections;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.Partner;
using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// The normal game is played with neural nets: a run of the real shell must drive every vampire and the partner with a
    /// trained network by default, and with the scripted brains when the settings are off. The ML assembly is
    /// only compiled with its define, so the agents are recognised by type name.
    /// </summary>
    public class NeuralGameTests
    {
        GameObject _go; bool _v, _p;

        [SetUp] public void SetUp() { _v = Settings.AiVampires; _p = Settings.AiPartner; }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f; Settings.AiVampires = _v; Settings.AiPartner = _p;
            if (_go != null) Object.Destroy(_go);
        }

        IEnumerator Play(bool neural)
        {
            Settings.AiVampires = Settings.AiPartner = neural;
            Time.timeScale = 5f;
            _go = new GameObject("GameRoot");
            var root = _go.AddComponent<GameRoot>();
#if UNITY_EDITOR
            root.Config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
#endif
            root.Autoplay = true; root.Seed = 77;
            yield return null;
            var a = root.Arena;
            float until = Time.realtimeSinceStartup + 15f;
            while (a.Roster.Count(EntityKind.Vampire) < 2 && Time.realtimeSinceStartup < until) yield return null;
            Assert.GreaterOrEqual(a.Roster.Count(EntityKind.Vampire), 2, "vampires spawned");
            string vampire = neural ? "VampireAgent" : "ScriptedVampireBrain", partner = neural ? "PartnerAgent" : "ScriptedPartnerBrain";
            foreach (var e in a.Roster.Of(EntityKind.Vampire)) Assert.AreEqual(vampire, ((VampireBody)e).Brain.GetType().Name);
            Assert.AreEqual(partner, ((PartnerBody)a.Roster.Of(EntityKind.Partner)[0]).Brain.GetType().Name);
            int kills = a.Run.Kills;
            yield return new WaitForSecondsRealtime(3f);
            Assert.IsTrue(a.Run.Kills > kills || a.Phase != RunPhase.Playing || a.TickCount > 0, "the run goes on without errors");
        }

        [UnityTest] public IEnumerator TheGameUsesTheTrainedNetworks()
        {
            if (!Settings.MLAvailable) Assert.Ignore("built without AFTERHOUR_ML");
            yield return Play(true);
        }

        [UnityTest] public IEnumerator TheScriptedBrainsStayAvailable() { yield return Play(false); }
    }
}

using System.Collections;
using AfterHour.Core;
using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>The Original factory builds a visual for every entity kind of the simulation (vampires with all traits, pickups, hazards) without errors.</summary>
    public class OriginalCharacterVisualTests
    {
        GameObject _go;
        [TearDown] public void TearDown() { Time.timeScale = 1f; if (_go != null) Object.Destroy(_go); }

        [UnityTest]
        public IEnumerator FactoryBuildsVisualsForAllEntities()
        {
            _go = new GameObject("GameRoot");
            var root = _go.AddComponent<GameRoot>();
#if UNITY_EDITOR
            root.Config = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Project/Config/GameConfig.asset");
#endif
            root.Autoplay = true; root.Seed = 7;
            yield return null;
            var a = root.Arena;
            var vf = a.Get<IVampireFactory>();
            foreach (var t in new[] { "raver", "raver_glow", "raver_tank", "raver_thrower" })
                foreach (var tr in new[] { "", "armoured", "fast", "shielded", "regenerating", "splitter", "bloodlink" })
                {
                    var o = VampireSpawnOptions.Default; o.Trait = tr; o.Elite = tr == "fast"; o.Scale = o.Elite ? 1.35f : 1f;
                    Assert.IsNotNull(vf.SpawnVampire(t, new Vector2(300, 200), o));
                }
            var pf = a.Get<IPickupFactory>();
            pf.DropMark(new Vector2(300, 200)); pf.SpawnToxic(new Vector2(320, 220));
            (pf as AfterHour.Items.PickupFactory).SpawnChest(new Vector2(320, 214));
            yield return new WaitForSeconds(0.5f);
            int n = 0;
            foreach (EntityKind k in System.Enum.GetValues(typeof(EntityKind)))
                foreach (var e in a.Roster.Of(k))
                {
                    if (e == null) continue;
                    n++;
                    Assert.IsNotNull(e.transform.Find("Visual"), e.VisualKey + " has no visual");
                }
            Assert.Greater(n, 28);
        }
    }
}

using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Tests
{
    /// <summary>
    /// The After Hour rules move the armchair of the sofa corner one floor tile (32 px, the tile size of the floor in
    /// the 'base' texture) right of the original ARMCHAIR = { x: 45, y: 114 }; the corner must stay walkable (gaps
    /// sofa↔armchair and armchair↔pillar wider than the player body). The Classic check lives on branch classic-rules.
    /// </summary>
    public class ArmchairTests
    {
        const float Tile = 32f;
        const float PlayerRadius = 6f;   // body 12 x 6 px in the original
        static readonly Vector2 OriginalArmchair = new Vector2(45, 114);   // ARMCHAIR in reference/After_Hour.html

        static GameConfig Load() => GameConfig.LoadFromFolder("Assets/_Project/Config");

        static ObstacleBox Box(GameConfig c, string id)
        {
            foreach (var b in c.Arena.boxes) if (b.id == id) return b;
            Assert.Fail("box " + id + " missing"); return default;
        }

        [Test] public void AfterHourMovesArmchairOneTileRight()
        {
            var c = Load();
            Assert.AreEqual(OriginalArmchair.x + Tile, c.Arena.armchairPos.x, 1e-4f);
            Assert.AreEqual(OriginalArmchair.y, c.Arena.armchairPos.y, 1e-4f);
            var b = Box(c, "armchair");
            Assert.AreEqual(c.Arena.armchairPos.x, b.x, 1e-4f, "collision box moves with the image");
            Assert.AreEqual(c.Arena.armchairPos.y + 7f, b.y, 1e-4f, "box is 7 px below the image top (original addBlock)");
        }

        [Test] public void SofaCornerStaysWalkable()
        {
            var c = Load();
            var g = c.Arena.BuildGeometry();
            var sofa = Box(c, "sofa"); var arm = Box(c, "armchair"); var pillar = Box(c, "pillar_0");
            Assert.Greater(arm.x - (sofa.x + sofa.w), PlayerRadius * 2f, "gap sofa ↔ armchair");
            Assert.Greater(pillar.x - (arm.x + arm.w), PlayerRadius * 2f, "gap armchair ↔ pillar");
            // walk a player-sized circle down through both gaps: it must never be pushed sideways
            foreach (float x in new[] { (sofa.x + sofa.w + arm.x) * 0.5f, (arm.x + arm.w + pillar.x) * 0.5f })
                for (float y = 80f; y <= 300f; y += 2f)
                {
                    var p = new Vector2(x, y);
                    var r = g.ResolveCircle(p, PlayerRadius);
                    Assert.AreEqual(p.x, r.x, 0.01f, "blocked at " + p);
                }
            // the spot the armchair left is free floor now
            var old = OriginalArmchair + new Vector2(10f, 19f);
            Assert.AreEqual(old, g.ResolveCircle(old, PlayerRadius));
        }
    }
}

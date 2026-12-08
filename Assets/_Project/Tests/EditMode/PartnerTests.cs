using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Partner;

namespace AfterHour.Tests.EditMode
{
    /// <summary>EditMode tests of the pure partner helpers (stats per wave, follow point, target choice).</summary>
    public class PartnerTests
    {
        static readonly PartnerConfig C = new PartnerConfig();

        [Test] public void HpPerWave() { Assert.AreEqual(80f, PartnerLogic.MaxHpForWave(C, 1)); Assert.AreEqual(80f + 4f * 9f, PartnerLogic.MaxHpForWave(C, 10)); }

        [Test] public void DamagePerWave()
        {
            Assert.AreEqual(2f, PartnerLogic.DamageForWave(C, 1));
            Assert.AreEqual(2f, PartnerLogic.DamageForWave(C, 4));
            Assert.AreEqual(3f, PartnerLogic.DamageForWave(C, 5));
            Assert.AreEqual(10f, PartnerLogic.DamageForWave(C, 40));
        }

        [Test] public void FollowStaysInsideBand()
        {
            var p = PartnerLogic.FollowPoint(Vector2.zero, new Vector2(50, 0), false, default, 30, 70);
            Assert.AreEqual(new Vector2(50, 0), p);
        }

        [Test] public void FollowComesCloserWhenFar()
        {
            var p = PartnerLogic.FollowPoint(Vector2.zero, new Vector2(200, 0), false, default, 30, 70);
            Assert.AreEqual(50f, p.magnitude, 0.01f);
            Assert.Greater(p.x, 0f);
        }

        [Test] public void FollowGoesBehindPlayerFromThreat()
        {
            var p = PartnerLogic.FollowPoint(Vector2.zero, new Vector2(0, 60), true, new Vector2(100, 0), 30, 70);
            Assert.Less(p.x, 0f); // threat on the right -> partner on the left
            Assert.AreEqual(50f, p.magnitude, 0.01f);
        }

        [Test] public void ClosestTargetWins()
        {
            var c = new List<Vector2> { new Vector2(100, 0), new Vector2(40, 0) };
            Assert.AreEqual(1, PartnerLogic.PickBest(c, Vector2.zero, Vector2.zero, 150f));
        }

        [Test] public void TargetNearPlayerPreferred()
        {
            // partner at origin, player at (0,100): A is 60 from partner but far from the player, B is 70 but near the player
            var c = new List<Vector2> { new Vector2(60, -10), new Vector2(0, 70) };
            Assert.AreEqual(1, PartnerLogic.PickBest(c, Vector2.zero, new Vector2(0, 100), 150f));
        }

        [Test] public void OutOfRangeIgnored()
        {
            var c = new List<Vector2> { new Vector2(300, 0) };
            Assert.AreEqual(-1, PartnerLogic.PickBest(c, Vector2.zero, Vector2.zero, 150f));
        }

        [Test] public void RepulsionPushesAway()
        {
            var r = PartnerLogic.Repulsion(Vector2.zero, new List<Vector2> { new Vector2(20, 0) }, 45f);
            Assert.Less(r.x, 0f);
            Assert.AreEqual(Vector2.zero, PartnerLogic.Repulsion(Vector2.zero, new List<Vector2> { new Vector2(80, 0) }, 45f));
        }
    }
}

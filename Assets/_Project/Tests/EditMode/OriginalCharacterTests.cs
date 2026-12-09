using AfterHour.Art.Original;
using NUnit.Framework;

namespace AfterHour.Tests.EditMode
{
    /// <summary>Every VisualKey the simulation uses must map to an Original visual kind, and every texture those visuals draw must exist in the extracted sprite library.</summary>
    public class OriginalCharacterTests
    {
        static readonly string[] Keys =
        {
            "player", "partner", "vampire.raver", "vampire.raver_glow", "vampire.raver_tank", "vampire.raver_thrower", "boss", "boss_disc",
            "boss_bass_ring", "bullet", "bullet.partner", "waveshot", "bottle", "mark", "toxic", "chest", "shard",
        };
        static readonly string[] Textures =
        {
            "player_pistol", "player_katana", "raver", "raver_glow", "raver_tank", "raver_thrower", "boss", "disc", "bullet", "waveshot",
            "bottle", "mark", "px", "px1", "ab_sub", "crate_0", "bbroken_0", "bbroken_1", "bbroken_2",
        };

        [Test] public void EveryVisualKeyHasAVisual()
        {
            foreach (var k in Keys) Assert.IsNotNull(OriginalVisualFactory.KindOf(k), k);
            Assert.IsNull(OriginalVisualFactory.KindOf("nonsense"));
        }

        [Test] public void EveryDrawnTextureExists()
        {
            foreach (var t in Textures) Assert.IsTrue(OriginalSprites.Has(t), t);
        }

        [Test] public void TweenYoyoRepeatMatchesPhaser()
        {
            // alpha 0.35, 75 ms yoyo, repeat 3 = 8 x 75 ms = 600 ms, ending at the start value
            var tw = new OriginalTweens(); float last = -1f; bool done = false;
            tw.Add(0.075f, k => last = k, () => done = true, 0f, null, true, 3);
            for (int i = 0; i < 59; i++) tw.Tick(0.01f);
            Assert.IsFalse(done);
            tw.Tick(0.02f);
            Assert.IsTrue(done);
            Assert.AreEqual(0f, last, 1e-4f);
        }
    }
}

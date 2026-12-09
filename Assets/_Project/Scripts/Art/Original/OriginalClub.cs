using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// The static club of the original (ClubScene.create, After_Hour.html ~2210–2250): the pre-drawn floor/walls image
    /// 'base', Count 909 standing behind his DJ booth, the booth, four pillars, sofa and armchair, each with Phaser's
    /// position, origin and depth (pillars and furniture sort by their lower edge so characters walk behind them).
    /// Why separate: decor scatter, lights and the boss decor states build on top of these objects.
    /// </summary>
    public sealed class OriginalClub : OriginalStage.IPart
    {
        public static readonly Vector2Int[] Pillars = { new Vector2Int(135, 108), new Vector2Int(135, 210), new Vector2Int(472, 108), new Vector2Int(472, 210) };
        public static readonly Vector2 Sofa = new Vector2(13, 150), Armchair = new Vector2(45, 114);

        public Transform Root { get; private set; }
        public PImage Base { get; private set; }
        public PImage Boss { get; private set; }
        public PImage Booth { get; private set; }

        public void Attach(OriginalStage stage)
        {
            var a = stage.Arena;
            Root = new GameObject("Club").transform;
            Root.SetParent(stage.transform, false);
            Base = PImage.Create(Root, a, "base", 0, 0, 0f, 0f, -10000f);
            Boss = PImage.Create(Root, a, "boss", 320, 66, 0.5f, 1f, -6000f, "BossAtBooth");
            Booth = PImage.Create(Root, a, "booth", 236, 56, 0f, 0f, -5000f);
            for (int i = 0; i < Pillars.Length; i++)
            {
                var p = Pillars[i];
                PImage.Create(Root, a, "pillar_" + i, p.x - 4, p.y - 68, 0f, 0f, p.y + 46, "Pillar" + i);
            }
            var sofa = a != null && a.Config != null && a.Config.Arena != null ? a.Config.Arena.sofaPos : Sofa;
            PImage.Create(Root, a, "sofa", sofa.x, sofa.y, 0f, 0f, sofa.y + 90);
            var arm = ArmchairPosition(a);
            PImage.Create(Root, a, "armchair", arm.x, arm.y, 0f, 0f, arm.y + 34);
        }

        /// <summary>Armchair top-left (arena config <c>armchairPos</c>; the collision box is the config box "armchair").</summary>
        public static Vector2 ArmchairPosition(Arena a)
            => a != null && a.Config != null && a.Config.Arena != null ? a.Config.Arena.armchairPos : Armchair;

        public void Tick(float dt) { }
        public void Detach() { }
    }
}

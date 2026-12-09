using System.Collections.Generic;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Constant tables of the original's decor code (After_Hour.html ~2077–2145): the size of every decor atlas frame
    /// (DECOR_FRAMES, only w/h are needed because the frames are separate textures here) and the placement rules
    /// (wall/floor block lists). Why embedded: the random-call sequence of the scatter must not depend on loaded assets.
    /// </summary>
    public static class OriginalDecorData
    {
        public static readonly Dictionary<string, (int w, int h)> Frames = new Dictionary<string, (int w, int h)>
        {
            { "poster_0", (18, 26) },
            { "poster_1", (18, 26) },
            { "poster_2", (18, 26) },
            { "poster_3", (18, 26) },
            { "poster_4", (18, 26) },
            { "poster_5", (18, 26) },
            { "poster_6", (18, 26) },
            { "poster_7", (18, 26) },
            { "poster_8", (18, 26) },
            { "poster_9", (18, 26) },
            { "poster_10", (18, 26) },
            { "poster_11", (18, 26) },
            { "poster_12", (18, 26) },
            { "poster_13", (18, 26) },
            { "poster_14", (18, 26) },
            { "poster_15", (18, 26) },
            { "mat", (12, 24) },
            { "crate_0", (20, 21) },
            { "crate_1", (20, 21) },
            { "crate_2", (20, 21) },
            { "crate_3", (20, 21) },
            { "crate_4", (20, 21) },
            { "crate_5", (20, 21) },
            { "bottle_3", (6, 14) },
            { "bottle_4", (6, 14) },
            { "totebag", (12, 14) },
            { "tag_0", (21, 12) },
            { "tag_1", (26, 12) },
            { "tag_2", (26, 12) },
            { "tag_3", (21, 12) },
            { "tag_4", (21, 12) },
            { "tag_5", (26, 12) },
            { "tag_6", (21, 12) },
            { "tag_7", (21, 12) },
            { "tag_8", (21, 12) },
            { "tag_9", (21, 12) },
            { "tag_10", (21, 12) },
            { "tag_11", (26, 12) },
            { "tag_12", (21, 12) },
            { "tag_13", (26, 12) },
            { "tag_14", (26, 12) },
            { "tag_15", (26, 12) },
            { "handbag", (12, 11) },
            { "caps_0", (15, 10) },
            { "caps_1", (15, 10) },
            { "caps_2", (15, 10) },
            { "puddle_1", (22, 10) },
            { "dirt_0", (14, 10) },
            { "dirt_1", (14, 10) },
            { "dirt_2", (14, 10) },
            { "dirt_3", (14, 10) },
            { "dirt_4", (14, 10) },
            { "dirt_5", (14, 10) },
            { "bbroken_0", (17, 9) },
            { "bbroken_1", (17, 9) },
            { "bbroken_2", (17, 9) },
            { "baggy_0", (8, 9) },
            { "baggy_1", (8, 9) },
            { "puddle_0", (18, 9) },
            { "briefs", (12, 9) },
            { "glass_bier", (7, 9) },
            { "glass_longdrink", (7, 9) },
            { "glass_shot", (7, 9) },
            { "glass_mate", (7, 9) },
            { "puddle_2", (14, 8) },
            { "can_0", (12, 7) },
            { "can_1", (12, 7) },
            { "can_2", (12, 7) },
            { "can_3", (12, 7) },
            { "can_4", (12, 7) },
            { "sticker_0", (7, 7) },
            { "sticker_1", (7, 7) },
            { "sticker_4", (7, 7) },
            { "sticker_6", (7, 7) },
            { "sticker_7", (7, 7) },
            { "sticker_8", (7, 7) },
            { "sticker_11", (7, 7) },
            { "sticker_13", (7, 7) },
            { "sticker_14", (7, 7) },
            { "sticker_15", (7, 7) },
            { "sticker_18", (7, 7) },
            { "sticker_20", (7, 7) },
            { "sticker_21", (7, 7) },
            { "sticker_22", (7, 7) },
            { "sticker_25", (7, 7) },
            { "sticker_27", (7, 7) },
            { "sticker_28", (7, 7) },
            { "sticker_29", (7, 7) },
            { "sticker_32", (7, 7) },
            { "sticker_34", (7, 7) },
            { "sticker_35", (7, 7) },
            { "sticker_36", (7, 7) },
            { "sticker_39", (7, 7) },
            { "bottle_0", (15, 6) },
            { "bottle_1", (15, 6) },
            { "bottle_2", (15, 6) },
            { "sticker_3", (10, 6) },
            { "sticker_5", (10, 6) },
            { "sticker_10", (10, 6) },
            { "sticker_12", (10, 6) },
            { "sticker_17", (10, 6) },
            { "sticker_19", (10, 6) },
            { "sticker_24", (10, 6) },
            { "sticker_26", (10, 6) },
            { "sticker_31", (10, 6) },
            { "sticker_33", (10, 6) },
            { "sticker_38", (10, 6) },
            { "sticker_2", (9, 5) },
            { "sticker_9", (9, 5) },
            { "sticker_16", (9, 5) },
            { "sticker_23", (9, 5) },
            { "sticker_30", (9, 5) },
            { "sticker_37", (9, 5) },
        };

        public const int WallY0 = 12, WallY1 = 28;
        public static readonly int[][] Pillars = { new[] { 135, 108 }, new[] { 135, 210 }, new[] { 472, 108 }, new[] { 472, 210 } };
        public static readonly int[][] WallBlock;
        /// <summary>FLOOR_BLOCK without the sofa corner and the pillar boxes (added by OriginalDecor, the sofa corner depends on the armchair position).</summary>
        public static readonly int[][] FloorBlockFixed =
        {
            new[] { 0, 0, 640, 30 }, new[] { 12, 28, 64, 70 }, new[] { 576, 28, 640, 70 }, new[] { 190, 28, 226, 66 }, new[] { 414, 28, 450, 66 },
            new[] { 232, 0, 408, 106 }, new[] { 530, 88, 640, 296 },
        };
        /// <summary>Exit spawn points (EXITS[].spawn).</summary>
        public static readonly float[][] ExitSpawns = { new float[] { 108, 42 }, new float[] { 532, 42 }, new float[] { 108, 330 }, new float[] { 532, 330 } };
        public static readonly int[] BarCounter = { 572, 108, 594, 268 };

        static OriginalDecorData()
        {
            var l = new List<int[]>
            {
                new[] { 0, 0, 72, 72 }, new[] { 568, 0, 640, 72 }, new[] { 82, 0, 134, 32 }, new[] { 506, 0, 558, 32 },
                new[] { 186, 18, 230, 72 }, new[] { 408, 18, 454, 72 }, new[] { 242, 0, 280, 64 }, new[] { 364, 6, 402, 44 },
            };
            foreach (int lx in new[] { 163, 203, 243, 283, 323, 363, 403, 443, 483 }) l.Add(new[] { lx - 6, 0, lx + 6, 15 });
            WallBlock = l.ToArray();
        }
    }
}

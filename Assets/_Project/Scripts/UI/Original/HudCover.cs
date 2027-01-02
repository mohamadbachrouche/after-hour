using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// The maths of the see-through HUD: is a character behind a HUD block, and how opaque should the block be then.
    /// Why separate: pure functions, so they are testable without a canvas. All rects are in sim pixels (y down).
    /// </summary>
    public static class HudCover
    {
        /// <summary>The block is grown by this much: about half a character in sim pixels.</summary>
        public const float CharacterPad = 16f;
        public const float Clear = 1f, OverOthers = 0.6f, OverPlayer = 0.3f;

        /// <summary>A block in UI design units (from the top left, y down) as a rect in sim pixels.</summary>
        public static Rect SimRect(float left, float top, float width, float height, float designWidth, float arenaWidth)
        {
            float k = arenaWidth / designWidth;
            return new Rect(left * k, top * k, width * k, height * k);
        }

        public static bool Covers(Rect block, Vector2 pos)
            => pos.x >= block.xMin - CharacterPad && pos.x <= block.xMax + CharacterPad
            && pos.y >= block.yMin - CharacterPad && pos.y <= block.yMax + CharacterPad;

        public static float Alpha(bool behindPlayer, bool behindOthers)
            => behindPlayer ? OverPlayer : behindOthers ? OverOthers : Clear;
    }
}

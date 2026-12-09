using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Index of every texture of the original web game (extracted pixel-exact into Assets/_Project/Art/Original:
    /// ASSETS → Sprites, ICONS → Icons, decor atlas frames → Decor, runtime-generated → Generated), by the
    /// original texture key. Built by Tools/AfterHour/Build Original Sprite Library and loaded from
    /// Resources/Original/SpriteLibrary. Why an asset: sprites stay in player builds and lookups need no paths.
    /// </summary>
    public sealed class OriginalSpriteLibrary : ScriptableObject
    {
        public string[] Keys = new string[0];
        public Texture2D[] Textures = new Texture2D[0];
    }
}

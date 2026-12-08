using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>
    /// ScriptableObject that references the JSON config files so they are included in builds.
    /// Created by Tools > AfterHour > Build Game Scene. At runtime <see cref="Build"/> parses them.
    /// </summary>
    [CreateAssetMenu(menuName = "AfterHour/Game Config Asset")]
    public sealed class GameConfigAsset : ScriptableObject
    {
        [Tooltip("Same order as GameConfig.Files")]
        public TextAsset[] files = new TextAsset[0];

        public GameConfig Build()
        {
            var texts = new string[GameConfig.Files.Length];
            for (int i = 0; i < texts.Length && i < files.Length; i++) texts[i] = files[i] != null ? files[i].text : null;
            return GameConfig.FromJson(texts);
        }
    }
}

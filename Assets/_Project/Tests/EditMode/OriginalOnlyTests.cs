using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AfterHour.Tests
{
    /// <summary>
    /// main contains only Philipp's look: no 3D-theme code, models, shaders, theme switches or generated music remain
    /// (the 3D version lives on branch 3d-brawl-stars, tag 3d-final), and every texture extracted from the original
    /// (Art/Original/manifest.json) exists as a file.
    /// </summary>
    public class OriginalOnlyTests
    {
        const string P = "Assets/_Project";

        [Test] public void No3DModelsShadersOrThemeFolders()
        {
            var models = Directory.GetFiles("Assets", "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".glb") || f.EndsWith(".gltf") || f.EndsWith(".fbx") || f.EndsWith(".FBX") || f.EndsWith(".obj") || f.EndsWith(".blend")).ToArray();
            CollectionAssert.IsEmpty(models, "3D models must be gone");
            foreach (var d in new[] { "Art/Characters", "Art/Club", "Art/Fx", "Art/Shaders", "Art/UI", "Scripts/Art/Characters", "Scripts/Art/Club", "Scripts/Art/Fx", "Scripts/Art/Props", "Audio/Music", "Resources/Fx", "Resources/Materials" })
                Assert.IsFalse(Directory.Exists(Path.Combine(P, d)), d + " must be gone");
            Assert.IsFalse(File.Exists(Path.Combine(P, "Scripts/Core/ThemePrefs.cs")), "no theme switching on main");
        }

        [Test] public void NoThemeCodeLeft()
        {
            foreach (var f in Directory.GetFiles(Path.Combine(P, "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                var s = File.ReadAllText(f);
                foreach (var bad in new[] { "ThemePrefs", "ClubTheme", "afterhourTheme", "namespace AfterHour.Art.Characters", "namespace AfterHour.Art.Club", "BunkerTheme", "NeonTheme" })
                    StringAssert.DoesNotContain(bad, s, f);
            }
            foreach (var t in new[] { "make_audio.py", "make_audio_neon.py", "make_music_all.py" })
                Assert.IsFalse(File.Exists(Path.Combine("tools/audio", t)), t + " must be gone");
        }

        [Test] public void EveryExtractedTextureExists()
        {
            var json = File.ReadAllText(Path.Combine(P, "Art/Original/manifest.json"));
            var files = System.Text.RegularExpressions.Regex.Matches(json, "\"file\"\\s*:\\s*\"([^\"]+)\"");
            Assert.Greater(files.Count, 240, "manifest lists all extracted textures");
            foreach (System.Text.RegularExpressions.Match m in files)
            {
                var path = Path.Combine(P, "Art/Original", m.Groups[1].Value);
                Assert.IsTrue(File.Exists(path), "missing " + path);
                var head = new byte[8];
                using (var fs = File.OpenRead(path)) fs.Read(head, 0, 8);
                Assert.AreEqual(0x89, head[0], path + " is not a PNG (LFS pointer?)");
            }
        }
    }
}

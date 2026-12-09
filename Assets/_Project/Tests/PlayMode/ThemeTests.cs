using System.Collections;
using AfterHour.Audio;
using AfterHour.Core;
using AfterHour.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// Both club styles boot and play: Neon (the frozen overnight build) and Bunker (Berlin techno restyle). For each
    /// theme the shell must build that theme's club + lighting, play that theme's music set, and dress the vampires
    /// accordingly (Bunker vampires wear procedural capes, Neon ravers do not; the boss had a cape in both). Restores the player's style preference.
    /// </summary>
    public class ThemeTests
    {
        GameObject _go;
        string _savedPref;

        [SetUp] public void SetUp() { _savedPref = PlayerPrefs.HasKey(ThemePrefs.Key) ? PlayerPrefs.GetString(ThemePrefs.Key) : null; }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_go != null) Object.Destroy(_go);
            if (_savedPref != null) PlayerPrefs.SetString(ThemePrefs.Key, _savedPref); else PlayerPrefs.DeleteKey(ThemePrefs.Key);
            ThemePrefs.ApplyPreferred();
        }

        [UnityTest] public IEnumerator Neon_BuildsOvernightClubAndMusic() => Run(ClubTheme.Neon);
        [UnityTest] public IEnumerator Bunker_BuildsTechnoClubAndMusic() => Run(ClubTheme.Bunker);

        /// <summary>Switching style mid-run rebuilds the art layer live: run keeps going, one visual per entity, no leftovers.</summary>
        [UnityTest]
        public IEnumerator SwitchMidRun_RebuildsArtAndKeepsRun()
        {
            ThemePrefs.Preferred = ClubTheme.Bunker;
            Time.timeScale = 5f;
            _go = new GameObject("GameRoot");
            var root = _go.AddComponent<GameRoot>();
            root.Autoplay = true;
            root.Seed = 91;
            yield return null;
            yield return new WaitForSecondsRealtime(2.5f);
            long ticks = root.Arena.TickCount;
            foreach (var target in new[] { ClubTheme.Neon, ClubTheme.Bunker })
            {
                ThemePrefs.Switch(target);
                yield return null; yield return null;            // destroyed objects are gone after the frame
                yield return new WaitForSecondsRealtime(1f);
                bool neon = target == ClubTheme.Neon;
                Assert.AreEqual(target, ThemePrefs.Active);
                Assert.AreEqual(neon, root.Art.GetComponentInChildren<AfterHour.Art.Club.Neon.ClubAnimator>(true) != null, "neon club after switch");
                Assert.AreEqual(!neon, root.Art.GetComponentInChildren<AfterHour.Art.Club.ClubAnimator>(true) != null, "bunker club after switch");
                Assert.AreEqual(1, _go.GetComponentsInChildren<AfterHour.Art.ArtDirector>(true).Length, "exactly one art layer");
                foreach (var e in root.Arena.GetComponentsInChildren<SimEntity>())
                {
                    int vis = 0;
                    foreach (Transform c in e.transform) { Assert.AreNotEqual("Visual(old)", c.name, "old visual left on " + e.name); if (c.name == "Visual") vis++; }
                    Assert.LessOrEqual(vis, 1, "two visuals on " + e.name);
                }
                Assert.Greater(root.Arena.TickCount, ticks, "run keeps ticking");
                ticks = root.Arena.TickCount;
            }
        }

        IEnumerator Run(ClubTheme theme)
        {
            ThemePrefs.Preferred = theme;
            Time.timeScale = 5f;
            _go = new GameObject("GameRoot");
            var root = _go.AddComponent<GameRoot>();
            root.Autoplay = true;
            root.Seed = 77;
            yield return null;
            Assert.IsTrue(root.Booted);
            Assert.AreEqual(theme, ThemePrefs.Active);
            bool neon = theme == ClubTheme.Neon;

            // club + lighting of the right theme
            Assert.AreEqual(neon, root.Art.GetComponentInChildren<AfterHour.Art.Club.Neon.ClubAnimator>(true) != null, "neon club animator");
            Assert.AreEqual(!neon, root.Art.GetComponentInChildren<AfterHour.Art.Club.ClubAnimator>(true) != null, "bunker club animator");
            Assert.AreEqual(neon, root.Art.GetComponentInChildren<AfterHour.Art.Fx.Neon.ClubLighting>(true) != null, "neon lighting");
            Assert.AreEqual(!neon, root.Art.GetComponentInChildren<AfterHour.Art.Fx.ClubLighting>(true) != null, "bunker lighting");

            yield return new WaitForSecondsRealtime(3f);

            // music of the right set
            var src = root.Audio.Music.GetComponent<AudioSource>();
            Assert.IsNotNull(src.clip, "music clip");
            string th = neon ? AudioLibrary.NeonTheme : AudioLibrary.BunkerTheme;
            Assert.IsTrue(AudioLibrary.Load().TryGetMusic(root.Audio.Music.CurrentBpm, th, AudioPrefs.Track(th), out var expected, out _));
            Assert.AreSame(expected, src.clip, "music set follows the theme");
            Assert.IsTrue(src.isPlaying, "music playing");

            // regular vampires (models named after their role) wear capes only in the Bunker theme;
            // the boss on the DJ booth had a cape in the overnight build too, so it is not counted
            bool anyCape = false;
            foreach (var t in _go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Cape") continue;
                for (var p = t.parent; p != null; p = p.parent)
                    if (p.name.StartsWith("raver")) { anyCape = true; break; }
                if (anyCape) break;
            }
            Assert.AreEqual(!neon, anyCape, "vampire capes");
        }
    }
}

using System;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>Visual + music theme of the club. Neon = the original overnight build, Bunker = the Berlin techno restyle.</summary>
    public enum ClubTheme { Neon, Bunker }

    /// <summary>
    /// Presentation-only setting (docs/ASSUMPTIONS.md A4/A14): which club theme the art and music layers use.
    /// The preferred theme is persisted in PlayerPrefs ("afterhour.theme"); the active theme is fixed for one
    /// scene lifetime (the club is built once at boot) and refreshed by <see cref="ApplyPreferred"/> when the shell
    /// boots. Command line <c>-afterhourTheme neon|bunker</c> overrides the preference (screenshots, tests).
    /// The simulation never reads it.
    /// </summary>
    public static class ThemePrefs
    {
        public const string Key = "afterhour.theme";
        public const ClubTheme Default = ClubTheme.Bunker;
        static ClubTheme? _active;

        public static ClubTheme Preferred
        {
            get
            {
                string cli = CommandLine();
                if (cli != null) return Parse(cli);
                return PlayerPrefs.HasKey(Key) ? Parse(PlayerPrefs.GetString(Key)) : Default;
            }
            set { PlayerPrefs.SetString(Key, value == ClubTheme.Neon ? "neon" : "bunker"); PlayerPrefs.Save(); }
        }

        /// <summary>Theme the current scene was built with.</summary>
        public static ClubTheme Active => _active ?? (_active = Preferred).Value;
        public static bool IsNeon => Active == ClubTheme.Neon;
        /// <summary>True when the player picked another theme than the one on screen (applies on the next boot).</summary>
        public static bool Pending => Preferred != Active;

        /// <summary>Called by the shell before the art/audio layers are built.</summary>
        public static void ApplyPreferred() => _active = Preferred;

        static ClubTheme Parse(string s) => string.Equals(s, "neon", StringComparison.OrdinalIgnoreCase) ? ClubTheme.Neon : ClubTheme.Bunker;

        static string CommandLine()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-afterhourTheme") return a[i + 1];
            return null;
        }
    }
}

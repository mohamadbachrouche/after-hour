using System;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.UI
{
    /// <summary>
    /// WebGL has no command line, so the few presentation switches (hands-free demo, club theme) come from the page URL:
    /// <c>index.html?autoplay=1&amp;theme=neon</c>. <c>?debug</c> enables extra logging. Presentation only;
    /// on every other platform it does nothing.
    /// </summary>
    public static class WebLaunch
    {
        /// <summary>Value of a query parameter of the page URL ("" when present without value, null when absent or not WebGL).</summary>
        public static string Query(string key)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var url = Application.absoluteURL ?? "";
            int q = url.IndexOf('?');
            if (q < 0) return null;
            int h = url.IndexOf('#', q);
            var qs = h < 0 ? url.Substring(q + 1) : url.Substring(q + 1, h - q - 1);
            foreach (var pair in qs.Split('&'))
            {
                int eq = pair.IndexOf('=');
                var k = eq < 0 ? pair : pair.Substring(0, eq);
                if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) return eq < 0 ? "" : Uri.UnescapeDataString(pair.Substring(eq + 1));
            }
#endif
            return null;
        }

        public static bool DebugLog => Query("debug") != null;

        /// <summary>True for ?autoplay=1 (WebGL only).</summary>
        public static bool Autoplay { get { var v = Query("autoplay"); return v != null && v != "0"; } }

        /// <summary>Applies ?theme=neon|bunker to the saved preference (WebGL only). Call before ThemePrefs.ApplyPreferred.</summary>
        public static void ApplyTheme()
        {
            var t = Query("theme");
            if (t == null) return;
            ThemePrefs.Preferred = string.Equals(t, "neon", StringComparison.OrdinalIgnoreCase) ? ClubTheme.Neon : ClubTheme.Bunker;
        }
    }
}

using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Art module (order 30) of the graphics pass "dynamic club lighting, VFX and post-processing": builds the
    /// light rig, the post-processing volumes and the VFX pools under one "ClubFx" object of the ArtDirector.
    /// The club theme (<see cref="ThemePrefs"/>) picks the Neon (overnight) or the Bunker versions.
    /// It does not touch the greybox club or the entity visuals, so it composes with the other art modules.
    /// </summary>
    public static class FxModule
    {
        [ArtModule(30)]
        static void Attach(Arena arena, CameraRig rig, ArtDirector art)
        {
            var args = System.Environment.GetCommandLineArgs();
            var root = new GameObject("ClubFx");
            if (System.Array.IndexOf(args, "-afterhourFps") >= 0) root.AddComponent<FxDebugFps>();
            if (System.Array.IndexOf(args, "-afterhourNoFx") >= 0) return;       // A/B switch for performance checks
            root.transform.SetParent(art.transform, false);
            var state = art.gameObject.GetComponent<ClubLightingState>() ?? art.gameObject.AddComponent<ClubLightingState>();
            // A/B switches for performance checks: -afterhourNoLights / -afterhourNoPost / -afterhourNoVfx
            bool neon = ThemePrefs.IsNeon;   // Neon = frozen overnight versions, else the Bunker restyle
            if (System.Array.IndexOf(args, "-afterhourNoLights") < 0) { if (neon) root.AddComponent<Neon.ClubLighting>().Attach(arena, rig, state); else root.AddComponent<ClubLighting>().Attach(arena, rig, state); }
            if (System.Array.IndexOf(args, "-afterhourNoPost") < 0) { if (neon) root.AddComponent<Neon.ClubPostFx>().Attach(arena, rig); else root.AddComponent<ClubPostFx>().Attach(arena, rig); }
            if (System.Array.IndexOf(args, "-afterhourNoVfx") < 0) { if (neon) root.AddComponent<Neon.ClubVfx>().Attach(arena); else root.AddComponent<ClubVfx>().Attach(arena); }
        }
    }
}

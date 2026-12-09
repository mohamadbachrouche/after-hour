using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Art module (order 30) of the graphics pass "dynamic club lighting, VFX and post-processing": builds the
    /// light rig, the post-processing volumes and the VFX pools under one "ClubFx" object of the ArtDirector.
    /// It does not touch the greybox club or the entity visuals, so it composes with the other art modules.
    /// </summary>
    public static class FxModule
    {
        [ArtModule(30)]
        static void Attach(Arena arena, CameraRig rig, ArtDirector art)
        {
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-afterhourNoFx") >= 0) return;       // A/B switch for performance checks
            var root = new GameObject("ClubFx");
            root.transform.SetParent(art.transform, false);
            var state = art.gameObject.GetComponent<ClubLightingState>() ?? art.gameObject.AddComponent<ClubLightingState>();
            root.AddComponent<ClubLighting>().Attach(arena, rig, state);
            root.AddComponent<ClubPostFx>().Attach(arena, rig);
            root.AddComponent<ClubVfx>().Attach(arena);
            foreach (var a in args)
                if (a == "-afterhourFps") { root.AddComponent<FxDebugFps>(); break; }
        }
    }
}

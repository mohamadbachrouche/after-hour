using AfterHour.Core;

namespace AfterHour.Art.Club
{
    /// <summary>
    /// Art module hook (order 20): replaces the greybox club of the ArtDirector with the real club environment.
    /// The club theme (<see cref="ThemePrefs"/>) picks the Neon (overnight) or the Bunker builder.
    /// Why: the graphics pass is split into independent modules that never edit each other's files.
    /// </summary>
    public static class ClubArtModule
    {
        [ArtModule(20)]
        static void Attach(Arena a, CameraRig rig, ArtDirector art)
        {
            art.SkipGreyboxClub = true;
            if (ThemePrefs.IsNeon) Neon.ClubBuilder.Build(a, art.transform, rig);   // original overnight club
            else ClubBuilder.Build(a, art.transform, rig);                               // Berlin techno bunker
        }
    }
}

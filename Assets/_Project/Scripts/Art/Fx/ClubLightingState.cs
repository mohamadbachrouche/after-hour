using UnityEngine;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Read-only lighting facts for other art modules (character art, environment): is the club blacked out
    /// (vampire eyes should glow), are the house lights on, how hard is a strobe flash. Written only by
    /// <see cref="ClubLighting"/>; found with <c>art.GetComponent&lt;ClubLightingState&gt;()</c>.
    /// </summary>
    public sealed class ClubLightingState : MonoBehaviour
    {
        /// <summary>True while a blackout beat is dark (lights off except strobes and glowing eyes).</summary>
        public bool Blackout;
        /// <summary>0..1 how dark the club currently is (smoothed, 1 = full blackout).</summary>
        public float Darkness;
        /// <summary>True in intermission / shop / chest (warm bright house lights).</summary>
        public bool HouseLights;
        /// <summary>0..1 current strobe flash.</summary>
        public float Strobe;
        /// <summary>All lamps red (just after a drop).</summary>
        public bool AllRed;
    }
}

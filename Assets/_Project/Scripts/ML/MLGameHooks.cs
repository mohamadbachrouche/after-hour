using UnityEngine;

namespace AfterHour.ML
{
    /// <summary>
    /// Runs once at start-up in builds with the AFTERHOUR_ML define: tells the UI that the trained-AI and
    /// play-recording settings exist (<c>Settings.MLAvailable</c>), and switches the ML-Agents trainer link off unless a
    /// trainer started this app (<c>--mlagents-port</c>), so the game never waits for a trainer that is not there.
    /// </summary>
    public static class MLGameHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            AfterHour.UI.Settings.MLAvailable = true;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--mlagents-port") < 0 && !Application.isEditor)
                Unity.MLAgents.CommunicatorFactory.Enabled = false;
        }
    }
}

using UnityEngine;

namespace AfterHour.ML
{
    /// <summary>
    /// Switches and limits of a training arena. Lives next to the <see cref="Arena"/> component and is
    /// read by the (AFTERHOUR_ML only) MLBrainInstaller, so a training scene can be authored and tested
    /// without ML-Agents. With <see cref="UseMl"/> off every brain stays scripted. It needs its own file:
    /// Unity only serializes a MonoBehaviour whose file has the class name (it used to sit in TrainingArena.cs,
    /// so the prefab lost it).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingConfig : MonoBehaviour
    {
        [Tooltip("Master switch: replace scripted brains with ML-Agents agents (needs the AFTERHOUR_ML define).")]
        public bool UseMl = false;
        public bool MlPlayer = true, MlPartner = true, MlVampires = true, MlBoss = true;
        [Tooltip("At most this many vampires per arena are agents (the rest stay scripted).")]
        public int MaxVampireAgents = 12;
        [Tooltip("Episode ends after this much simulated time (seconds).")]
        public float MaxEpisodeSeconds = 180f;
        [Tooltip("Episode ends (and a new run starts) after this many waves were cleared.")]
        public int EpisodeWaves = 3;
        [Tooltip("Run the bot (BotPlayerBrain) as player when MlPlayer is off or ML is disabled.")]
        public bool BotPlayer = true;
    }
}

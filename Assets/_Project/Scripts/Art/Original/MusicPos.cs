namespace AfterHour.Art.Original
{
    /// <summary>
    /// Where the music is right now, as the original's lights need it (ClubAudio reports the song part and the 16th
    /// step to the scene: onBeat, breakdown sweeps, build-up strobes, drops). Filled by the audio layer through
    /// <see cref="OriginalStage.Music"/>; the lights only read it. Running = false → lights behave as without music.
    /// </summary>
    public struct MusicPos
    {
        public bool Running;
        public int Bpm;
        /// <summary>Seconds since the track started (continues across loops).</summary>
        public double Seconds;
        /// <summary>Beat position since the track started (fractional).</summary>
        public double Beat;
        /// <summary>16th-step index since the track started.</summary>
        public long Step;
        /// <summary>Part kind of the original arrangement: "normal", "breakdown", "buildup", "drop".</summary>
        public string PartKind;
        /// <summary>Part name (Groove, Bridge, Build-up, Drop …).</summary>
        public string PartName;
        /// <summary>Running id of the current part (changes on every new part, also across loops; drop/build-up ids).</summary>
        public int PartId;
        /// <summary>0..1 through the current part.</summary>
        public float PartProgress;
        /// <summary>Beats of the current part.</summary>
        public int PartBeats;
    }
}

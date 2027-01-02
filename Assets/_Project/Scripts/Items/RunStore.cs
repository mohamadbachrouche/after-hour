using UnityEngine;

namespace AfterHour.Items
{
    /// <summary>Where the run save and the best wave live (PlayerPrefs in the game, memory in tests/bots).</summary>
    public interface IRunStore
    {
        bool HasRun { get; }
        string LoadRun();
        void SaveRun(string json);
        void ClearRun();
        int BestWave { get; }
        /// <summary>Stores max(current best, wave) and returns the new best.</summary>
        int SaveBest(int wave);
    }

    /// <summary>
    /// PlayerPrefs store: keys afterhour.bestWave and afterhour.run (JSON of RunState). The best wave is kept only here;
    /// older versions had a second record under afterhour.best, which the constructor merges (the higher one wins) and removes.
    /// </summary>
    public sealed class PlayerPrefsRunStore : IRunStore
    {
        public const string DefaultPrefix = "afterhour.";
        readonly string RunKey, BestKey;

        /// <param name="prefix">Start of the PlayerPrefs keys; tests pass their own so they never touch the player's save.</param>
        public PlayerPrefsRunStore(string prefix = DefaultPrefix)
        {
            RunKey = prefix + "run"; BestKey = prefix + "bestWave";
            string oldBest = prefix + "best";
            if (!PlayerPrefs.HasKey(oldBest)) return;
            int old = PlayerPrefs.GetInt(oldBest, 0);
            PlayerPrefs.DeleteKey(oldBest);
            SaveBest(old);
        }

        public bool HasRun => PlayerPrefs.HasKey(RunKey);
        public string LoadRun() => PlayerPrefs.GetString(RunKey, null);
        public void SaveRun(string json) { PlayerPrefs.SetString(RunKey, json); PlayerPrefs.Save(); }
        public void ClearRun() { PlayerPrefs.DeleteKey(RunKey); PlayerPrefs.Save(); }
        public int BestWave => PlayerPrefs.GetInt(BestKey, 0);
        public int SaveBest(int wave)
        {
            int b = Mathf.Max(wave, BestWave);
            PlayerPrefs.SetInt(BestKey, b); PlayerPrefs.Save();
            return b;
        }
    }

    /// <summary>In-memory store for tests, bots and training arenas (never touches the player's save).</summary>
    public sealed class MemoryRunStore : IRunStore
    {
        string _run; int _best;
        public bool HasRun => !string.IsNullOrEmpty(_run);
        public string LoadRun() => _run;
        public void SaveRun(string json) { _run = json; }
        public void ClearRun() { _run = null; }
        public int BestWave => _best;
        public int SaveBest(int wave) { _best = Mathf.Max(_best, wave); return _best; }
    }
}

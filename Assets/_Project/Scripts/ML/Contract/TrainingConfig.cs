using System;
using UnityEngine;

using AfterHour.Core;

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
        [Tooltip("Each episode starts at a random wave in StartWaveMin..StartWaveMax (boss waves skipped), with a matching build. 1..1 = from the start.")]
        public int StartWaveMin = 1, StartWaveMax = 1;
        [Tooltip("Write one log line per episode (evaluation runs).")]
        public bool LogEpisodes;
        [Tooltip("Share of the arenas in which the -afterhourInfer roles use their model (the others play those roles scripted). 1 = all.")]
        public float InferShare = 1f;
        [Tooltip("Set at runtime in the real game (AI build): roles follow the AI settings at every run start, the player is only observed (recorded), never driven.")]
        public bool GameMode;
        [Tooltip("The bot player gives the partner random orders (follow / hold / focus), so a neural partner learns them.")]
        public bool BotOrders;
        [Tooltip("Trained models play their best action instead of sampling around it (the game always does).")]
        public bool Deterministic;
        [Tooltip("Added to every arena seed: other random episodes for evaluation (0 = the scene's seeds).")]
        public int SeedOffset;
        [Tooltip("Balance tests: overrides EnemiesConfig.attackSlots in this arena (-1 = keep the config).")]
        public int AttackSlotsOverride = -1;
        [Tooltip("Balance tests: overrides EnemiesConfig.slotOwnerOnly (-1 = keep, 0 = off, 1 = on).")]
        public int SlotOwnerOnlyOverride = -1;
        [Tooltip("Record ML-Agents demonstrations (.demo) of the scripted brains of the -afterhourTrain roles into this folder.")]
        public string RecordDemosDir;
        [Tooltip("Log observation + scripted action of every decision into this folder, also while a model drives (imitation, tools/ml/clone.py).")]
        public string TeacherLogDir;
        [Tooltip("Networks (.bytes) in this folder replace the built-in ones (evaluating checkpoints, tools/ml/evaluate.sh).")]
        public string PolicyDir;
        [Tooltip("Quit the app after this many real seconds (0 = never); used by demo recording so the files are closed.")]
        public float QuitAfterSeconds;

        /// <summary>
        /// Training app switches (a standalone build of Training.unity, started by mlagents-learn with
        /// <c>--env-args</c>): <c>-afterhourTrain partner,vampire,player,boss</c> turns ML on for exactly those roles
        /// (the others stay scripted), <c>-afterhourStartWaves 8-30</c> sets the start-wave range,
        /// <c>-afterhourEpisodeWaves n</c> and <c>-afterhourMaxVampireAgents n</c> override the limits.
        /// <c>-afterhourInfer partner</c> lets a trained model (MLModels asset) play that role while another role
        /// trains; with <c>-afterhourTrain</c> given, models are only used for the roles named in <c>-afterhourInfer</c>.
        /// Evaluation: <c>-afterhourLogEpisodes</c> (one log line per episode) and <c>-afterhourTimeScale 20</c>.
        /// <c>-afterhourInferShare 0.5</c>: the inferred roles use their model in only that share of the arenas (the rest stay
        /// scripted), e.g. a partner practising against both scripted and trained vampires.
        /// <c>-afterhourOrders</c>: the bot player gives the partner random orders; <c>-afterhourSeed n</c>: other random episodes;
        /// <c>-afterhourDeterministic</c>: models play their best action instead of sampling.
        /// Balance tests: <c>-afterhourAttackSlots n</c> (0 = off) overrides the attack slots of the config.
        /// Demonstrations: <c>-afterhourRecordDemos dir</c> records the scripted brain of the -afterhourTrain roles (run
        /// without a trainer) for behaviour cloning; <c>-afterhourQuitAfter s</c> quits cleanly so the files are closed.
        /// Without these arguments nothing changes. Returns true if any switch was found.
        /// </summary>
        public bool ApplyCommandLine(string[] args)
        {
            if (args == null) return false;
            bool any = false;
            string train = Arg(args, "-afterhourTrain");
            if (train != null)
            {
                var roles = train.ToLowerInvariant().Split(new[] { ',', '+' }, StringSplitOptions.RemoveEmptyEntries);
                _trainRoles = roles;
                UseMl = true;
                MlPartner = Array.IndexOf(roles, "partner") >= 0;
                MlVampires = Array.IndexOf(roles, "vampire") >= 0 || Array.IndexOf(roles, "vampires") >= 0;
                MlPlayer = Array.IndexOf(roles, "player") >= 0;
                MlBoss = Array.IndexOf(roles, "boss") >= 0;
                any = true;
            }
            string infer = Arg(args, "-afterhourInfer");
            if (infer != null)
            {
                _inferRoles = infer.ToLowerInvariant().Split(new[] { ',', '+' }, StringSplitOptions.RemoveEmptyEntries);
                UseMl = true;
                // evaluation (no -afterhourTrain): only the named roles become agents. Before 2026-12-24 every other role,
                // the bot player included, was wrapped in an ML agent too, which alone raised the player deaths.
                if (train == null) MlPartner = MlVampires = MlPlayer = MlBoss = false;
                if (Has(_inferRoles, AgentRole.Partner)) MlPartner = true;
                if (Has(_inferRoles, AgentRole.Vampire)) MlVampires = true;
                if (Has(_inferRoles, AgentRole.Player)) MlPlayer = true;
                if (Has(_inferRoles, AgentRole.Boss)) MlBoss = true;
                any = true;
            }
            if (train != null && _inferRoles == null) _inferRoles = new string[0];
            string waves = Arg(args, "-afterhourStartWaves");
            if (waves != null)
            {
                var parts = waves.Split('-');
                if (int.TryParse(parts[0], out int lo))
                {
                    int hi = lo;
                    if (parts.Length > 1) int.TryParse(parts[1], out hi);
                    StartWaveMin = Mathf.Max(1, Mathf.Min(lo, hi)); StartWaveMax = Mathf.Max(lo, hi, 1);
                    any = true;
                }
            }
            if (int.TryParse(Arg(args, "-afterhourEpisodeWaves"), out int ew) && ew > 0) { EpisodeWaves = ew; any = true; }
            if (int.TryParse(Arg(args, "-afterhourMaxVampireAgents"), out int mv) && mv > 0) { MaxVampireAgents = mv; any = true; }
            if (Array.IndexOf(args, "-afterhourLogEpisodes") >= 0) { LogEpisodes = true; any = true; }
            if (float.TryParse(Arg(args, "-afterhourInferShare"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float share)) { InferShare = Mathf.Clamp01(share); any = true; }
            if (int.TryParse(Arg(args, "-afterhourAttackSlots"), out int slots) && slots >= 0) { AttackSlotsOverride = slots; any = true; }
            if (int.TryParse(Arg(args, "-afterhourSlotOwnerOnly"), out int own) && own >= 0) { SlotOwnerOnlyOverride = own; any = true; }
            if (Array.IndexOf(args, "-afterhourOrders") >= 0) { BotOrders = true; any = true; }
            if (Array.IndexOf(args, "-afterhourDeterministic") >= 0) { Deterministic = true; any = true; }
            if (int.TryParse(Arg(args, "-afterhourSeed"), out int so)) { SeedOffset = so; any = true; }
            string demos = Arg(args, "-afterhourRecordDemos");
            if (!string.IsNullOrEmpty(demos)) { RecordDemosDir = demos; any = true; }
            string pol = Arg(args, "-afterhourPolicyDir");
            if (!string.IsNullOrEmpty(pol)) { PolicyDir = pol; any = true; }
            string teach = Arg(args, "-afterhourTeacherLog");
            if (!string.IsNullOrEmpty(teach)) { TeacherLogDir = teach; any = true; }
            if (float.TryParse(Arg(args, "-afterhourQuitAfter"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float qa) && qa > 0f) { QuitAfterSeconds = qa; any = true; }
            // evaluation without a trainer: run the simulation faster than real time (the trainer sets this itself)
            if (float.TryParse(Arg(args, "-afterhourTimeScale"), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float ts) && ts > 0f) { Time.timeScale = ts; any = true; }
            return any;
        }

        string[] _inferRoles;   // null = no command line: every role with a model plays it

        /// <summary>
        /// Applies <see cref="InferShare"/> for arena number <paramref name="index"/> of <paramref name="count"/>: arenas past the
        /// share play the inferred (not trained) roles scripted. Call after <see cref="ApplyCommandLine"/>, before install.
        /// </summary>
        public void ApplyInferShare(int index, int count)
        {
            if (_inferRoles == null || _inferRoles.Length == 0 || InferShare >= 1f || count <= 0) return;
            if (index < Mathf.RoundToInt(InferShare * count)) return;
            if (Has(_inferRoles, AgentRole.Partner) && !Has(_trainRoles, AgentRole.Partner)) MlPartner = false;
            if (Has(_inferRoles, AgentRole.Vampire) && !Has(_trainRoles, AgentRole.Vampire)) MlVampires = false;
            if (Has(_inferRoles, AgentRole.Player) && !Has(_trainRoles, AgentRole.Player)) MlPlayer = false;
            if (Has(_inferRoles, AgentRole.Boss) && !Has(_trainRoles, AgentRole.Boss)) MlBoss = false;
        }

        string[] _trainRoles = new string[0];

        /// <summary>May the trained model of this role play it? (Never for a role that is being trained.)</summary>
        public bool UseModelFor(AgentRole role) => _inferRoles == null || Has(_inferRoles, role);

        /// <summary>
        /// Is this role played by its network through <see cref="NeuralBrainSystem"/>, exactly as in the game? Every inferred role
        /// is, except while teacher samples are logged (that needs the ML-Agents agent with the scripted brain behind it).
        /// </summary>
        public bool PlaysNatively(AgentRole role) =>
            _inferRoles != null && Has(_inferRoles, role) && !Has(_trainRoles, role) && string.IsNullOrEmpty(TeacherLogDir)
            && (role == AgentRole.Vampire ? MlVampires : role == AgentRole.Partner && MlPartner);

        static bool Has(string[] roles, AgentRole r)
        {
            string n = r.ToString().ToLowerInvariant();
            return Array.IndexOf(roles, n) >= 0 || Array.IndexOf(roles, n + "s") >= 0;
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        /// <summary>Start wave of a new episode: random in the range, boss waves skipped (bossEvery &lt;= 0: none).</summary>
        public int PickStartWave(SimRandom rng, int bossEvery)
        {
            if (StartWaveMax <= 1) return 1;
            for (int tries = 0; tries < 8; tries++)
            {
                int w = rng.Range(StartWaveMin, StartWaveMax + 1);
                if (bossEvery <= 0 || w % bossEvery != 0) return w;
            }
            return StartWaveMin;
        }
    }
}

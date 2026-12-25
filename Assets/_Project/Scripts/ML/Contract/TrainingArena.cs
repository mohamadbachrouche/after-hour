using System;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Items;
using AfterHour.Player;

namespace AfterHour.ML
{
    /// <summary>
    /// One self-contained training world: builds its arena from the GameConfig asset, installs every
    /// feature, plays runs forever (bot player + BotRunDecider for the menus) and raises
    /// <see cref="EpisodeEnded"/> whenever a run ends (player death, win, wave goal, time limit) before it
    /// restarts. Define-free so tests and the editor can use it. Many instances sit side by side in the
    /// Training scene, each with its own seed, RNG, events and roster (nothing static).
    /// </summary>
    [RequireComponent(typeof(Arena))]
    [DefaultExecutionOrder(-90)]
    public sealed class TrainingArena : MonoBehaviour
    {
        public GameConfigAsset ConfigAsset;
        [Tooltip("0 = derive from the object name hash.")]
        public int Seed;
        public bool AutoStart = true;

        public Arena Arena { get; private set; }
        public TrainingConfig Config { get; private set; }
        public int Episodes { get; private set; }
        public EpisodeEndReason LastReason { get; private set; }
        public bool Started { get; private set; }

        /// <summary>Raised right before the next run starts. Agents end their episode here.</summary>
        public event Action<EpisodeEndReason> EpisodeEnded;

        public IRunDecider Decider = new BotRunDecider { ContinueEndlessAfterWin = false };
        const int SeedStride = 104729;   // a prime, so shifted seeds never meet the seeds of the other arenas
        RunFlow _flow;
        int _wavesThisEpisode;
        bool _ended;

        void Start() { if (AutoStart && !Started) Begin(); }

        /// <summary>Initialises the arena, installs all features and starts the first run.</summary>
        public void Begin()
        {
            if (Started) return;
            Started = true;
            Arena = GetComponent<Arena>();
            Config = GetComponent<TrainingConfig>();
            if (Config == null) Config = gameObject.AddComponent<TrainingConfig>();
            if (Application.isPlaying && !Application.isEditor && Config.ApplyCommandLine(Environment.GetCommandLineArgs()))   // training app switches
            {
                var all = FindArenaIndex(out int count);
                Config.ApplyInferShare(all, count);
            }
            var cfg = ConfigAsset != null ? ConfigAsset.Build() : GameConfig.Defaults();
            int seed = Seed != 0 ? Seed : Mathf.Abs(name.GetHashCode()) % 100000 + 1;
            Arena.Initialise(cfg, seed + Config.SeedOffset * SeedStride);
            if (Config.AttackSlotsOverride >= 0) Arena.Config.Enemies.attackSlots = Config.AttackSlotsOverride;   // balance tests
            if (Config.SlotOwnerOnlyOverride >= 0) Arena.Config.Enemies.slotOwnerOnly = Config.SlotOwnerOnlyOverride == 1;
            ArenaBootstrap.InstallAll(Arena);
            _flow = (RunFlow)Arena.Get<IRunFlow>();
            _flow.Store = new MemoryRunStore();
            Arena.Events.WaveCleared += OnWaveCleared;
            if (Config.LogEpisodes) Arena.Events.DamageDealt += OnDamage;
            bool mlPlayer = Config.UseMl && Config.MlPlayer;
            var pb = Arena.Get<IPlayerInfo>() as PlayerBody;
            if (pb != null && Config.BotPlayer && !mlPlayer && pb.Brain == null) pb.Brain = new BotPlayerBrain { GiveOrders = Config.BotOrders };
            StartRun();
        }

        void OnWaveCleared(int w) { _wavesThisEpisode++; }

        /// <summary>This arena's position among its sibling training arenas (scene order), for InferShare.</summary>
        int FindArenaIndex(out int count)
        {
            var parent = transform.parent;
            if (parent == null) { count = 1; return 0; }
            int idx = 0; count = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.GetComponent<TrainingArena>() == null) continue;
                if (c == transform) idx = count;
                count++;
            }
            return idx;
        }

        void StartRun()
        {
            _wavesThisEpisode = 0; _ended = false;
            _flow.StartNewRun();
            int wave = Config.PickStartWave(Arena.Rng, Arena.Config.Waves.bossEvery);
            _episodeStartWave = Mathf.Max(1, wave);
            if (wave > 1) _flow.JumpToWave(wave);   // later waves: the vampires actually reach the heroes
        }

        void FixedUpdate()
        {
            if (!Started || !Arena.AutoTick) return;
            Think();
        }

        void Update()
        {
            // demo recording / timed runs: quit cleanly (recorders close their files in OnDestroy)
            if (Config != null && Config.QuitAfterSeconds > 0f && Time.realtimeSinceStartup >= Config.QuitAfterSeconds) Application.Quit();
        }

        /// <summary>Manual step for tests: simulate one tick, then run the training logic.</summary>
        public void StepOnce(float dt)
        {
            Arena.Step(dt);
            Think();
        }

        /// <summary>Menus (bot decider), episode end detection and the automatic restart.</summary>
        public void Think()
        {
            if (!Started || _ended) return;
            if (Arena.Phase != RunPhase.Playing) Decider.Decide(Arena);
            else if (Config.LogEpisodes) SamplePartnerDistance();
            EpisodeEndReason why;
            if (Arena.Phase == RunPhase.GameOver) why = EpisodeEndReason.PlayerDied;
            else if (Arena.Phase == RunPhase.Win) why = EpisodeEndReason.Won;
            else if (_wavesThisEpisode >= Config.EpisodeWaves) why = EpisodeEndReason.WaveGoal;
            else if (Arena.SimTime >= Config.MaxEpisodeSeconds) why = EpisodeEndReason.TimeLimit;
            else return;
            EndEpisode(why);
        }

        /// <summary>Ends the current episode (raises the event) and starts a fresh run.</summary>
        public void EndEpisode(EpisodeEndReason why)
        {
            _ended = true;
            LastReason = why;
            Episodes++;
            if (Config.LogEpisodes) LogEpisode(why);
            EpisodeEnded?.Invoke(why);
            // pass through GameOver so every feature resets like after a real death (partner respawn etc.)
            if (Arena.Phase == RunPhase.Win) Arena.SetPhase(RunPhase.GameOver);
            else if (Arena.Phase != RunPhase.GameOver) _flow.GameOver();
            StartRun();
        }

        int _episodeStartWave = 1;
        double _distSum, _holdSum; int _distN, _holdN, _hits0, _partnerHits0;
        float _focusDmg, _focusOther, _holdSince = -1f;
        const float HoldGrace = 1f;   // seconds to walk back before the hold distance counts

        void SamplePartnerDistance()
        {
            var p = Arena.Get<IPlayerInfo>()?.Body;
            var ps = Arena.Roster.Of(EntityKind.Partner);
            if (p == null || ps.Count == 0 || !(ps[0] is HeroBody h) || !h.IsAlive) return;
            _distSum += Vector2.Distance(p.Position, h.Position); _distN++;
            // does the partner obey "hold"? distance to the ordered spot (after a short grace time, not while down)
            bool hold = Arena.Get<IPlayerInfo>().PartnerOrder == PartnerOrder.Hold && h is AfterHour.Partner.PartnerBody pb && !pb.IsDown;
            if (!hold) { _holdSince = -1f; return; }
            if (_holdSince < 0f) _holdSince = Arena.SimTime;
            if (Arena.SimTime - _holdSince < HoldGrace) return;
            _holdSum += Vector2.Distance(((AfterHour.Partner.PartnerBody)h).HoldPoint, h.Position); _holdN++;
        }

        /// <summary>Does the partner obey "focus"? Its damage on the focused enemy vs. on others while a focus target lives.</summary>
        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            if (hit.Source != DamageSource.Partner) return;
            var info = Arena.Get<IPlayerInfo>();
            if (info == null || info.PartnerOrder != PartnerOrder.Focus || info.FocusTarget == null) return;
            if (victim == info.FocusTarget) _focusDmg += applied; else _focusOther += applied;
        }

        /// <summary>One line per episode for evaluation runs (-afterhourLogEpisodes): grep "[AfterHour] Episode".</summary>
        void LogEpisode(EpisodeEndReason why)
        {
            var r = Arena.Run;
            var partner = Arena.Get<AfterHour.Partner.PartnerSpawner>();
            var slots = Arena.Get<AfterHour.Enemies.AttackSlots>();
            int hits = slots != null ? slots.PlayerHits - _hits0 : 0, fromPartner = slots != null ? slots.PlayerHitsFromPartnerSlots - _partnerHits0 : 0;
            Debug.Log($"[AfterHour] Episode arena={name} reason={why} startWave={_episodeStartWave} wave={r.Wave} " +
                      $"playerDmgTaken={r.DamageTaken} kills={r.Kills} partnerKills={(partner != null ? partner.Kills : 0)} simTime={Arena.SimTime:F1} " +
                      $"partnerDist={(_distN > 0 ? _distSum / _distN : 0):F0} playerHits={hits} hitsFromPartnerSlots={fromPartner} " +
                      $"holdDist={(_holdN > 0 ? _holdSum / _holdN : -1):F0} focusShare={(_focusDmg + _focusOther > 0f ? _focusDmg / (_focusDmg + _focusOther) : -1f):F2}");
            if (slots != null) { _hits0 = slots.PlayerHits; _partnerHits0 = slots.PlayerHitsFromPartnerSlots; }
            _distSum = _holdSum = 0; _distN = _holdN = 0; _focusDmg = _focusOther = 0f; _holdSince = -1f;
        }

        void OnDrawGizmosSelected() { DrawBounds(); }

        void OnDrawGizmos()
        {
            // cheap editor view of the arena and its bodies (training scenes have no real visuals)
            var arena = Arena != null ? Arena : GetComponent<Arena>();
            if (arena == null || !arena.IsInitialised) return;
            DrawBounds();
            foreach (var kind in new[] { EntityKind.Player, EntityKind.Partner, EntityKind.Vampire, EntityKind.Boss })
            {
                Gizmos.color = kind == EntityKind.Player ? Color.white : kind == EntityKind.Partner ? Color.cyan : kind == EntityKind.Boss ? Color.magenta : Color.red;
                var list = arena.Roster.Of(kind);
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null) Gizmos.DrawWireSphere(arena.ToWorld(list[i].Position), Mathf.Max(0.1f, list[i].Radius * arena.WorldScale));
            }
        }

        void DrawBounds()
        {
            var arena = GetComponent<Arena>();
            if (arena == null) return;
            var size = new Vector3(640f * arena.WorldScale, 0.05f, 360f * arena.WorldScale);
            Gizmos.color = Color.gray;
            Gizmos.DrawWireCube(transform.position + new Vector3(size.x * 0.5f, 0f, -size.z * 0.5f), size);
        }

        void OnDestroy()
        {
            if (Arena != null && Arena.Events != null) { Arena.Events.WaveCleared -= OnWaveCleared; Arena.Events.DamageDealt -= OnDamage; }
        }
    }
}

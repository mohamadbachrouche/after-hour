using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Partner
{
    /// <summary>
    /// Creates, resets and removes the AI partner of one arena and keeps its statistics (kills, damage).
    /// Enabled flag comes from the "Play solo" setting (PlayerPrefs "afterhour.partner") read once at
    /// install; SetEnabled changes it for the next run, ForceEnabled applies immediately (tests).
    /// Registered in the arena so the UI can find it with arena.Get&lt;PartnerSpawner&gt;().
    /// </summary>
    public sealed class PartnerSpawner : IArenaSystem
    {
        public const string PrefKey = "afterhour.partner";
        readonly Arena _arena;
        PartnerBody _partner;
        bool _enabled, _pending;

        public int Order => 50;
        public void SimTick(float dt) { }

        public PartnerSpawner(Arena arena)
        {
            _arena = arena;
            _enabled = _pending = PlayerPrefs.GetInt(PrefKey, _arena.Config.Partner.enabledByDefault ? 1 : 0) == 1;
            arena.Events.PhaseChanged += OnPhase;
            arena.Events.DamageDealt += OnDamage;
            arena.Events.EntityKilled += OnKilled;
            if (_enabled) CreatePartner();
        }

        public PartnerBody Partner => _partner != null && !_partner.Removed ? _partner : null;
        public bool IsDown => Partner != null && Partner.IsDown;
        public float RespawnIn => Partner != null ? Partner.RespawnIn : 0f;
        /// <summary>Is the partner active in the current run?</summary>
        public bool Enabled => _enabled;

        public int Kills { get; private set; }
        public float DamageDealt { get; private set; }

        /// <summary>Settings toggle "Play solo" (inverse): applies on the next run and is saved.</summary>
        public void SetEnabled(bool on)
        {
            _pending = on;
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
        }

        /// <summary>Applies the enabled state immediately (tests, training arenas).</summary>
        public bool ForceEnabled
        {
            get => _enabled;
            set { _enabled = _pending = value; Apply(); }
        }

        /// <summary>New run: apply the pending setting, reset stats, HP and position.</summary>
        public void ResetForRun()
        {
            _enabled = _pending;
            Kills = 0; DamageDealt = 0f;
            Apply();
        }

        void Apply()
        {
            if (!_enabled) { if (Partner != null) Partner.Remove(); _partner = null; return; }
            if (Partner == null) CreatePartner();
            else Partner.ResetForRun(_arena.Config.Arena.partnerSpawn);
        }

        void CreatePartner()
        {
            var go = new GameObject("Partner");
            go.transform.SetParent(_arena.transform, false);
            _partner = go.AddComponent<PartnerBody>();
            _partner.Brain = new ScriptedPartnerBrain(_arena);
            _partner.Init(_arena, _arena.Config.Arena.partnerSpawn);
            _arena.Roster.Add(_partner);
        }

        void OnPhase(RunPhase from, RunPhase to)
        {
            if (to == RunPhase.Playing && (from == RunPhase.Title || from == RunPhase.GameOver)) ResetForRun();
        }

        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            if (hit.Source == DamageSource.Partner) DamageDealt += applied;
        }

        void OnKilled(SimEntity victim, DamageInfo hit)
        {
            if (hit.Source == DamageSource.Partner && victim is HostileBody) Kills++;
        }

        /// <summary>Registers the spawner (and thereby the partner) in an arena.</summary>
        [ArenaInstaller(50)]
        public static void Install(Arena arena)
        {
            arena.Register(new PartnerSpawner(arena));
        }
    }
}

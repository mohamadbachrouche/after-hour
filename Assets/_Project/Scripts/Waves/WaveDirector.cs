using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Enemies;

namespace AfterHour.Waves
{
    /// <summary>
    /// Runs one wave: timer, spawn schedule (exit pick, 1 s telegraph, group spawn), wave events,
    /// elites/traits, and detects the end of a wave (timer over + no vampire alive for a moment).
    /// Also the arena's vampire factory. Ported from startWave/updateSpawning/updateFrame of the
    /// web game; max-alive, type unlocks, bands, elites, traits and events are the new spec rules.
    /// Boss waves have no timer: the boss feature calls IRunFlow.WaveCleared itself.
    /// </summary>
    public sealed class WaveDirector : IArenaSystem, IWaveInfo, IVampireFactory
    {
        readonly Arena _a;
        readonly List<string> _activeIds = new List<string>();
        List<WaveEventDef> _events = new List<WaveEventDef>();
        bool _running;
        float _endsAt = float.PositiveInfinity, _nextSpawnAt, _noneAliveSince = -1f;
        float _eventIntervalMul = 1f, _eventGroupBonus;

        public WaveDirector(Arena arena) { _a = arena; }

        GameConfig Cfg => _a.Config;
        WavesConfig W => _a.Config.Waves;
        public int Order => 20;

        // ------------------------------------------------------------------ IWaveInfo
        public int Wave => _a.Run.Wave;
        public bool Endless => _a.Run.Endless;
        public bool IsBossWave => W.IsBossWave(Wave);
        public float Duration => IsBossWave ? 0f : W.WaveDuration(Wave);
        public float TimeLeft => !_running || IsBossWave ? 0f : Mathf.Max(0f, _endsAt - _a.SimTime);
        public int MaxAlive => WaveMath.MaxAlive(W, Wave);
        public IReadOnlyList<string> ActiveEvents => _activeIds;
        public bool Blackout { get; private set; }
        public IReadOnlyList<string> ModifierKeys(int wave) => WaveMath.ModifierKeys(Cfg, wave);

        public void StartWave(int wave)
        {
            _a.Run.Wave = wave;
            _a.Scheduler.Cancel(SchedTag.Spawn);
            _running = true;
            _noneAliveSince = -1f;
            _events = WaveMath.ActiveEvents(W, wave);
            _activeIds.Clear();
            foreach (var e in _events) _activeIds.Add(e.id);
            Blackout = WaveMath.AnyBlackout(_events);
            _eventIntervalMul = WaveMath.EventIntervalMul(_events);
            _eventGroupBonus = WaveMath.EventGroupBonus(_events);
            _endsAt = IsBossWave ? float.PositiveInfinity : _a.SimTime + W.WaveDuration(wave);
            _nextSpawnAt = _a.SimTime + W.firstSpawnDelay;
        }

        // ------------------------------------------------------------------ IVampireFactory
        public int AliveCount
        {
            get
            {
                int n = 0; var list = _a.Roster.Of(EntityKind.Vampire);
                for (int i = 0; i < list.Count; i++) if (list[i] is HostileBody h && h.IsAlive) n++;
                return n;
            }
        }

        public HostileBody SpawnVampire(string typeId, Vector2 pos, VampireSpawnOptions opts)
        {
            var go = new GameObject("Vampire_" + typeId);
            go.transform.SetParent(_a.transform, false);
            var v = go.AddComponent<VampireBody>();
            v.Setup(typeId, opts);
            v.Init(_a, pos);
            _a.Roster.Add(v);
            if (opts.Elite) _a.Events.RaiseCue(Cue.EliteSpawn, pos);
            return v;
        }

        // ------------------------------------------------------------------ tick
        public void SimTick(float dt)
        {
            if (!_running || _a.Phase != RunPhase.Playing) return;
            float now = _a.SimTime;
            if (IsBossWave) return;   // the boss feature ends the wave
            float left = _endsAt - now;
            if (left > 0f) { UpdateSpawning(now, left); return; }
            if (AliveCount == 0)
            {
                if (_noneAliveSince < 0f) _noneAliveSince = now;
                if (now - _noneAliveSince >= W.endDelay)
                {
                    _running = false;
                    _a.Get<IRunFlow>()?.WaveCleared();
                }
            }
            else _noneAliveSince = -1f;
        }

        void UpdateSpawning(float now, float left)
        {
            if (now < _nextSpawnAt) return;
            float progress = WaveMath.Progress(left, W.WaveDuration(Wave));
            _nextSpawnAt = now + WaveMath.SpawnInterval(W, Wave, progress, _eventIntervalMul);
            if (AliveCount >= MaxAlive) return;
            int exit = PickExit();
            int n = WaveMath.GroupSize(W, Wave, progress, _eventGroupBonus);
            var spawn = Cfg.Arena.exits[exit];
            var sign = exit < Cfg.Arena.exitSigns.Length ? Cfg.Arena.exitSigns[exit] : spawn;
            _a.Events.RaiseAttackFx("exit_flash", spawn, sign);
            int wave = Wave;
            _a.Scheduler.After(W.telegraphTime, () =>
            {
                if (!_running || _a.Phase != RunPhase.Playing || Wave != wave || _a.SimTime >= _endsAt) return;
                for (int i = 0; i < n; i++) SpawnOne(spawn);
            }, SchedTag.Spawn);
        }

        int PickExit()
        {
            var exits = Cfg.Arena.exits;
            var player = _a.Get<IPlayerInfo>()?.Body;
            Vector2 pp = player != null ? player.Position : (_a.Roster.Player != null ? _a.Roster.Player.Position : new Vector2(320, 200));
            int i = _a.Rng.Weighted(WaveMath.ExitWeights(W, exits, pp));
            return i < 0 ? exits.Length - 1 : i;
        }

        void SpawnOne(Vector2 exit)
        {
            var roll = SpawnRoller.Roll(Cfg, Wave, _events, _a.Rng);
            var p = exit + new Vector2(_a.Rng.Range(-W.spawnJitterX, W.spawnJitterX), _a.Rng.Range(-W.spawnJitterY, W.spawnJitterY));
            SpawnVampire(roll.TypeId, p, roll.Opts);
        }

        // ------------------------------------------------------------------ installer
        [ArenaInstaller(20)]
        static void Install(Arena arena)
        {
            var d = new WaveDirector(arena);
            arena.Register<IWaveInfo>(d);
            arena.Register<IVampireFactory>(d);
            arena.Register<WaveDirector>(d);   // also adds it as a system (IArenaSystem)
        }
    }
}

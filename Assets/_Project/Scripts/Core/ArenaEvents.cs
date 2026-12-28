using System;
using UnityEngine;

namespace AfterHour.Core
{
    /// <summary>High-level state of a run. The simulation only advances in <see cref="Playing"/>.</summary>
    public enum RunPhase { Title, Playing, LevelUp, Intermission, Shop, Chest, Paused, GameOver, Win }

    /// <summary>Questions about phase changes that several features ask, so they all agree on the answer.</summary>
    public static class RunPhases
    {
        /// <summary>
        /// True when this change starts a run: a new one (to Playing from the title, game over or win screen) or a
        /// saved one (from the title straight into its intermission). Endless after the win continues the same run.
        /// </summary>
        public static bool StartsRun(RunPhase from, RunPhase to)
            => (to == RunPhase.Playing && (from == RunPhase.Title || from == RunPhase.GameOver || from == RunPhase.Win))
            || (to == RunPhase.Intermission && from == RunPhase.Title);

        /// <summary>True on the screens outside a run (title, game over, win).</summary>
        public static bool OutsideRun(RunPhase p) => p == RunPhase.Title || p == RunPhase.GameOver || p == RunPhase.Win;
    }

    /// <summary>Generic named sound / effect cue so audio and VFX stay decoupled from gameplay.</summary>
    public enum Cue
    {
        None, PistolShot, KatanaSlash, KatanaHit, PlayerHurt, PlayerDeath, Dash, Bats, Mist, Surf,
        Ult, Subwoofer, Hypnose, EnemyHit, EnemyDeath, EnemyAttack, BottleThrow, BottleShatter, TankStomp, Glowstick,
        PickupCoin, PickupXp, PickupHeal, LevelUp, WaveStart, WaveClear, ShopBuy, ShopReroll, ChestOpen,
        BossIntro, BossDisc, BossScratch, BossBass, BossCrowd, BossPhase, BossFlee, BossCoffin, BossDeath,
        PartnerShot, PartnerDown, PartnerRespawn, UiClick, UiHover, Error, EliteSpawn, ShieldBreak, Split, Drop,
        // appended for the Original presentation (presentation-only cues; append new values at the END only)
        WeaponSwitch, SecondLife, UltReady
    }

    /// <summary>
    /// Per-arena event hub. The simulation raises events; visuals, audio, UI, stats and ML reward
    /// shaping subscribe. Nothing that listens may change simulation state.
    /// Why per arena (not static): arenas running side by side must not hear each other.
    /// </summary>
    public sealed class ArenaEvents
    {
        public event Action<RunPhase, RunPhase> PhaseChanged;              // old, new
        public event Action<int> WaveStarted;                               // wave number (1-based)
        public event Action<int> WaveCleared;
        public event Action<SimEntity, DamageInfo, float> DamageDealt;     // victim, hit, applied
        public event Action<SimEntity, DamageInfo> EntityKilled;           // victim, killing hit
        public event Action<SimEntity> EntitySpawned;
        /// <summary>Raised right before a removed entity's GameObject is destroyed (art can recycle its visual).</summary>
        public event Action<SimEntity> EntityRemoved;
        public event Action<int> LevelUp;                                   // new level
        public event Action<int, int> CurrencyChanged;                      // delta, total
        public event Action<string> ItemBought;                             // item id
        public event Action<Cue, Vector2> CueRaised;                        // sound / vfx cue at a sim position
        public event Action<float, float> ShakeRequested;                   // intensity, duration
        public event Action<string> Message;                                // localization key of a toast / banner
        public event Action<int> BossPhaseChanged;
        public event Action<Vector2, float, float, bool, string> BlastStarted;   // centre, radius, duration, big, kind
        public event Action<string, Vector2, Vector2> AttackFx;             // fx id, from, to/dir (katana arcs, lasers, telegraphs)
        public event Action<PartnerOrder> PartnerOrderGiven;
        public event Action BeatTick;                                       // music beat (from the tempo clock)
        public event Action DropTick;                                       // music drop

        // ---- presentation-only events (added for the Original art layer; nothing in the simulation listens) ----
        /// <summary>Free-form floating text: localization key (or literal if not a key), amount for {0}, sim position, 0xRRGGBB colour, delay seconds.</summary>
        public event Action<string, int, Vector2, int, float> FloatTextRequested;
        /// <summary>A mark is about to be removed by the wave end: reason "collect" (flies to the player) or "lost" (fades). Pickup by walking raises nothing.</summary>
        public event Action<SimEntity, string> MarkRemoving;
        /// <summary>Pistol muzzle flash: muzzle sim position, aim angle (rad).</summary>
        public event Action<Vector2, float> MuzzleFlash;
        /// <summary>hitSpark of the original (wall hit, burn tick, shard hit): sim position, 0xRRGGBB colour.</summary>
        public event Action<Vector2, int> SparkRequested;
        /// <summary>Timed visual state: entity, id ("dash","bats","mist","unbreakable","hypnose"), seconds.</summary>
        public event Action<SimEntity, string, float> StateFx;

        public void RaisePhase(RunPhase from, RunPhase to) => PhaseChanged?.Invoke(from, to);
        public void RaiseWaveStarted(int w) => WaveStarted?.Invoke(w);
        public void RaiseWaveCleared(int w) => WaveCleared?.Invoke(w);
        public void RaiseDamage(SimEntity v, in DamageInfo h, float applied) => DamageDealt?.Invoke(v, h, applied);
        public void RaiseKilled(SimEntity v, in DamageInfo h) => EntityKilled?.Invoke(v, h);
        public void RaiseSpawned(SimEntity e) => EntitySpawned?.Invoke(e);
        public void RaiseRemoved(SimEntity e) => EntityRemoved?.Invoke(e);
        public void RaiseLevelUp(int lvl) => LevelUp?.Invoke(lvl);
        public void RaiseCurrency(int delta, int total) => CurrencyChanged?.Invoke(delta, total);
        public void RaiseItemBought(string id) => ItemBought?.Invoke(id);
        public void RaiseCue(Cue c, Vector2 at) => CueRaised?.Invoke(c, at);
        public void RaiseShake(float intensity, float duration) => ShakeRequested?.Invoke(intensity, duration);
        public void RaiseMessage(string key) => Message?.Invoke(key);
        public void RaiseBossPhase(int p) => BossPhaseChanged?.Invoke(p);
        public void RaiseBlast(Vector2 c, float r, float dur, bool big, string kind) => BlastStarted?.Invoke(c, r, dur, big, kind);
        public void RaiseAttackFx(string id, Vector2 a, Vector2 b) => AttackFx?.Invoke(id, a, b);
        public void RaisePartnerOrder(PartnerOrder o) => PartnerOrderGiven?.Invoke(o);
        public void RaiseBeat() => BeatTick?.Invoke();
        public void RaiseDrop() => DropTick?.Invoke();
        public void RaiseFloatText(string key, int amount, Vector2 at, int rgb, float delay = 0f) => FloatTextRequested?.Invoke(key, amount, at, rgb, delay);
        public void RaiseMarkRemoving(SimEntity mark, string reason) => MarkRemoving?.Invoke(mark, reason);
        public void RaiseMuzzleFlash(Vector2 at, float angle) => MuzzleFlash?.Invoke(at, angle);
        public void RaiseSpark(Vector2 at, int rgb) => SparkRequested?.Invoke(at, rgb);
        public void RaiseStateFx(SimEntity e, string id, float seconds) => StateFx?.Invoke(e, id, seconds);
    }
}

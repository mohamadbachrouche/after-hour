using System.Collections.Generic;
using UnityEngine;
using AfterHour.Boss;
using AfterHour.Core;

namespace AfterHour.Items
{
    /// <summary>A chest card: which slot ("q" / "space") gets which new ability.</summary>
    public struct ChestOffer { public string Slot; public string AbilityId; }

    /// <summary>
    /// The run phase machine (port of startRun / startWave / endWave / enterIntermission / gameOver /
    /// continueRun, shop, level-up and chest of the web game). Sets the arena phase, owns the shop and
    /// level-up services, persists the run through an <see cref="IRunStore"/> and exposes read-only
    /// state for the UI. Also an arena system: while in the intermission it watches the chest.
    /// </summary>
    public sealed class RunFlow : IRunFlow, IArenaSystem
    {
        readonly Arena _a;
        readonly ShopService _shop;
        readonly LevelUpService _level;
        readonly List<ChestOffer> _chestOffers = new List<ChestOffer>();
        ChestPickup _chest;

        /// <summary>Run tempo preset (BPM) applied by <see cref="StartNewRun"/>.</summary>
        public float Bpm = 140f;
        /// <summary>Difficulty "Original Tempo" (Bpm is then the tempo of the track that starts the run). Applied by <see cref="StartNewRun"/>.</summary>
        public bool OriginalTempo;
        /// <summary>Save target. Default PlayerPrefs in interactive play (see ItemsInstaller), memory otherwise.</summary>
        public IRunStore Store;

        public int Order => 100;

        // ---- read-only state for the UI / bots
        public IReadOnlyList<ShopOffer> ShopOffers => _shop.Offers;
        public IReadOnlyList<LevelOffer> LevelOffers => _level.Offers;
        public IReadOnlyList<ChestOffer> ChestOffers => _chestOffers;
        public int ShopRerollCost => _shop.RerollCost(_a.Run);
        public int LevelRerollCost => _level.RerollCost;
        public bool HasChest => _chest != null && !_chest.Removed;
        /// <summary>HP restored by the regeneration at the start of the last intermission.</summary>
        public int LastHealed { get; private set; }
        /// <summary>Wave number that was cleared last (also the wave of the win screen).</summary>
        public int LastWaveCleared { get; private set; }
        /// <summary>Marks collected (+) or lost (-) from the floor at the last wave end.</summary>
        public int LastLyingDelta { get; private set; }
        public int LastInterest { get; private set; }
        public int BestWave => Store?.BestWave ?? 0;
        public bool HasSavedRun => Store != null && Store.HasRun;
        public ShopService Shop => _shop;
        public LevelUpService LevelUp => _level;

        public RunFlow(Arena arena, ShopService shop, LevelUpService level, IRunStore store)
        {
            _a = arena; _shop = shop; _level = level; Store = store;
        }

        RunState Run => _a.Run;
        GameConfig Cfg => _a.Config;
        IPlayerInfo Player => _a.Get<IPlayerInfo>();

        // ------------------------------------------------------------------ start / continue
        public void StartNewRun()
        {
            Store?.ClearRun();
            ResetWorld();
            _a.ResetRun();
            Run.BpmPreset = Mathf.RoundToInt(Bpm);
            Run.OriginalTempo = OriginalTempo;
            _a.Tempo = Arena.TempoForBpm(Bpm);
            _a.Get<IHeroSpawner>()?.ResetHeroes(true);
            StartWave(1);
        }

        /// <summary>Tempo choice stored in the saved run, so the shell can start the music in it. With Original Tempo the BPM is only
        /// the one of the last track: the shell picks a new track and passes its tempo in <see cref="Bpm"/>. False if there is no usable save.</summary>
        public bool PeekSavedTempo(out int bpm, out bool originalTempo)
        {
            bpm = 0; originalTempo = false;
            string json = Store != null && Store.HasRun ? Store.LoadRun() : null;
            if (string.IsNullOrEmpty(json)) return false;
            var saved = new RunState();
            JsonUtility.FromJsonOverwrite(json, saved);
            if (saved.Wave <= 0) return false;
            bpm = saved.BpmPreset; originalTempo = IsOriginalTempo(saved);
            return true;
        }

        /// <summary>Saves of older versions lack the Original Tempo flag; a tempo that is no fixed difficulty can only come from that mode.</summary>
        static bool IsOriginalTempo(RunState saved) =>
            saved.OriginalTempo || System.Array.IndexOf(AfterHour.Audio.AudioLibrary.TrackBpms, saved.BpmPreset) < 0;

        /// <summary>Loads the saved run (if any) and enters its intermission. False if there is none.</summary>
        public bool ContinueSavedRun()
        {
            if (Store == null || !Store.HasRun) return false;
            string json = Store.LoadRun();
            if (string.IsNullOrEmpty(json)) return false;
            ResetWorld();
            _a.ResetRun();
            JsonUtility.FromJsonOverwrite(json, Run);
            if (Run.Wave <= 0) { _a.ResetRun(); return false; }
            Run.Bind(Cfg, _a.Events);
            Run.OriginalTempo = IsOriginalTempo(Run);
            if (Run.OriginalTempo) Run.BpmPreset = Mathf.RoundToInt(Bpm);   // a new track was picked for this session
            _a.Tempo = Arena.TempoForBpm(Run.BpmPreset);
            _a.Get<IHeroSpawner>()?.ResetHeroes(true);
            RestoreBodies();
            EnterIntermission(false);
            return true;
        }

        /// <summary>Puts HP, weapon, lying marks and the boss' place in his story back from the save (loadRun).</summary>
        void RestoreBodies()
        {
            var player = Player; var body = player?.Body;
            if (body != null)
            {
                body.MaxHp = Run.Stats.maxHp;
                body.Hp = Run.SavedHp > 0f ? Mathf.Min(body.MaxHp, Run.SavedHp) : body.MaxHp;
            }
            if (player != null && Run.SavedKatana != player.UsingKatana) player.SwitchWeapon(true);
            var pickups = _a.Get<IPickupFactory>();
            if (pickups != null) foreach (var p in Run.SavedMarks) pickups.DropMark(p);
            _a.Get<BossDirector>()?.RestoreAfterWave(Run.Wave);
        }

        void ResetWorld()
        {
            _chest = null;
            _a.Roster.Clear(true);
            _a.Scheduler.Clear();
        }

        // ------------------------------------------------------------------ waves
        public void StartWave(int n)
        {
            RemoveChest();
            Run.Wave = n;
            Player?.ResetForWave();
            _a.SetPhase(RunPhase.Playing);
            _a.Get<IWaveInfo>()?.StartWave(n);
            _a.Events.RaiseCue(Cue.WaveStart, Vector2.zero);
            _a.Events.RaiseWaveStarted(n);
        }

        /// <summary>
        /// Jumps the running game to wave n with a build roughly matching that wave (n upgrade picks, level n,
        /// full HP), clears the floor and starts the wave. Used by autoplay (-afterhourStartWave) and by
        /// training episodes that start at later waves.
        /// </summary>
        public void JumpToWave(int n)
        {
            if (n <= 1) return;
            var run = Run;
            string[] ups = { "u_dmg", "u_atk", "u_hp", "u_pdmg", "u_armor", "u_range", "u_crit" };
            for (int i = 0; i < n; i++) run.Picks.Add(new UpgradePick(ups[i % ups.Length], Mathf.Min(4, n / 10)));
            run.Level = n; run.Recalc();
            RestartAtWave(n);
        }

        /// <summary>
        /// Jumps to wave n with the build as it is (test mode, port of jumpToWave): the floor is cleared, a boss fight
        /// ends without reward, HP is full. Ignored outside a run.
        /// </summary>
        public void RestartAtWave(int n)
        {
            if (RunPhases.OutsideRun(_a.Phase)) return;
            n = Mathf.Max(1, n);
            if (n > Cfg.Waves.totalWaves) Run.Endless = true;
            var combat = _a.Get<ICombat>();
            foreach (var e in new List<SimEntity>(_a.Roster.Of(EntityKind.Vampire))) if (e is HostileBody h && !h.Dying) combat?.Kill(h, false);
            foreach (var kind in new[] { EntityKind.Projectile, EntityKind.Hazard, EntityKind.Pickup })
                foreach (var e in new List<SimEntity>(_a.Roster.Of(kind))) if (!e.Removed) e.Remove();
            _a.Scheduler.Cancel(SchedTag.Wave);
            _a.Scheduler.Cancel(SchedTag.Spawn);
            _a.Get<BossDirector>()?.AbortFight();
            var body = Player?.Body;
            if (body != null) { body.MaxHp = Run.Stats.maxHp; body.Hp = body.MaxHp; }
            StartWave(n);
        }

        /// <summary>Test mode on/off (setTest): 10x damage, free shop, equal rarities; an open intermission gets new offers.</summary>
        public void SetTestMode(bool on)
        {
            if (_a.TestMode == on) return;
            _a.TestMode = _shop.TestMode = _level.TestMode = on;
            if (_a.Phase == RunPhase.Intermission || _a.Phase == RunPhase.Shop) _shop.Roll(Run);
        }

        /// <summary>
        /// Changes picks / items directly (test shop) and applies the HP rule of recalcStats. Between waves the change is
        /// saved; during a wave it is not, because a save always means "this wave is done".
        /// </summary>
        public void EditBuild(System.Action<RunState> edit)
        {
            int oldMax = Run.Stats.maxHp;
            edit(Run);
            Run.Recalc();
            SyncBodyHp(oldMax);
            if (_a.Phase == RunPhase.Intermission) Save();
        }

        /// <summary>Wave over (timer ran out or boss defeated): port of endWave.</summary>
        public void WaveCleared()
        {
            if (_a.Phase != RunPhase.Playing) return;
            int wave = Run.Wave;
            LastWaveCleared = wave;
            // Afterhour-Ticket: a free grey upgrade
            if (Run.Stats.afterhour && Cfg.Economy.upgrades.Length > 0)
            {
                var up = Cfg.Economy.upgrades[_a.Rng.Range(0, Cfg.Economy.upgrades.Length)];
                int old = Run.Stats.maxHp;
                Run.Picks.Add(new UpgradePick(up.id, 0));
                Run.Recalc();
                SyncBodyHp(old);
                if (Player?.Body != null) _a.Events.RaiseFloatText("ticket:" + up.id, 0, Player.Body.Position + new Vector2(0f, -44f), 0xff6ad5, 1.3f);   // presentation only (L2591)
            }
            var pickups = _a.Get<IPickupFactory>();
            pickups?.ClearHazards();
            // remaining vampires die without rewards
            var combat = _a.Get<ICombat>();
            var list = _a.Roster.Of(EntityKind.Vampire);
            var tmp = new List<SimEntity>(list);
            foreach (var e in tmp) if (e is HostileBody h && !h.Dying) combat?.Kill(h, false);
            _a.Scheduler.Cancel(SchedTag.Wave);
            _a.Events.RaiseWaveCleared(wave);
            // marks on the floor
            LastLyingDelta = pickups != null
                ? pickups.EndOfWaveMarks(Run.Stats.autoCollect, Run.Stats.goldFlask, Cfg.Economy.lyingLossFraction) : 0;
            // interest on saved marks
            LastInterest = 0;
            if (Run.Stats.interest > 0 && Run.Marks > 0)
            {
                int z = Mathf.FloorToInt(Run.Marks * Run.Stats.interest + 0.0001f);
                if (z > 0)
                {
                    Run.AddMarks(z); LastInterest = z;
                    var ib = Player?.Body;
                    if (ib != null) _a.Events.RaiseFloatText("float.interest", z, ib.Position + new Vector2(0f, -36f), 0x5aa0ff, 0.7f);   // presentation only
                }
            }
            if (wave == Cfg.Waves.totalWaves && !Run.Endless)
            {
                Store?.ClearRun();
                Store?.SaveBest(wave);
                _a.SetPhase(RunPhase.Win);
                _a.Events.RaiseCue(Cue.WaveClear, Vector2.zero);
                return;
            }
            _a.Events.RaiseCue(Cue.WaveClear, Vector2.zero);
            EnterIntermission(true);
        }

        public void BossDefeatedFinal() => WaveCleared();

        void EnterIntermission(bool fresh)
        {
            _a.SetPhase(RunPhase.Intermission);
            LastHealed = 0;
            var body = Player?.Body;
            if (fresh && body != null)
            {
                float before = body.Hp;
                body.Heal(SimMath.Round(Run.Stats.regen));
                LastHealed = Mathf.RoundToInt(body.Hp - before);
                if (LastHealed > 0)
                {
                    _a.Events.RaiseCue(Cue.PickupHeal, body.Position);
                    _a.Events.RaiseFloatText("float.regen", LastHealed, body.Position + new Vector2(0f, -30f), 0x28e66e, 0.4f);   // presentation only
                }
            }
            _shop.NewVisit(Run);
            if (fresh && Cfg.Waves.IsBossWave(Run.Wave)) SpawnChest();
            Save();
            if (Run.PendingLevels > 0) OpenLevelUp();
        }

        public void ContinueToNextWave()
        {
            if (_a.Phase != RunPhase.Intermission) return;
            StartWave(Run.Wave + 1);
        }

        // ------------------------------------------------------------------ shop
        public void OpenShop()
        {
            if (_a.Phase != RunPhase.Intermission) return;
            if (_shop.Offers.Count == 0) _shop.NewVisit(Run);
            _a.SetPhase(RunPhase.Shop);
        }

        public void CloseShop()
        {
            if (_a.Phase != RunPhase.Shop) return;
            _a.SetPhase(RunPhase.Intermission);
        }

        public bool Buy(int slot)
        {
            if (_a.Phase != RunPhase.Shop) return false;
            int oldMax = Run.Stats.maxHp;
            var r = _shop.Buy(Run, slot);
            if (r != PurchaseResult.Ok)
            {
                if (r == PurchaseResult.Poor) _a.Events.RaiseCue(Cue.Error, Vector2.zero);
                return false;
            }
            SyncBodyHp(oldMax);
            _a.Events.RaiseCue(Cue.ShopBuy, Vector2.zero);
            _a.Events.RaiseItemBought(_shop.Offers[slot].ItemId);
            Save();
            return true;
        }

        public bool RerollShop()
        {
            if (_a.Phase != RunPhase.Shop) return false;
            if (_shop.Reroll(Run) != PurchaseResult.Ok) { _a.Events.RaiseCue(Cue.Error, Vector2.zero); return false; }
            _a.Events.RaiseCue(Cue.ShopReroll, Vector2.zero);
            return true;
        }

        // ------------------------------------------------------------------ level-up
        void OpenLevelUp()
        {
            _a.SetPhase(RunPhase.LevelUp);
            _level.Open(Run);
        }

        public void PickLevelUp(int index)
        {
            if (_a.Phase != RunPhase.LevelUp) return;
            int oldMax = Run.Stats.maxHp;
            if (!_level.Pick(Run, index)) return;
            SyncBodyHp(oldMax);
            _a.Events.RaiseCue(Cue.ShopBuy, Vector2.zero);
            Save();
            if (Run.PendingLevels > 0) _level.Open(Run);
            else _a.SetPhase(RunPhase.Intermission);
        }

        public bool RerollLevelUp()
        {
            if (_a.Phase != RunPhase.LevelUp) return false;
            if (!_level.Reroll(Run)) { _a.Events.RaiseCue(Cue.Error, Vector2.zero); return false; }
            _a.Events.RaiseCue(Cue.ShopReroll, Vector2.zero);
            return true;
        }

        // ------------------------------------------------------------------ chest
        void SpawnChest()
        {
            RemoveChest();
            _chest = (_a.Get<IPickupFactory>() as PickupFactory)?.SpawnChest(Cfg.Arena.chestPos);
            _a.Events.RaiseFloatText("float.chest", 0, new Vector2(Cfg.Arena.chestPos.x, 190f), 0xffd628);   // presentation only (TRUHE)
        }

        void RemoveChest()
        {
            if (_chest != null) _chest.Remove();
            _chest = null;
        }

        /// <summary>Opens the chest immediately (bots cannot walk to it). No-op without chest.</summary>
        public void OpenChestNow()
        {
            if (_a.Phase == RunPhase.Intermission && HasChest) OpenChest();
        }

        void OpenChest()
        {
            RemoveChest();
            _chestOffers.Clear();
            AddChestOffer("q", Cfg.Abilities.qIds, Run.AbilityQ);
            AddChestOffer("space", Cfg.Abilities.spaceIds, Run.AbilitySpace);
            _a.Events.RaiseCue(Cue.ChestOpen, Cfg.Arena.chestPos);
            _a.SetPhase(RunPhase.Chest);
        }

        void AddChestOffer(string slot, string[] ids, string current)
        {
            var pool = new List<string>();
            foreach (var id in ids) if (id != current) pool.Add(id);
            if (pool.Count == 0) return;
            _chestOffers.Add(new ChestOffer { Slot = slot, AbilityId = pool[_a.Rng.Range(0, pool.Count)] });
        }

        /// <summary>index into <see cref="ChestOffers"/>; -1 keeps the current abilities.</summary>
        public void PickChest(int index)
        {
            if (_a.Phase != RunPhase.Chest) return;
            if (index >= 0 && index < _chestOffers.Count)
            {
                var o = _chestOffers[index];
                if (o.Slot == "q") Run.AbilityQ = o.AbilityId; else Run.AbilitySpace = o.AbilityId;
                _a.Get<IPlayerInfo>()?.ResetAbilityCooldown(o.Slot);
                if (Player?.Body != null) _a.Events.RaiseFloatText("ability." + o.AbilityId, 0, Player.Body.Position + new Vector2(0f, -30f), 0xffd628);   // presentation only (L4212)
                _a.Events.RaiseCue(Cue.LevelUp, Vector2.zero);
            }
            _chestOffers.Clear();
            _a.SetPhase(RunPhase.Intermission);
            Save();
        }

        // ------------------------------------------------------------------ pause / end
        public void TogglePause()
        {
            if (_a.Phase == RunPhase.Playing) _a.SetPhase(RunPhase.Paused);
            else if (_a.Phase == RunPhase.Paused) _a.SetPhase(RunPhase.Playing);
        }

        public void GameOver()
        {
            if (_a.Phase == RunPhase.GameOver || _a.Phase == RunPhase.Win || _a.Phase == RunPhase.Title) return;
            Store?.ClearRun();
            Store?.SaveBest(Mathf.Max(0, Run.Wave - 1));
            _a.SetPhase(RunPhase.GameOver);
        }

        public void ContinueEndless()
        {
            if (_a.Phase != RunPhase.Win) return;
            Run.Endless = true;
            _a.Events.RaiseMessage("endless");
            _a.Events.RaiseCue(Cue.WaveClear, Vector2.zero);
            EnterIntermission(true);
        }

        // ------------------------------------------------------------------ tick
        public void SimTick(float dt)
        {
            if (_a.Phase != RunPhase.Intermission || !HasChest) return;
            var body = Player?.Body;
            if (body == null) return;
            if (Vector2.Distance(body.Position + new Vector2(0f, 12f), Cfg.Arena.chestPos) < Cfg.Arena.chestRadius) OpenChest();   // original L4015 measures from the hero's feet (y + 12)
        }

        // ------------------------------------------------------------------ helpers
        void Save()
        {
            if (Store == null) return;
            var player = Player;
            Run.SavedHp = player?.Body != null ? player.Body.Hp : 0f;
            Run.SavedKatana = player != null && player.UsingKatana;
            Run.SavedMarks.Clear();
            foreach (var e in _a.Roster.Of(EntityKind.Pickup)) if (e is MarkPickup && !e.Removed) Run.SavedMarks.Add(e.Position);
            Store.SaveRun(JsonUtility.ToJson(Run));
        }

        /// <summary>Port of recalcStats' HP rule: gaining max HP heals that amount; HP is capped to the new max.</summary>
        void SyncBodyHp(int oldMax)
        {
            var body = Player?.Body;
            if (body == null) return;
            int max = Run.Stats.maxHp;
            body.MaxHp = max;
            if (max > oldMax) body.Heal(max - oldMax);
            body.Hp = Mathf.Min(body.Hp, max);
        }
    }
}

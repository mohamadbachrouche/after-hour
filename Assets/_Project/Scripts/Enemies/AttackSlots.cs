using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Enemies
{
    /// <summary>
    /// Attack slots, per hero: every melee vampire belongs to the hero it is closest to; around the player only the
    /// <c>attackSlots</c> closest may attack at the same time, around each partner <c>partnerAttackSlots</c>. The others
    /// wait (around the player on a ring, <see cref="ScriptedVampireBrain"/>) and deal no contact damage
    /// (<see cref="VampireBody"/>). Fixes "surrounded by eight vampires = dead in a second" in the late waves
    /// without making the waves emptier. Throwers (ranged) are not limited. A vampire that holds a slot keeps it
    /// while it stays within <c>slotHysteresis</c> px of a closer rival, so slots do not flicker.
    /// Arena-scoped system, deterministic (roster order breaks ties). <c>attackSlots</c> 0 = off (everyone attacks).
    /// </summary>
    public sealed class AttackSlots : IArenaSystem
    {
        readonly Arena _a;
        readonly List<VampireBody> _melee = new List<VampireBody>();
        readonly List<float> _key = new List<float>();

        public int Order => 15;   // before the wave director; bodies read the result on their next tick

        public AttackSlots(Arena arena) { _a = arena; }

        /// <summary>How many vampires hold a slot right now (tests, debugging).</summary>
        public int Holders { get; private set; }
        /// <summary>Contact hits on the player, and how many of them came from vampires holding a partner's slot (balance probes).</summary>
        public int PlayerHits, PlayerHitsFromPartnerSlots;

        readonly List<HeroBody> _heroes = new List<HeroBody>();
        readonly List<int> _owner = new List<int>();

        public void SimTick(float dt)
        {
            var c = _a.Config.Enemies;
            var list = _a.Roster.Of(EntityKind.Vampire);
            _heroes.Clear();
            var player = _a.Get<IPlayerInfo>()?.Body;
            if (player != null) _heroes.Add(player);
            var partners = _a.Roster.Of(EntityKind.Partner);
            for (int i = 0; i < partners.Count; i++) if (partners[i] is HeroBody h && h.IsAlive) _heroes.Add(h);
            _melee.Clear(); _key.Clear(); _owner.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is VampireBody v)) continue;
                bool limited = c.attackSlots > 0 && _heroes.Count > 0 && v.Def != null && !v.Def.ranged && v.IsAlive && !v.Spawning;
                if (!limited) { v.HasAttackSlot = true; v.SlotOwner = -1; continue; }
                int owner = 0; float best = float.MaxValue;
                for (int h = 0; h < _heroes.Count; h++)
                {
                    float dh = Vector2.Distance(v.Position, h == 0 && player != null ? player.ChasePoint : _heroes[h].Position);
                    if (dh < best) { best = dh; owner = h; }
                }
                if (v.HasAttackSlot) best -= c.slotHysteresis;   // holders keep their slot unless clearly overtaken
                _melee.Add(v); _key.Add(best); _owner.Add(owner);
            }
            int n = _melee.Count;
            for (int i = 0; i < n; i++) { _melee[i].HasAttackSlot = false; _melee[i].SlotOwner = -1; }
            int holders = 0;
            for (int h = 0; h < _heroes.Count; h++)
            {
                int slots = h == 0 && player != null ? c.attackSlots : c.partnerAttackSlots;
                // pick this hero's `slots` smallest keys (stable: the earlier roster entry wins a tie)
                for (int s2 = 0; s2 < slots; s2++)
                {
                    int bestI = -1;
                    for (int i = 0; i < n; i++)
                        if (_owner[i] == h && !_melee[i].HasAttackSlot && (bestI < 0 || _key[i] < _key[bestI])) bestI = i;
                    if (bestI < 0) break;
                    _melee[bestI].HasAttackSlot = true; _melee[bestI].SlotOwner = h; holders++;
                }
            }
            Holders = holders;
        }

        [ArenaInstaller(21)]
        static void Install(Arena arena) => arena.Register(new AttackSlots(arena));
    }
}

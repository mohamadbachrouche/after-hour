using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;

namespace AfterHour.Enemies
{
    /// <summary>
    /// Attack slots: only the <c>attackSlots</c> melee vampires closest to the player may attack at the same time;
    /// the others wait on a ring around the player (<see cref="ScriptedVampireBrain"/>) and deal no contact damage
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

        public void SimTick(float dt)
        {
            var c = _a.Config.Enemies;
            var list = _a.Roster.Of(EntityKind.Vampire);
            var hero = _a.Get<IPlayerInfo>()?.Body;
            _melee.Clear(); _key.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is VampireBody v)) continue;
                bool limited = c.attackSlots > 0 && hero != null && v.Def != null && !v.Def.ranged && v.IsAlive && !v.Spawning;
                if (!limited) { v.HasAttackSlot = true; continue; }
                float d = Vector2.Distance(v.Position, hero.ChasePoint);
                if (v.HasAttackSlot) d -= c.slotHysteresis;   // holders keep their slot unless clearly overtaken
                _melee.Add(v); _key.Add(d);
            }
            // pick the attackSlots smallest keys (stable: the earlier roster entry wins a tie)
            int n = _melee.Count, slots = Mathf.Min(c.attackSlots, n);
            for (int i = 0; i < n; i++) _melee[i].HasAttackSlot = false;
            for (int s = 0; s < slots; s++)
            {
                int best = -1;
                for (int i = 0; i < n; i++)
                    if (!_melee[i].HasAttackSlot && (best < 0 || _key[i] < _key[best])) best = i;
                _melee[best].HasAttackSlot = true;
            }
            Holders = slots;
        }

        [ArenaInstaller(21)]
        static void Install(Arena arena) => arena.Register(new AttackSlots(arena));
    }
}

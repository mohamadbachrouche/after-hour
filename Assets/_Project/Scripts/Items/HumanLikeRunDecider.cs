using System.Collections.Generic;
using UnityEngine;
using AfterHour.Core;
using AfterHour.Player;

namespace AfterHour.Items
{
    /// <summary>
    /// The menu half of the human-like test player (<see cref="HumanLikePlayerBrain"/>): walks to marks and chest between the
    /// waves, buys every item it likes and can pay, rerolls, and picks level-up cards and abilities. At the start of every run
    /// it draws a new person: a skill and a taste (pistols, katana or both), so that many runs stand for many players.
    /// </summary>
    public sealed class HumanLikeRunDecider : IRunDecider
    {
        const float MaxStroll = 15f;            // seconds to pick up marks and reach the chest before giving up
        const float GoodItem = 9f;              // value from which an item is worth buying at once
        const float FillerItem = 5f;            // value that is enough when plenty of marks are left

        /// <summary>Skill of the average player and its spread; every run draws one person from it.</summary>
        public float SkillMean = 0.5f, SkillSpread = 0.2f;
        /// <summary>0..1, set to play every run with the same skill; below 0 = draw one per run.</summary>
        public float FixedSkill = -1f;

        /// <summary>Skill of the person playing the current run.</summary>
        public float Skill { get; private set; } = 0.5f;
        /// <summary>0 = pistols only .. 1 = katana only; steers what this person buys.</summary>
        public float KatanaTaste { get; private set; } = 0.5f;

        readonly Arena _arena; readonly HumanLikePlayerBrain _brain; readonly SimRandom _rng;
        float _strollUntil = -1f;

        HumanLikeRunDecider(Arena arena, HumanLikePlayerBrain brain, int seed)
        {
            _arena = arena; _brain = brain; _rng = new SimRandom(seed);
            arena.Events.WaveStarted += wave => { if (wave == 1) NewPerson(); _strollUntil = -1f; };
        }

        /// <summary>Lets the human-like player play this arena: brain on the body, decider for the menus.</summary>
        public static HumanLikeRunDecider Attach(Arena arena, int seed)
        {
            var brain = new HumanLikePlayerBrain(seed + 1);
            if (arena.Get<IPlayerInfo>() is PlayerBody body) body.Brain = brain;
            return new HumanLikeRunDecider(arena, brain, seed + 2);
        }

        public void NewPerson()
        {
            float g = Mathf.Sqrt(-2f * Mathf.Log(1f - _rng.Value)) * Mathf.Cos(2f * Mathf.PI * _rng.Value);
            Skill = FixedSkill >= 0f ? FixedSkill : Mathf.Clamp(SkillMean + SkillSpread * g, 0.05f, 0.95f);
            KatanaTaste = _rng.Value;
            _brain.Skill = Skill;
        }

        public void Decide(Arena arena)
        {
            var flow = arena.Get<RunFlow>();
            if (flow == null) return;
            switch (arena.Phase)
            {
                case RunPhase.LevelUp: PickLevel(flow); break;
                case RunPhase.Chest: PickChest(flow); break;
                case RunPhase.Intermission:
                    if (Strolling(flow)) break;                 // the brain walks; the arena keeps ticking meanwhile
                    if (flow.HasChest) { flow.OpenChestNow(); break; }
                    Shop(flow);
                    flow.ContinueToNextWave();
                    break;
            }
        }

        bool Strolling(RunFlow flow)
        {
            if (_strollUntil < 0f) _strollUntil = _arena.SimTime + MaxStroll;
            bool somethingLeft = flow.HasChest || (_arena.Get<IPickupFactory>()?.LyingMarks ?? 0) > 0;
            return somethingLeft && _arena.SimTime < _strollUntil;
        }

        // ------------------------------------------------------------------ menus
        void PickLevel(RunFlow flow)
        {
            var offers = flow.LevelOffers;
            int best = 0; float bestValue = float.MinValue;
            for (int i = 0; i < offers.Count; i++)
            {
                var up = _arena.Config.Economy.Upgrade(offers[i].Id);
                float v = Judge(up != null ? StatValue(up.stat, offers[i].Value) : 0f);
                if (v > bestValue) { bestValue = v; best = i; }
            }
            flow.PickLevelUp(best);
        }

        void PickChest(RunFlow flow)
        {
            var offers = flow.ChestOffers;
            int best = -1; float bestValue = 0.5f;              // a new toy has to look better than the known one
            for (int i = 0; i < offers.Count; i++)
            {
                string mine = offers[i].Slot == "q" ? _arena.Run.AbilityQ : _arena.Run.AbilitySpace;
                float gain = AbilityValue(offers[i].AbilityId) - AbilityValue(mine) + 2.5f * (_rng.Value - 0.3f);   // curiosity
                if (gain > bestValue) { bestValue = gain; best = i; }
            }
            flow.PickChest(best);
        }

        static float AbilityValue(string id)
        {
            switch (id)
            {
                case "ult": return 3f;
                case "subwoofer": return 3.5f;
                case "hypnose": return 2.5f;
                case "dash": return 2.5f;
                case "bats": return 3f;
                case "surf": return 2.5f;
                default: return 2f;
            }
        }

        void Shop(RunFlow flow)
        {
            flow.OpenShop();
            for (int guard = 0; guard < 20; guard++)
            {
                if (BuyBest(flow)) continue;
                int cost = flow.ShopRerollCost;
                bool rich = _arena.Run.Marks >= cost + 30;
                if (!(cost == 0 || rich) || !flow.RerollShop()) break;
            }
            flow.CloseShop();
        }

        /// <summary>Buys the item with the best value for its price among those worth buying. False if there is none.</summary>
        bool BuyBest(RunFlow flow)
        {
            var offers = flow.ShopOffers; int marks = _arena.Run.Marks;
            int best = -1; float bestRate = 0f;
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i].Sold || offers[i].Price > marks) continue;
                float value = Judge(ItemValue(_arena.Config.Economy.Item(offers[i].ItemId)));
                float needed = marks > 3 * offers[i].Price ? FillerItem : GoodItem;
                float rate = value / Mathf.Sqrt(Mathf.Max(1, offers[i].Price));
                if (value >= needed && rate > bestRate) { bestRate = rate; best = i; }
            }
            return best >= 0 && flow.Buy(best);
        }

        /// <summary>Beginners misjudge an offer more than experts.</summary>
        float Judge(float value) => value * (1f + (_rng.Value - 0.5f) * Mathf.Lerp(1.4f, 0.3f, Skill));

        // ------------------------------------------------------------------ what is it worth? (about 10 = one good level-up card)
        float ItemValue(ItemDef item)
        {
            float v = 0f;
            foreach (var s in item.stats) v += StatValue(s.stat, s.value);
            foreach (var e in item.effects) v += EffectValue(e.flag);
            return v;
        }

        /// <summary>Stat points in the eyes of a player: how much stronger or tougher does it make this build?</summary>
        float StatValue(string stat, float amount)
        {
            var s = _arena.Run.Stats; var t = _arena.Config.Tuning;
            float pistols = 1f - KatanaTaste;
            switch (stat)
            {
                case "dmgPct": return amount * 1f / s.dmgMul;
                case "atkSpeed": return amount * 1f / s.fireRate;
                case "rangedDmg": return amount * 100f / (t.pistolDamage + s.pistolDmg) * Mathf.Lerp(0.2f, 0.8f, pistols);
                case "meleeDmg": return amount * 100f / (t.katanaDamage + s.katanaDmg) * Mathf.Lerp(0.1f, 0.7f, KatanaTaste);
                case "crit": return amount * 1.2f;
                case "critDmg": return amount * s.crit;
                case "maxHp": return amount * 70f / s.maxHp;
                case "armor": return amount * 100f / (t.armourHalfAt + Mathf.Max(0f, s.armor)) * 0.8f;
                case "regen": return amount * 0.9f / (1f + s.regen / 30f);
                case "lifesteal": return amount * 3f;
                case "dodge": return amount * 1f;
                case "speed": return amount * 1f;
                case "range": return amount * 0.3f;
                case "luck": return amount * 0.25f;
                case "interest": return _arena.Run.Wave < 20 ? amount * 0.5f : 0f;
                case "magnet": return amount * 0.06f;
                case "bossDmg": return amount * 0.15f;
                case "ultDmg": case "ultRadius": case "ultGain": return amount * 0.12f;
                case "dashCdPct": return amount * -0.25f;
                case "dashDist": return amount * 0.1f;
                case "elemPct": return amount * 0.08f;
                case "knock": return amount * 0.05f;
                default: return 0f;
            }
        }

        /// <summary>Special effects by how good they sound and look to a player.</summary>
        float EffectValue(string flag)
        {
            float pistols = 1f - KatanaTaste;
            switch (flag)
            {
                case "fan": return 35f * pistols + 8f;
                case "doubleShot": return 45f * pistols + 8f;
                case "pierce": case "hail": return 28f * pistols + 5f;
                case "ricochet": return 14f * pistols + 3f;
                case "waveAttack": case "bladeStorm": return 35f * KatanaTaste + 3f;
                case "backSlash": case "whirl": return 16f * KatanaTaste + 3f;
                case "secondLife": case "unbreakable": case "awareness": return 35f;
                case "laser": case "dropBass": case "disco": return 28f;
                case "chain": case "burn": case "bloodMoon": return 16f;
                case "danceKing": case "ultCost": case "afterhour": case "dashCharges": return 15f;
                case "shards": case "poppers": case "strobe": case "shadow": case "fog": case "ultEcho": case "bassDash": case "standArmor": return 10f;
                case "dashCut": case "discount": case "autoCollect": case "markBonus": return 7f;
                default: return 4f;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.Items;

namespace AfterHour.Player
{
    /// <summary>
    /// Test player that plays the whole game like a person: both weapons, every Q and Space ability, partner orders,
    /// dodging bottles, discs and bass rings, collecting marks. It has a person's limits: it reacts late, its aim lags and
    /// wobbles, it watches only a few enemies at once and moves in the eight WASD directions. <see cref="Skill"/> sets how
    /// strong these limits are (0 = beginner, 1 = expert). It only uses what the screen shows.
    /// Why: balance measured with the simple <see cref="BotPlayerBrain"/> says little about real players.
    /// The limits are estimates, not measured on our players (docs: tools/headless/README.md).
    /// </summary>
    public sealed class HumanLikePlayerBrain : IPlayerBrain, IRunResettable
    {
        const float SwapInterval = 1.5f;       // people do not change weapons all the time
        const float ContactGap = 14f;          // vampire radius + player radius
        static readonly float[] LookAhead = { 0.15f, 0.35f, 0.6f };

        /// <summary>0 = beginner .. 1 = expert. Set per run by <see cref="HumanLikeRunDecider"/>.</summary>
        public float Skill = 0.5f;

        readonly SimRandom _rng;
        readonly Dictionary<SimEntity, float> _firstSeen = new Dictionary<SimEntity, float>();
        readonly List<SimEntity> _gone = new List<SimEntity>();
        readonly List<HostileBody> _watched = new List<HostileBody>();
        Vector2 _move, _aim, _aimWobble;
        float _nextThink, _nextSwap, _nextPress, _nextOrder, _lapseUntil, _nextLapse;
        bool _hasAim, _focusGiven;
        HostileBody _target;

        /// <param name="seed">Own random numbers, so the player's mistakes do not change the dice of the arena.</param>
        public HumanLikePlayerBrain(int seed) { _rng = new SimRandom(seed); }

        /// <summary>Seconds until something new on the screen is noticed.</summary>
        float Reaction => Mathf.Lerp(0.34f, 0.18f, Skill);
        /// <summary>Seconds until the walking direction is thought over again.</summary>
        float ThinkInterval => Mathf.Lerp(0.34f, 0.12f, Skill) * _rng.Range(0.7f, 1.3f);

        public void ResetForRun()
        {
            _firstSeen.Clear();
            _nextThink = _nextSwap = _nextPress = _nextOrder = _lapseUntil = _nextLapse = 0f;
            _hasAim = _focusGiven = false;
            _target = null;
            _move = _aimWobble = Vector2.zero;
        }

        public PlayerCommand Decide(HeroBody body, float dt)
        {
            var arena = body.Arena;
            var cmd = new PlayerCommand { AimPoint = body.Position + body.Facing * 50f };
            if (arena == null) return cmd;
            if (arena.Phase == RunPhase.Intermission) { cmd.Move = WalkBetweenWaves(arena, body); return cmd; }
            if (arena.Phase != RunPhase.Playing) return cmd;

            float now = arena.SimTime;
            var info = (IPlayerInfo)body;
            Watch(arena, body, now);
            bool awake = !Distracted(now);
            if (awake && now >= _nextThink)
            {
                _nextThink = now + ThinkInterval;
                _target = ChooseTarget(arena, body, info);
                _move = ChooseMove(arena, body, info, now);
            }
            if (_target != null && !_target.IsAlive) _target = null;

            cmd.Move = _move;
            Aim(arena, body, info, dt);
            cmd.AimPoint = _hasAim ? _aim : cmd.AimPoint;
            if (_target != null)
            {
                float reach = info.UsingKatana ? KatanaReach(arena) + 6f : PistolReach(arena) * 1.1f;
                cmd.Fire = Vector2.Distance(body.Position, _target.Position) <= reach;
                cmd.AltFire = info.UsingKatana && arena.Run.Stats.waveAttack;
            }
            Weapon(arena, body, info, now, ref cmd);
            Order(arena, body, info, now, ref cmd);
            if (awake) Abilities(arena, body, info, now, ref cmd);
            return cmd;
        }

        /// <summary>
        /// Nobody watches everything all the time: now and then the eyes are on the health bar, an item or another enemy. For
        /// that moment the player keeps walking (or stands still) and neither dodges nor presses an ability.
        /// </summary>
        bool Distracted(float now)
        {
            if (now < _lapseUntil) return true;
            if (_nextLapse <= 0f) { _nextLapse = now + _rng.Range(0.3f, 1.7f) * Mathf.Lerp(4f, 18f, Skill); return false; }
            if (now < _nextLapse) return false;
            _lapseUntil = now + _rng.Range(0.6f, 1.4f) * Mathf.Lerp(1f, 0.45f, Skill);
            _nextLapse = 0f;
            if (_rng.Chance(0.4f)) _move = Vector2.zero;
            return true;
        }

        // ------------------------------------------------------------------ seeing
        /// <summary>Remembers when each enemy and projectile appeared and picks the few enemies the player keeps an eye on.</summary>
        void Watch(Arena arena, HeroBody body, float now)
        {
            _gone.Clear();
            foreach (var e in _firstSeen.Keys) if (e == null || e.Removed) _gone.Add(e);
            foreach (var e in _gone) _firstSeen.Remove(e);
            Notice(arena.Roster.Of(EntityKind.Vampire), now);
            Notice(arena.Roster.Of(EntityKind.Boss), now);
            Notice(arena.Roster.Of(EntityKind.Projectile), now);
            Notice(arena.Roster.Of(EntityKind.Hazard), now);

            _watched.Clear();
            AddSeen(arena.Roster.Of(EntityKind.Vampire), now);
            AddSeen(arena.Roster.Of(EntityKind.Boss), now);
            var p = body.Position;
            _watched.Sort((a, b) => (a.Position - p).sqrMagnitude.CompareTo((b.Position - p).sqrMagnitude));
            int attention = 4 + Mathf.RoundToInt(6f * Skill);
            if (_watched.Count > attention) _watched.RemoveRange(attention, _watched.Count - attention);
        }

        void Notice(IReadOnlyList<SimEntity> list, float now)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                bool dangerous = e.Team == Team.Vampires || e.Kind == EntityKind.Hazard;
                if (dangerous && !e.Removed && !_firstSeen.ContainsKey(e)) _firstSeen[e] = now;
            }
        }

        bool Seen(SimEntity e, float now) => _firstSeen.TryGetValue(e, out float t) && now - t >= Reaction;

        void AddSeen(IReadOnlyList<SimEntity> list, float now)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] is HostileBody h && h.Targetable && Seen(h, now)) _watched.Add(h);
        }

        // ------------------------------------------------------------------ walking
        Vector2 ChooseMove(Arena arena, HeroBody body, IPlayerInfo info, float now)
        {
            float speed = arena.Config.Tuning.playerSpeed * arena.Run.Stats.speed;
            var mark = NearestMark(arena, body.Position, 150f);
            var best = Vector2.zero; float bestCost = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                var dir = i == 8 ? Vector2.zero : SimMath.FromAngle(i * Mathf.PI / 4f);
                float cost = MoveCost(arena, body, info, dir * speed, mark, now);
                if (Vector2.Dot(dir, _move) < 0.7f) cost += 0.1f;                        // people keep walking the way they walk
                cost += Gauss() * Mathf.Lerp(0.45f, 0.07f, Skill);                        // and misjudge the best way
                if (cost < bestCost) { bestCost = cost; best = dir; }
            }
            return best;
        }

        float MoveCost(Arena arena, HeroBody body, IPlayerInfo info, Vector2 velocity, SimEntity mark, float now)
        {
            float cost = 0f;
            foreach (float t in LookAhead)
            {
                var p = arena.Geometry.ResolveCircle(body.Position + velocity * t, body.Radius);
                foreach (var h in _watched)
                {
                    var to = p - h.Position; float dist = to.magnitude;
                    var then = h.Position + (dist > 1f ? to / dist * Mathf.Min(h.Velocity.magnitude * t, dist) : Vector2.zero);   // it will follow
                    float gap = Mathf.Max(0f, Vector2.Distance(p, then) - ContactGap - (h.Radius - 8f));
                    float fear = h.IsBoss ? 1.6f : 1f;
                    cost += fear * (Mathf.Exp(-gap / 10f) + 0.2f * Mathf.Exp(-gap / 45f));
                }
            }
            cost += ThreatCost(arena, body, velocity, now);

            var later = arena.Geometry.ResolveCircle(body.Position + velocity * 0.6f, body.Radius);
            var wanted = body.Position + velocity * 0.6f;
            cost += Mathf.Min(0.6f, (wanted - later).magnitude / 60f);                                  // running into a wall
            cost += CornerCost(arena, later);
            if (_target != null)
            {
                float keep = info.UsingKatana ? KatanaReach(arena) * 0.75f : PistolReach(arena) * 0.7f;
                float off = Vector2.Distance(later, _target.Position) - keep;
                cost += off > 0f ? off / 110f : info.UsingKatana ? 0f : -off / 260f;
            }
            if (mark != null)
            {
                float gain = Vector2.Distance(body.Position, mark.Position) - Vector2.Distance(later, mark.Position);
                cost -= gain / 130f;
            }
            return cost;
        }

        static float CornerCost(Arena arena, Vector2 p)
        {
            var b = arena.Geometry.Bounds;
            float dx = Mathf.Min(p.x - b.xMin, b.xMax - p.x), dy = Mathf.Min(p.y - b.yMin, b.yMax - p.y);
            return 0.5f * Mathf.Clamp01(1f - dx / 90f) + 0.5f * Mathf.Clamp01(1f - dy / 80f);
        }

        /// <summary>Bottles about to land, flying discs, puddles and the line of the boss' dash.</summary>
        float ThreatCost(Arena arena, HeroBody body, Vector2 velocity, float now)
        {
            float cost = 0f;
            var shots = arena.Roster.Of(EntityKind.Projectile);
            for (int i = 0; i < shots.Count; i++)
            {
                var s = shots[i];
                if (s.Team != Team.Vampires || s.Removed || !Seen(s, now)) continue;
                if (s is BottleProjectile bottle)
                {
                    var d = body.Position + velocity * bottle.TimeLeft - bottle.Target;
                    float miss = new Vector2(d.x, d.y * 1.5f).magnitude;
                    cost += 2.5f * Mathf.Clamp01((arena.Config.Enemies.bottleHitRadius + 12f - miss) / 12f);
                }
                else
                {
                    foreach (float t in LookAhead)
                    {
                        float miss = Vector2.Distance(body.Position + velocity * t, s.Position + s.Velocity * t);
                        cost += 1.5f * Mathf.Clamp01((s.Radius + 16f - miss) / 14f);
                    }
                }
            }
            var ground = arena.Roster.Of(EntityKind.Hazard);
            for (int i = 0; i < ground.Count; i++)
            {
                if (!(ground[i] is ToxicPuddle puddle) || puddle.Removed || !Seen(puddle, now)) continue;
                var e = arena.Config.Enemies;
                var d = body.Position + velocity * 0.2f - puddle.Position;
                if (Mathf.Abs(d.x) < e.toxicRx + 3f && Mathf.Abs(d.y) < e.toxicRy + 3f) cost += 1f;
            }
            var bosses = arena.Roster.Of(EntityKind.Boss);
            for (int i = 0; i < bosses.Count; i++)
            {
                if (!(bosses[i] is BossBody b) || !b.Live || !(b.Busy || b.Dashing) || b.DashDir.sqrMagnitude < 0.5f) continue;
                var rel = body.Position + velocity * 0.35f - b.Position;
                float along = Vector2.Dot(rel, b.DashDir);
                if (along <= 0f) continue;
                cost += 2f * Mathf.Clamp01((40f - (rel - b.DashDir * along).magnitude) / 30f);
            }
            return cost;
        }

        /// <summary>Between waves: pick up the marks on the floor, then walk to the chest.</summary>
        static Vector2 WalkBetweenWaves(Arena arena, HeroBody body)
        {
            var mark = NearestMark(arena, body.Position, float.MaxValue);
            var flow = arena.Get<RunFlow>();
            Vector2 goal;
            if (mark != null) goal = mark.Position;
            else if (flow != null && flow.HasChest) goal = arena.Config.Arena.chestPos - new Vector2(0f, 12f);
            else return Vector2.zero;
            return WalkTo(arena, body, goal);
        }

        /// <summary>One of the eight directions towards a goal, around obstacles.</summary>
        static Vector2 WalkTo(Arena arena, HeroBody body, Vector2 goal)
        {
            var want = (goal - body.Position).normalized;
            var best = Vector2.zero; float bestScore = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var dir = SimMath.FromAngle(i * Mathf.PI / 4f);
                float score = Vector2.Dot(dir, want);
                if (!arena.Geometry.IsFree(body.Position + dir * 10f, body.Radius)) score -= 1.2f;
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            return best;
        }

        static SimEntity NearestMark(Arena arena, Vector2 p, float maxDist) =>
            arena.Roster.Closest(EntityKind.Pickup, p, maxDist, e => e is MarkPickup);

        // ------------------------------------------------------------------ aiming
        static float PistolReach(Arena a) => a.Config.Tuning.pistolRange * a.Run.Stats.pistolRange;
        static float KatanaReach(Arena a) => a.Config.Tuning.katanaRadius * a.Run.Stats.katanaRange + a.Config.Tuning.katanaReachBonus;

        HostileBody ChooseTarget(Arena arena, HeroBody body, IPlayerInfo info)
        {
            HostileBody best = null; float bestCost = float.MaxValue;
            float reach = info.UsingKatana ? KatanaReach(arena) : PistolReach(arena);
            foreach (var h in _watched)
            {
                float dist = Vector2.Distance(body.Position, h.Position);
                float cost = dist;
                if (dist > reach) cost += 60f;
                if (h is VampireBody v && (v.Def.ranged || v.Elite)) cost -= 25f;                       // throwers and elites first
                if (h.IsBoss) cost -= 30f;
                if (h == _target) cost -= 20f;                                                          // finish what you started
                if (!info.UsingKatana && !arena.Geometry.HasLineOfSight(body.Position, h.Position)) cost += 120f;
                if (cost < bestCost) { bestCost = cost; best = h; }
            }
            return best;
        }

        /// <summary>The mouse follows the target with a delay, leads it a bit and trembles.</summary>
        void Aim(Arena arena, HeroBody body, IPlayerInfo info, float dt)
        {
            if (_target == null) return;
            float dist = Vector2.Distance(body.Position, _target.Position);
            float lead = info.UsingKatana ? 0f : dist / arena.Config.Tuning.bulletSpeed * Skill;
            var goal = _target.Position + _target.Velocity * lead;
            float wobble = Mathf.Lerp(13f, 4f, Skill) * (0.5f + dist / 160f);
            float keep = Mathf.Exp(-dt / 0.25f);
            float fresh = Mathf.Sqrt(1f - keep * keep) * wobble;
            _aimWobble = _aimWobble * keep + new Vector2(Gauss(), Gauss()) * fresh;
            if (!_hasAim) { _aim = goal; _hasAim = true; }
            _aim += (goal - _aim) * (1f - Mathf.Exp(-dt / Mathf.Lerp(0.16f, 0.07f, Skill)));
            _aim += _aimWobble * Mathf.Min(1f, dt / 0.05f) * 0.5f;
        }

        // ------------------------------------------------------------------ weapon, orders, abilities
        void Weapon(Arena arena, HeroBody body, IPlayerInfo info, float now, ref PlayerCommand cmd)
        {
            if (now < _nextSwap) return;
            _nextSwap = now + SwapInterval;
            var t = arena.Config.Tuning; var s = arena.Run.Stats;
            int close = Count(body.Position, KatanaReach(arena) + 14f);
            float pistols = PistolPower(t, s);
            float katana = KatanaPower(t, s) * Mathf.Min(close, 4);
            if (body.Hp < body.MaxHp * 0.35f) katana *= 0.6f;                                           // hurt: keep the distance
            bool wantKatana = katana > pistols * (info.UsingKatana ? 0.9f : 1.25f);
            if (wantKatana != info.UsingKatana) cmd.SwapWeapon = true;
        }

        /// <summary>Damage per second against one enemy; fans and double shots rarely hit with every bullet.</summary>
        public static float PistolPower(TuningConfig t, PlayerStats s)
        {
            float bullets = (1f + 0.5f * s.fan) * (s.doubleShot ? 1.8f : 1f) * (s.hail ? 1.3f : 1f) * (s.pierce > 0f ? 1.4f : 1f) * (s.ricochet > 0f ? 1.15f : 1f);
            return (t.pistolDamage + s.pistolDmg) * bullets * s.fireRate / t.pistolCooldown;
        }

        /// <summary>Damage per second of the katana against one enemy.</summary>
        public static float KatanaPower(TuningConfig t, PlayerStats s)
        {
            float extra = (s.whirl ? 1.2f : 1f) * (s.backSlash ? 1.15f : 1f) * (s.bladeStorm ? 1.6f : 1f) + (s.waveAttack ? 0.6f : 0f);
            return (t.katanaDamage + s.katanaDmg) * extra * s.katanaRate / t.katanaCooldown;
        }

        /// <summary>"Focus" on a boss or an elite, otherwise "follow".</summary>
        void Order(Arena arena, HeroBody body, IPlayerInfo info, float now, ref PlayerCommand cmd)
        {
            if (now < _nextOrder || Skill < 0.3f) return;                                               // beginners forget the orders
            bool worth = _target != null && (_target.IsBoss || _target is VampireBody v && v.Elite);
            if (worth && info.FocusTarget != _target && Vector2.Distance(_aim, _target.Position) < 30f)
            {
                cmd.Order = PartnerOrder.Focus; _focusGiven = true; _nextOrder = now + 4f;
            }
            else if (!worth && _focusGiven && info.FocusTarget == null)
            {
                cmd.Order = PartnerOrder.Follow; _focusGiven = false; _nextOrder = now + 4f;
            }
        }

        void Abilities(Arena arena, HeroBody body, IPlayerInfo info, float now, ref PlayerCommand cmd)
        {
            if (RingAboutToHit(arena, body, now) && info.SpaceCooldown01 <= 0f && Shielding(arena.Run.AbilitySpace)) { cmd.Space = true; return; }
            if (now < _nextPress) return;
            _nextPress = now + Mathf.Lerp(0.3f, 0.12f, Skill);                                           // fingers and attention
            float hp = body.Hp / Mathf.Max(1f, body.MaxHp);
            if (info.QCooldown01 <= 0f && WantsQ(arena, body, hp)) cmd.Q = true;
            if (info.SpaceCooldown01 <= 0f && WantsSpace(arena, body, hp, now)) UseSpace(arena, body, ref cmd);
        }

        static bool Shielding(string ability) => ability == "dash" || ability == "bats" || ability == "surf";

        bool WantsQ(Arena arena, HeroBody body, float hp)
        {
            var t = arena.Config.Tuning; var s = arena.Run.Stats; var c = arena.Config.Abilities;
            bool hurt = hp < 0.4f;
            switch (arena.Run.AbilityQ)
            {
                case "ult":
                    int inBlast = Count(body.Position, t.ultRadius * s.ultRadius * 0.85f);
                    return BossWithin(body.Position, t.ultRadius * s.ultRadius * 0.8f) || inBlast >= (hurt ? 2 : 5);
                case "subwoofer":
                    return BossWithin(body.Position, c.subwooferRadius) || Count(body.Position, c.subwooferRadius * s.ultRadius) >= 2;
                default:
                    return Count(body.Position, c.hypnoseRadius * s.ultRadius) >= (hurt ? 1 : 3);
            }
        }

        /// <summary>Movement abilities are mostly the way out: an enemy or a projectile is about to hit.</summary>
        bool WantsSpace(Arena arena, HeroBody body, float hp, float now)
        {
            float contact = ContactGap + Mathf.Lerp(3f, 9f, Skill);
            foreach (var h in _watched)
                if (Vector2.Distance(h.Position, body.Position) < contact + h.Radius - 8f) return true;
            if (ThreatCost(arena, body, _move * arena.Config.Tuning.playerSpeed, now) > 1.5f) return true;
            return arena.Run.AbilitySpace != "dash" && Count(body.Position, 45f) >= (hp < 0.5f ? 2 : 3);
        }

        void UseSpace(Arena arena, HeroBody body, ref PlayerCommand cmd)
        {
            cmd.Space = true;
            var way = EscapeDirection(arena, body.Position);
            string id = arena.Run.AbilitySpace;
            if (id == "dash" || id == "bats") cmd.Move = way;
            else cmd.AimPoint = body.Position + way * 120f;                                             // mist and crowdsurf go to the mouse
        }

        /// <summary>The direction with the most room 70 px away.</summary>
        Vector2 EscapeDirection(Arena arena, Vector2 p)
        {
            var best = Vector2.right; float bestScore = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var dir = SimMath.FromAngle(i * Mathf.PI / 4f);
                var at = arena.Geometry.ResolveCircle(p + dir * 70f, arena.Config.Tuning.playerRadius);
                float room = 120f;
                foreach (var h in _watched) room = Mathf.Min(room, Vector2.Distance(at, h.Position));
                float score = room + 0.6f * Vector2.Distance(at, p) - 40f * CornerCost(arena, at) + Gauss() * 25f * (1f - Skill);
                if (score > bestScore) { bestScore = score; best = dir; }
            }
            return best;
        }

        /// <summary>The bass ring cannot be walked around; people jump through it with an ability that makes them untouchable.</summary>
        bool RingAboutToHit(Arena arena, HeroBody body, float now)
        {
            var list = arena.Roster.Of(EntityKind.Hazard);
            var c = arena.Config.Boss;
            float speed = c.bassRingRadius / c.bassRingTime;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is BassRing ring) || ring.Removed || !Seen(ring, now)) continue;
                float gap = SimMath.EllipseDist(body.Position + new Vector2(0f, 14f), ring.Position, arena.Config.Tuning.blastEllipseY) - ring.CurrentRadius;
                float eta = (gap - c.bassRingWidth) / speed;
                if (eta < 0.06f && gap > -c.bassRingWidth) return _rng.Chance(Mathf.Lerp(0.15f, 0.6f, Skill));   // per tick: the timing is not perfect
            }
            return false;
        }

        // ------------------------------------------------------------------ helpers
        int Count(Vector2 p, float radius)
        {
            int n = 0;
            foreach (var h in _watched) if (Vector2.Distance(h.Position, p) <= radius) n++;
            return n;
        }

        bool BossWithin(Vector2 p, float radius)
        {
            foreach (var h in _watched) if (h.IsBoss && Vector2.Distance(h.Position, p) <= radius) return true;
            return false;
        }

        float Gauss() => Mathf.Sqrt(-2f * Mathf.Log(1f - _rng.Value)) * Mathf.Cos(2f * Mathf.PI * _rng.Value);
    }
}

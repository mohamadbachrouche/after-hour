using UnityEngine;
using AfterHour.Core;
using AfterHour.Waves;

namespace AfterHour.Enemies
{
    /// <summary>
    /// The vampire ("raver"): executes the command of its <see cref="IVampireBrain"/> with the game
    /// rules (speed factors, knockback, hypnosis, fog, burn, wall sliding, separation, contact damage)
    /// and owns elite/trait behaviour (armoured, fast, shielded, regenerating, splitter, bloodlink).
    /// Ported from spawnEnemy/updateEnemies/touchEnemy/turnToDust of the web game. The art layer reads
    /// VisualKey/VisualColor/VisualScale; nothing here depends on visuals.
    /// </summary>
    public sealed class VampireBody : HostileBody, IRewardScaled
    {
        const float MinBackOff = 0.4f;      // outward share of the direction that counts as backing off (scripted: 0.6, zigzagging glowstick raver 0.41)

        public override EntityKind Kind => EntityKind.Vampire;
        public string TypeId { get; private set; } = "raver";
        public bool Elite { get; private set; }
        /// <summary>May this vampire hurt the heroes right now (see <see cref="AttackSlots"/>)? Always true when slots are off.</summary>
        public bool HasAttackSlot = true;
        /// <summary>Whose slot it holds: 0 = player, 1.. = partners, -1 = not limited (slots off, thrower).</summary>
        public int SlotOwner = -1;
        /// <summary>Trait id or "" (see <see cref="TraitIds"/>).</summary>
        public string Trait { get; private set; } = "";
        public EnemyDef Def { get; private set; }
        public IVampireBrain Brain;
        public int ShieldHits { get; private set; }
        public float RewardMul { get; private set; } = 1f;
        public float DmgMul { get; private set; } = 1f;

        float _scale = 1f, _speedMul = 1f, _bandSpeed = 1f, _spawnT, _removeAt, _nextThrow;
        TraitDef _trait;
        bool _blockedX, _blockedY;

        public override string VisualKey => "vampire." + TypeId;
        public override Color VisualColor => Def != null ? Def.color : Color.white;
        public override float VisualScale => (Def != null ? Def.visualScale : 1f) * _scale;
        public override bool KnockImmune => Def != null && Def.knock;
        public override float ContactDamage => Def != null ? Def.damage * DmgMul : 0f;
        public override int RewardXp => Def != null ? Def.xp : 0;
        public override int RewardMarks => Def != null ? Def.marks : 0;
        public override float RewardUlt => Def != null ? Def.ult : 0f;
        /// <summary>Seconds into the spawn fade (0..spawnFadeIn), for the art layer's alpha.</summary>
        public float SpawnProgress => Arena == null ? 1f : Mathf.Clamp01(_spawnT / Mathf.Max(0.01f, Arena.Config.Enemies.spawnFadeIn));

        /// <summary>
        /// May this vampire throw a bottle now? Thrower type, cooldown over, player visible and within throwRange.
        /// The rule lives in the body so that every brain (scripted or neural) obeys it: it used to sit in the scripted
        /// brain only, and the trained vampires threw 4-5x too often.
        /// </summary>
        public bool CanThrow
        {
            get
            {
                if (Def == null || !Def.ranged || Spawning || !IsAlive || Arena.SimTime <= _nextThrow) return false;
                var hero = Arena.Get<IPlayerInfo>()?.Body;
                return hero != null && !hero.Hidden && Vector2.Distance(hero.ChasePoint, Position) < Arena.Config.Enemies.throwRange;
            }
        }

        /// <summary>Walking speed right now in px/s (type, band, traits, slows, tempo).</summary>
        public float MoveSpeed
        {
            get
            {
                if (Def == null) return 0f;
                var player = Arena.Get<IPlayerInfo>();
                float f = (player != null ? player.EnemySpeedMul : 1f) * (FogUntil > Arena.SimTime ? Arena.Config.Tuning.fogSlowMul : 1f) * Arena.Tempo;
                float speed = Def.speed * f * _bandSpeed * _speedMul;
                return Trait == TraitIds.Fast ? speed * _trait.value : speed;
            }
        }

        /// <summary>Damage this vampire itself landed on the heroes (contact and its bottles, before armour); reward of the neural vampires.</summary>
        public float HeroDamage { get; internal set; }

        /// <summary>Bottles thrown so far (tests, evaluation).</summary>
        public int Throws { get; private set; }

        /// <summary>Configures type, upgrades and trait; call before <c>Init</c>.</summary>
        public void Setup(string typeId, VampireSpawnOptions o)
        {
            TypeId = typeId; Elite = o.Elite; Trait = o.Trait ?? "";
            _scale = o.Scale > 0f ? o.Scale : 1f;
            RewardMul = o.RewardMul > 0f ? o.RewardMul : 1f;
            _speedMul = o.SpeedMul > 0f ? o.SpeedMul : 1f;
            DmgMul = o.DmgMul > 0f ? o.DmgMul : 1f;
            _setupHpMul = o.HpMul > 0f ? o.HpMul : 1f;
        }
        float _setupHpMul = 1f;

        public override void Init(Arena arena, Vector2 pos)
        {
            base.Init(arena, pos);
            var cfg = arena.Config;
            Def = cfg.Enemies.Get(TypeId);
            var w = cfg.Waves;
            int wave = Mathf.Max(1, arena.Run.Wave);
            var band = w.Band(wave);
            _bandSpeed = (band.speedMul > 0f ? band.speedMul : 1f) * w.DangerSpeed(wave);
            DmgMul *= (band.dmgMul > 0f ? band.dmgMul : 1f) * w.DangerDamage(wave);
            MaxHp = Hp = SimMath.Round1(Def.hp * WaveMath.HpFactor(w, wave) * _setupHpMul);
            Radius = Def.radius * _scale;
            Spawning = true; _spawnT = 0f;
            if (!string.IsNullOrEmpty(Trait))
            {
                foreach (var t in w.traits) if (t.id == Trait) { _trait = t; break; }
                if (_trait == null) Trait = "";
                else if (Trait == TraitIds.Shielded) ShieldHits = Mathf.Max(1, Mathf.RoundToInt(_trait.value));
            }
            Brain = new ScriptedVampireBrain(arena, Def);
            _nextThrow = arena.SimTime + (cfg.Enemies.firstThrowMin + arena.Rng.Value * cfg.Enemies.firstThrowRand) / Mathf.Max(0.1f, arena.Tempo);
        }

        // ------------------------------------------------------------------ damage
        public override float TakeDamage(in DamageInfo hit)
        {
            if (!IsAlive) return 0f;
            float amount = hit.Amount;
            if (ShieldHits > 0 && LastHitKind != HitKind.Burn)
            {
                ShieldHits--;
                if (ShieldHits == 0) Arena.Events.RaiseCue(Cue.ShieldBreak, Position);
                return 0f;
            }
            if (Trait == TraitIds.Armoured) amount *= 1f - Mathf.Clamp01(_trait.value);
            Hp -= amount;
            return amount;
        }

        public override void OnKilled(bool rewarded)
        {
            base.OnKilled(rewarded);
            _removeAt = Arena.SimTime + Arena.Config.Enemies.dustTime;
            Velocity = Vector2.zero;
            if (!rewarded) return;
            if (Def.toxic) Arena.Get<IPickupFactory>()?.SpawnToxic(Position);
            if (Trait == TraitIds.Splitter) Split();
        }

        void Split()
        {
            var factory = Arena.Get<IVampireFactory>();
            if (factory == null) return;
            int n = Mathf.Max(1, Mathf.RoundToInt(_trait.value));
            for (int i = 0; i < n; i++)
            {
                var o = VampireSpawnOptions.Default;
                o.Scale = Arena.Config.Waves.splitChildScale; o.RewardMul = RewardMul * Arena.Config.Waves.splitChildReward;
                o.SpeedMul = _speedMul; o.DmgMul = 1f;   // band damage is re-applied by the child itself
                var at = Position + new Vector2(Arena.Rng.Range(-8f, 8f), Arena.Rng.Range(-5f, 5f));
                var child = factory.SpawnVampire(TypeId, at, o) as VampireBody;
                if (child == null) continue;
                child.MaxHp = child.Hp = SimMath.Round1(MaxHp * _trait.value2);
                child.Spawning = false;
            }
            Arena.Events.RaiseCue(Cue.Split, Position);
        }

        // ------------------------------------------------------------------ simulation
        public override void SimTick(float dt)
        {
            var arena = Arena;
            float now = arena.SimTime;
            if (Dying)
            {
                Velocity = Vector2.zero;
                if (now >= _removeAt) Remove();
                return;
            }
            if (Hp <= 0f) return;                       // combat handles the kill
            var cfg = arena.Config;
            if (Spawning)
            {
                _spawnT += dt;
                if (_spawnT >= cfg.Enemies.spawnFadeIn) Spawning = false;
            }
            Passives(dt, now);
            if (IsDead()) return;
            Burn(now);
            if (IsDead()) return;

            if (Hypnotised(now)) { Velocity = Vector2.zero; return; }   // dances on the spot, no attacks

            var cmd = Brain != null ? Brain.Decide(this, dt) : new VampireCommand { SpeedMul = 1f };
            if (cmd.Throw && CanThrow) Throw(cmd.ThrowTarget);
            cmd.MoveDir = KeepOffWithoutSlot(cmd.MoveDir);
            Move(cmd, dt, now);
            Contact();
        }

        bool IsDead() => Hp <= 0f || Dying;

        void Passives(float dt, float now)
        {
            if (_trait == null) return;
            if (Trait == TraitIds.Regenerating)
                Hp = Mathf.Min(MaxHp, Hp + MaxHp * _trait.value * dt);
            else if (Trait == TraitIds.Bloodlink)
            {
                var list = Arena.Roster.Of(EntityKind.Vampire);
                float r2 = _trait.value * _trait.value;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!(list[i] is HostileBody o) || o == this || !o.IsAlive) continue;
                    if ((o.Position - Position).sqrMagnitude <= r2) o.Hp = Mathf.Min(o.MaxHp, o.Hp + _trait.value2 * dt);
                }
            }
        }

        void Burn(float now)
        {
            if (BurnUntil <= now || now < NextBurn) return;
            NextBurn += 1f;
            Arena.Events.RaiseSpark(Position + new Vector2(0f, -6f), 0x7fd8ff);   // presentation only
            Arena.Get<ICombat>()?.DamageHostile(this, Arena.Config.Tuning.burnDps, HitKind.Burn);
        }

        /// <summary>
        /// Attack-slot rule for every brain: a melee vampire without a slot backs off while it is closer to the player
        /// than slotWaitRadius (it still chooses which way to circle), so waiting vampires never wall the player in.
        /// </summary>
        Vector2 KeepOffWithoutSlot(Vector2 dir)
        {
            var c = Arena.Config.Enemies;
            if (HasAttackSlot || c.attackSlots <= 0 || Def.ranged) return dir;
            var hero = Arena.Get<IPlayerInfo>()?.Body;
            if (hero == null) return dir;
            var to = hero.ChasePoint - Position;
            float dist = to.magnitude;
            if (dist >= c.slotWaitRadius || dist < 1e-3f) return dir;
            to /= dist;
            float len = dir.magnitude;
            var d = len > 1e-4f ? dir / len : Vector2.zero;
            if (-Vector2.Dot(d, to) >= MinBackOff) return dir;       // already backing off (the scripted brain always does)
            var side = d - to * Vector2.Dot(d, to);                    // keep the brain's sideways wish, replace the rest
            side = side.sqrMagnitude > 1e-6f ? side.normalized : new Vector2(-to.y, to.x);
            return side * 0.8f - to * 0.6f;
        }

        void Throw(Vector2 target)
        {
            var c = Arena.Config.Enemies;
            _nextThrow = Arena.SimTime + (c.throwMin + Arena.Rng.Value * c.throwRand) / Mathf.Max(0.1f, Arena.Tempo);
            Throws++;
            var go = new GameObject("Bottle");
            go.transform.SetParent(Arena.transform, false);
            var b = go.AddComponent<BottleProjectile>();
            b.Init(Arena, Position + new Vector2(0f, -12f));
            Arena.Roster.Add(b);
            b.Launch(Position + new Vector2(0f, -12f), target, Def.damage * DmgMul, this);
        }

        void Move(VampireCommand cmd, float dt, float now)
        {
            var arena = Arena;
            Vector2 vel;
            if (now < KnockUntil) vel = KnockVel;
            else
            {
                Vector2 dir = cmd.MoveDir;
                float len = dir.magnitude;
                dir = len > 1e-4f ? dir / len : Vector2.zero;
                // wall sliding like the original: blocked sideways -> mostly go up/down and vice versa
                if (_blockedX) { dir.x *= 0.2f; dir.y = Mathf.Sign(Mathf.Approximately(cmd.MoveDir.y, 0f) ? 1f : cmd.MoveDir.y); }
                if (_blockedY) { dir.y *= 0.2f; dir.x = Mathf.Sign(Mathf.Approximately(cmd.MoveDir.x, 0f) ? 1f : cmd.MoveDir.x); }
                len = dir.magnitude;
                if (len > 1e-4f) dir /= len;
                vel = dir * (MoveSpeed * (cmd.SpeedMul > 0f ? cmd.SpeedMul : 1f));
            }
            Velocity = vel;
            if (vel.sqrMagnitude > 1e-4f) Facing = vel.normalized;
            Vector2 want = Position + vel * dt;
            Vector2 got = arena.Geometry.ResolveCircle(want, Radius);
            _blockedX = Mathf.Abs(got.x - want.x) > 0.01f;
            _blockedY = Mathf.Abs(got.y - want.y) > 0.01f;
            Position = Separate(got);
        }

        /// <summary>Soft pairwise push-apart between vampires (collider enemies &lt;-&gt; enemies).</summary>
        Vector2 Separate(Vector2 p)
        {
            float k = Arena.Config.Enemies.separation;
            if (k <= 0f) return p;
            var list = Arena.Roster.Of(EntityKind.Vampire);
            bool moved = false;
            int me = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == this) me = i;
                if (o == this || o.Removed || !(o is HostileBody h) || h.Dying) continue;
                Vector2 d = p - o.Position;
                float min = Radius + o.Radius, sq = d.sqrMagnitude;
                if (sq >= min * min) continue;
                float dist = Mathf.Sqrt(sq);
                Vector2 n = dist > 1e-3f ? d / dist : OverlapDirection(me, i);
                p += n * ((min - dist) * 0.5f * k);
                moved = true;
            }
            return moved ? Arena.Geometry.ResolveCircle(p, Radius) : p;
        }

        /// <summary>
        /// Push direction for two vampires on exactly the same spot. It comes from their roster places, not from Unity
        /// instance ids, so a seeded run stays identical. <paramref name="me"/> is -1 while this one comes later in the list.
        /// </summary>
        static Vector2 OverlapDirection(int me, int other)
        {
            float a = me < 0 ? other : me, sign = me < 0 ? -1f : 1f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sign;
        }

        void Contact()
        {
            if (Spawning || Dying || !HasAttackSlot) return;   // no slot: waits on the ring, no contact damage
            var arena = Arena;
            var hero = arena.Get<IPlayerInfo>()?.Body;
            var combat = arena.Get<ICombat>();
            if (combat == null) return;
            float dmg = combat.EnemyDamage(Def.damage * DmgMul);
            bool ownerOnly = arena.Config.Enemies.slotOwnerOnly && SlotOwner >= 0;
            if (hero != null && Touches(hero) && (!ownerOnly || SlotOwner == 0))
            {
                bool hurt = combat.HurtPlayer(dmg, Def.knock, Position);
                if (hurt) HeroDamage += dmg;
                var slots = arena.Get<AttackSlots>();
                if (hurt && slots != null) { slots.PlayerHits++; if (SlotOwner > 0) slots.PlayerHitsFromPartnerSlots++; }
            }
            var partners = arena.Roster.Of(EntityKind.Partner);
            for (int i = 0; i < partners.Count; i++)
                if (partners[i] is HeroBody p && Touches(p) && (!ownerOnly || SlotOwner == i + 1) && p.Hurt(dmg, Position, Def.knock)) HeroDamage += dmg;
        }

        bool Touches(HeroBody h)
        {
            if (h == null || !h.IsAlive || h.Hidden || h.Untouchable) return false;
            float r = Radius + h.Radius;
            return (h.Position - Position).sqrMagnitude <= r * r;
        }
    }
}

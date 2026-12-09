using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Enemies;
using UnityEngine;

namespace AfterHour.Art.Fx.Neon
{
    /// <summary>
    /// All gameplay VFX of the club, driven purely by arena events: blood mist + dust when a vampire turns
    /// to dust, hit sparks (yellow crits), muzzle flash, katana arc trail, laser beam, blast rings
    /// (red / pink hypnose / white fog / cyan boss landing), bottle marker + shards, toxic puddle glow, exit
    /// flash, boss telegraphs and the expanding bass ring, ambient fog-machine smoke, pickup sparkles /
    /// confetti, level-up burst and an elite aura. Uses a handful of shared particle systems and fixed object
    /// pools (<see cref="FxEmitter"/>, <see cref="FloorPool"/>) so a hit never allocates. Presentation only.
    /// Neon theme: frozen copy of this file as it was in the overnight build (commit 027b323), selected by
    /// <see cref="AfterHour.Core.ThemePrefs"/>. Keep it unchanged so the original look stays available.
    /// </summary>
    public sealed class ClubVfx : MonoBehaviour
    {
        static readonly Color BloodRed = new Color(0.85f, 0.05f, 0.1f, 0.85f);
        static readonly Color[] Dust = { new Color(0.54f, 0.51f, 0.48f, 0.8f), new Color(0.66f, 0.62f, 0.58f, 0.8f), new Color(0.43f, 0.4f, 0.38f, 0.8f), new Color(0.76f, 0.72f, 0.67f, 0.8f) };
        static readonly Color[] Confetti =
        {
            new Color(1f, 0.25f, 0.7f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.6f, 0.35f, 1f), new Color(0.3f, 1f, 0.5f),
        };
        static readonly Color Gold = new Color(1f, 0.82f, 0.25f);

        Arena _arena; float _s;
        FxEmitter _sparks, _mist, _dust, _glow, _confetti, _shards, _smoke;
        FloorPool _rings, _discs, _discsA, _lines;
        float _nextAmbient, _nextSparkle, _nextTrack;
        static readonly Vector2 FogLeft = new Vector2(208, 62), FogRight = new Vector2(432, 62);   // next to the speakers

        public void Attach(Arena arena)
        {
            _arena = arena; _s = arena.WorldScale;
            var p = transform;
            _sparks = new FxEmitter("Sparks", p, true, 600, 0.9f, 0.25f);
            _mist = new FxEmitter("BloodMist", p, false, 300, -0.05f, 2.6f);
            _dust = new FxEmitter("Dust", p, false, 400, -0.08f, 2.0f);
            _glow = new FxEmitter("Glow", p, true, 120, 0f, 1.8f);
            _confetti = new FxEmitter("Confetti", p, true, 500, 0.5f, 0.6f);
            _shards = new FxEmitter("Shards", p, true, 300, 2.2f, 0.5f);
            _smoke = new FxEmitter("Smoke", p, false, 160, -0.01f, 3.2f);
            _rings = new FloorPool("Rings", p, 24, true, null, true);
            _discs = new FloorPool("Discs", p, 28, true, FxAssets.Soft, false);
            _discsA = new FloorPool("DiscsAlpha", p, 24, false, FxAssets.Soft, false);
            _lines = new FloorPool("Lines", p, 20, true, FxAssets.Streak, false);

            var e = arena.Events;
            e.DamageDealt += OnDamage; e.EntityKilled += OnKilled; e.CueRaised += OnCue; e.BlastStarted += OnBlast;
            e.AttackFx += OnAttackFx; e.LevelUp += OnLevelUp; e.EntitySpawned += OnSpawned; e.DropTick += OnDrop;
        }

        void OnDestroy()
        {
            if (_arena == null || _arena.Events == null) return;
            var e = _arena.Events;
            e.DamageDealt -= OnDamage; e.EntityKilled -= OnKilled; e.CueRaised -= OnCue; e.BlastStarted -= OnBlast;
            e.AttackFx -= OnAttackFx; e.LevelUp -= OnLevelUp; e.EntitySpawned -= OnSpawned; e.DropTick -= OnDrop;
        }

        Vector3 W(Vector2 sim, float h = 0f) => _arena.ToWorld(sim, h);
        static Vector3 Rnd(float s) => new Vector3(Random.Range(-s, s), Random.Range(-s, s), Random.Range(-s, s));

        // ------------------------------------------------------------------ hits, kills
        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            if (victim == null || applied <= 0.01f) return;
            bool hero = victim.Team == Team.Heroes;
            float vs = Mathf.Max(0.5f, victim.VisualScale);
            var pos = W(victim.Position, 0.9f * vs);
            if (hero) { for (int i = 0; i < 4; i++) _sparks.Emit(pos, Rnd(2.5f) + Vector3.up * 1.5f, new Color(1f, 0.25f, 0.3f), 0.12f, Random.Range(0.2f, 0.35f)); return; }
            int n = hit.IsCrit ? 12 : 5;
            var c = hit.IsCrit ? new Color(1f, 0.88f, 0.2f) : new Color(1f, 0.72f, 0.4f);
            for (int i = 0; i < n; i++)
            {
                var v = Rnd(1f).normalized * Random.Range(2.5f, 5.5f); v.y = Mathf.Abs(v.y) * 0.8f + 0.5f;
                _sparks.Emit(pos, v, i % 3 == 0 ? Color.white : c, hit.IsCrit ? 0.17f : 0.11f, Random.Range(0.18f, 0.32f));
            }
            if (hit.IsCrit) _glow.Emit(pos, Vector3.zero, new Color(1f, 0.85f, 0.3f, 0.8f), 1.1f, 0.12f);
        }

        void OnKilled(SimEntity victim, DamageInfo hit)
        {
            if (!(victim is HostileBody hb)) return;
            bool boss = hb.IsBoss;
            float vs = Mathf.Max(0.6f, victim.VisualScale) * (boss ? 1.8f : 1f);
            var c = W(victim.Position, 0f);
            int mist = boss ? 28 : 10, dust = boss ? 44 : 18;
            for (int i = 0; i < mist; i++)
            {
                var p = c + new Vector3(Random.Range(-0.4f, 0.4f) * vs, Random.Range(0.2f, 1.4f) * vs, Random.Range(-0.3f, 0.3f) * vs);
                var col = BloodRed; col.a = Random.Range(0.45f, 0.8f);
                _mist.Emit(p, new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.3f, 1.1f), Random.Range(-0.8f, 0.8f)), col, Random.Range(0.55f, 1.1f) * vs, Random.Range(0.5f, 0.9f));
            }
            for (int i = 0; i < dust; i++)
            {
                var p = c + new Vector3(Random.Range(-0.4f, 0.4f) * vs, Random.Range(0.1f, 1.3f) * vs, Random.Range(-0.3f, 0.3f) * vs);
                _dust.Emit(p, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.3f, 1.0f), Random.Range(-0.5f, 0.5f)), Dust[i % Dust.Length], Random.Range(0.18f, 0.4f) * vs, Random.Range(0.5f, 0.95f));
            }
            // pile of dust on the floor
            var d = _discsA.Take(FloorFx.Kind.Fade, 1.6f, new Color(0.43f, 0.4f, 0.38f, 0.75f));
            d.A = c + Vector3.up * 0.03f; d.Rx = 0.5f * vs; d.Aspect = 0.45f;
            if (boss) { _glow.Emit(c + Vector3.up, Vector3.zero, new Color(1f, 0.2f, 0.3f, 0.9f), 6f, 0.5f); Ring(c, 6f, 0.8f, new Color(1f, 0.3f, 0.4f, 0.9f), 0.5f); }
        }

        // ------------------------------------------------------------------ cues
        void OnCue(Cue cue, Vector2 at)
        {
            switch (cue)
            {
                case Cue.PistolShot:
                case Cue.PartnerShot:
                    {
                        var pos = W(at, 1.0f);
                        bool partner = cue == Cue.PartnerShot;
                        _glow.Emit(pos, Vector3.zero, partner ? new Color(0.4f, 0.9f, 1f, 0.9f) : new Color(1f, 0.85f, 0.45f, 0.95f), partner ? 0.7f : 1.0f, 0.07f);
                        for (int i = 0; i < 3; i++) _sparks.Emit(pos, Rnd(1f) * 3f, partner ? new Color(0.5f, 0.9f, 1f) : new Color(1f, 0.8f, 0.4f), 0.07f, 0.15f);
                        break;
                    }
                case Cue.BottleShatter:
                    {
                        var pos = W(at, 0.15f);
                        _glow.Emit(pos + Vector3.up * 0.2f, Vector3.zero, new Color(0.8f, 0.95f, 1f, 0.8f), 1.8f, 0.15f);
                        for (int i = 0; i < 16; i++)
                        {
                            var v = new Vector3(Random.Range(-3f, 3f), Random.Range(2.5f, 6f), Random.Range(-3f, 3f));
                            _shards.Emit(pos, v, i % 2 == 0 ? new Color(0.6f, 1f, 0.7f) : new Color(0.85f, 0.95f, 1f), Random.Range(0.08f, 0.16f), Random.Range(0.5f, 0.9f));
                        }
                        var d = _discsA.Take(FloorFx.Kind.Fade, 1.4f, new Color(0.3f, 0.5f, 0.3f, 0.5f));
                        d.A = pos + Vector3.up * 0.03f; d.Rx = 0.7f; d.Aspect = 0.6f;
                        break;
                    }
                case Cue.PickupCoin: Sparkle(at, Gold, 7); break;
                case Cue.PickupXp: Sparkle(at, new Color(0.3f, 0.9f, 1f), 6); break;
                case Cue.PickupHeal: Sparkle(at, new Color(0.35f, 1f, 0.5f), 8); break;
                case Cue.PlayerHurt:
                    {
                        var pos = W(at, 1f);
                        for (int i = 0; i < 8; i++) _mist.Emit(pos, Rnd(1.2f), new Color(0.9f, 0.05f, 0.1f, 0.7f), Random.Range(0.4f, 0.8f), Random.Range(0.35f, 0.6f));
                        break;
                    }
                case Cue.EliteSpawn:
                    {
                        var pos = W(at, 0.05f);
                        _glow.Emit(pos + Vector3.up * 0.8f, Vector3.zero, new Color(1f, 0.8f, 0.2f, 0.9f), 4f, 0.5f);
                        Ring(pos, 2.4f, 0.55f, Gold, 0.4f);
                        for (int i = 0; i < 14; i++) _confetti.Emit(pos + Vector3.up * 0.3f, new Vector3(Random.Range(-2f, 2f), Random.Range(2f, 5f), Random.Range(-2f, 2f)), Gold, 0.12f, Random.Range(0.6f, 1.1f));
                        break;
                    }
                case Cue.BossDeath: Burst(at, 60, 2.2f); break;
            }
        }

        void Sparkle(Vector2 at, Color c, int n)
        {
            var pos = W(at, 0.5f);
            _glow.Emit(pos, Vector3.zero, new Color(c.r, c.g, c.b, 0.7f), 0.8f, 0.18f);
            for (int i = 0; i < n; i++)
                _confetti.Emit(pos, new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(1.5f, 3.5f), Random.Range(-1.5f, 1.5f)), i % 3 == 0 ? Confetti[Random.Range(0, Confetti.Length)] : c, Random.Range(0.07f, 0.13f), Random.Range(0.4f, 0.8f));
        }

        void Burst(Vector2 at, int n, float spread)
        {
            var pos = W(at, 0.6f);
            for (int i = 0; i < n; i++)
                _confetti.Emit(pos, new Vector3(Random.Range(-spread, spread), Random.Range(2.5f, 6f), Random.Range(-spread, spread)) * 1.4f, Confetti[Random.Range(0, Confetti.Length)], Random.Range(0.1f, 0.18f), Random.Range(0.8f, 1.5f));
        }

        void OnLevelUp(int lvl)
        {
            var pl = _arena.Roster.Player;
            if (pl == null) return;
            var pos = W(pl.Position, 0.05f);
            Burst(pl.Position, 48, 2f);
            _glow.Emit(pos + Vector3.up, Vector3.zero, new Color(1f, 0.9f, 0.4f, 0.9f), 5f, 0.45f);
            Ring(pos, 3.5f, 0.7f, Gold, 0.35f);
            Ring(pos, 2.2f, 0.5f, Color.white, 0.25f);
        }

        void OnSpawned(SimEntity e)
        {
            if (e is VampireBody v && v.Elite)
            {
                var f = _discs.Take(FloorFx.Kind.Follow, 0f, new Color(1f, 0.78f, 0.2f, 0.55f));
                f.Follow = e; f.Tag = 3; f.Rx = 1.0f * Mathf.Max(0.8f, e.VisualScale); f.Aspect = 0.6f;
            }
        }

        void OnDrop()
        {
            // fog-machine burst on every drop
            for (int i = 0; i < 14; i++) EmitSmoke(i % 2 == 0 ? FogLeft : FogRight, 0.28f, 2.2f);
        }

        // ------------------------------------------------------------------ blasts and attack effects
        void Ring(Vector3 centre, float radius, float dur, Color c, float width)
        {
            var r = _rings.Take(FloorFx.Kind.Expand, dur, c);
            r.A = centre + Vector3.up * 0.06f; r.Rx = radius; r.Width = width;
        }

        void OnBlast(Vector2 centre, float radius, float dur, bool big, string kind)
        {
            var c = W(centre, 0.05f);
            float R = radius * _s;
            Color main, inner;
            switch (kind)
            {
                case "hypnose": main = new Color(1f, 0.3f, 0.85f, 1f); inner = new Color(1f, 0.7f, 0.95f, 1f); break;
                case "fog": main = new Color(0.85f, 0.9f, 1f, 0.5f); inner = new Color(1f, 1f, 1f, 0.35f); break;
                case "boss_land": main = new Color(0.2f, 0.85f, 1f, 1f); inner = new Color(0.7f, 1f, 1f, 1f); break;
                default: main = new Color(1f, 0.1f, 0.2f, 1f); inner = new Color(1f, 0.55f, 0.6f, 1f); break;
            }
            main *= 1.5f; main.a = Mathf.Min(1f, main.a);
            dur = Mathf.Max(0.15f, dur);
            Ring(c, R, dur, main, big ? 0.55f : 0.32f);
            Ring(c, R * 0.85f, dur, inner, 0.14f);
            var fill = _discs.Take(FloorFx.Kind.Expand, dur * 1.2f, new Color(main.r, main.g, main.b, 0.2f));
            fill.A = c; fill.Rx = R; fill.Aspect = 0.65f;
            if (big) _glow.Emit(c + Vector3.up * 0.6f, Vector3.zero, new Color(1f, 1f, 1f, 0.95f), Mathf.Min(8f, R * 0.7f + 2f), 0.2f);
            int n = big ? 32 : 14;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + Random.Range(0f, 0.1f);
                float sp = R / dur * 0.55f;
                _sparks.Emit(c + Vector3.up * 0.2f, new Vector3(Mathf.Cos(a) * sp, 0.3f, Mathf.Sin(a) * sp * 0.65f), i % 3 == 0 ? Color.white : new Color(main.r, main.g, main.b), 0.16f, dur * 0.9f + Random.Range(0f, 0.15f));
            }
            if (kind == "fog")
                for (int i = 0; i < 26; i++)
                {
                    float a = Random.value * Mathf.PI * 2f, d = Mathf.Sqrt(Random.value) * R;
                    _smoke.Emit(c + new Vector3(Mathf.Cos(a) * d, Random.Range(0.1f, 0.8f), Mathf.Sin(a) * d * 0.65f), Rnd(0.25f), new Color(0.82f, 0.85f, 0.95f, 0.22f), Random.Range(1.4f, 2.4f), Random.Range(1.3f, 1.9f));
                }
            else if (kind == "boss_land")
                for (int i = 0; i < 12; i++) _dust.Emit(c + Rnd(0.5f), new Vector3(Random.Range(-2f, 2f), Random.Range(0.3f, 1f), Random.Range(-2f, 2f)), Dust[i % Dust.Length], 0.6f, 0.8f);
        }

        void OnAttackFx(string id, Vector2 a, Vector2 b)
        {
            switch (id)
            {
                case "katana":
                case "katana_whirl":
                    {
                        bool whirl = id == "katana_whirl";
                        var t = _arena.Config.Tuning;
                        float arc = whirl ? Mathf.PI * 2f : t.katanaArc;
                        var dw = new Vector2(b.x, -b.y);                         // sim y points down the screen
                        float centre = Mathf.Atan2(dw.y, dw.x);
                        float dur = whirl ? 0.3f : 0.22f;
                        var r = _rings.Take(FloorFx.Kind.Arc, dur, whirl ? new Color(1f, 0.5f, 1.6f, 1f) : new Color(0.6f, 1.6f, 2f, 1f));
                        r.A = W(a, 0.9f); r.Rx = (t.katanaRadius + 4f) * _s; r.Width = 0.5f; r.Aspect = 1f;
                        r.A0 = centre - arc * 0.5f; r.A1 = centre + arc * 0.5f; r.Trail = 1.6f; r.SweepT = whirl ? 0.16f : 0.09f;
                        break;
                    }
                case "laser":
                    {
                        var from = W(a, 0.9f); var to = W(b, 0.9f);
                        var o = _lines.Take(FloorFx.Kind.Line, 0.28f, new Color(1f, 0.1f, 0.2f, 1f) * 1.6f);
                        o.A = from; o.B = to; o.Width = 0.8f;
                        var core = _lines.Take(FloorFx.Kind.Line, 0.2f, new Color(2f, 2f, 2f, 1f));
                        core.A = from; core.B = to; core.Width = 0.22f;
                        break;
                    }
                case "exit_flash":
                    {
                        var p = W(a, 0.05f);
                        var d = _discs.Take(FloorFx.Kind.Fade, 0.5f, new Color(0.3f, 1f, 0.55f, 0.9f));
                        d.A = p + Vector3.up * 0.02f; d.Rx = 1.6f; d.Aspect = 0.6f;
                        _glow.Emit(p + Vector3.up * 1.0f, Vector3.up * 1.5f, new Color(0.4f, 1f, 0.6f, 0.8f), 2.2f, 0.45f);
                        break;
                    }
                case "bottle_marker":
                    {
                        var p = W(a, 0.05f);
                        float flight = Mathf.Max(0.1f, b.x);
                        var r = _rings.Take(FloorFx.Kind.Contract, flight, new Color(1f, 0.15f, 0.2f, 1f) * 1.4f);
                        r.A = p + Vector3.up * 0.05f; r.Rx = _arena.Config.Enemies.bottleHitRadius * _s * 1.3f; r.Width = 0.1f;
                        var d = _discs.Take(FloorFx.Kind.Contract, flight, new Color(1f, 0.1f, 0.15f, 0.35f));
                        d.A = p + Vector3.up * 0.03f; d.Rx = _arena.Config.Enemies.bottleHitRadius * _s * 1.1f; d.Aspect = 0.65f;
                        break;
                    }
                case "scratch_line":
                    {
                        float tel = _arena.Config.Boss.scratchTelegraph;
                        var l = _lines.Take(FloorFx.Kind.LinePulse, tel, new Color(1f, 0.1f, 0.15f, 1f) * 1.5f);
                        l.A = W(a, 0.06f); l.B = W(b, 0.06f); l.Width = 1.5f;
                        break;
                    }
                case "bass_warn":
                    {
                        float tel = _arena.Config.Boss.bassTelegraph;
                        var c = W(a, 0.06f);
                        var r = _rings.Take(FloorFx.Kind.Pulse, tel, new Color(0.25f, 0.55f, 1f, 1f) * 1.5f);
                        r.A = c; r.Rx = 3.2f; r.Width = 0.4f;
                        var r2 = _rings.Take(FloorFx.Kind.Pulse, tel, new Color(0.5f, 0.8f, 1f, 1f));
                        r2.A = c; r2.Rx = 1.8f; r2.Width = 0.2f;
                        var d = _discs.Take(FloorFx.Kind.Pulse, tel, new Color(0.2f, 0.45f, 1f, 0.35f));
                        d.A = c; d.Rx = 3.4f; d.Aspect = 0.65f;
                        break;
                    }
            }
        }

        // ------------------------------------------------------------------ ambient + per-frame
        void EmitSmoke(Vector2 sim, float alpha, float size)
        {
            var p = W(sim, Random.Range(0.1f, 0.5f)) + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.3f, 0.3f));
            var dirToCentre = (new Vector3(16f, 0f, -9f) - p).normalized;
            _smoke.Emit(p, dirToCentre * Random.Range(0.4f, 1.1f) + Vector3.up * 0.15f, new Color(0.7f, 0.62f, 0.9f, alpha), size * Random.Range(0.8f, 1.3f), Random.Range(3.2f, 4.5f));
        }

        void Update()
        {
            if (_arena == null) return;
            float now = Time.time;
            if (now >= _nextAmbient)
            {
                _nextAmbient = now + 0.45f;
                EmitSmoke(FogLeft, 0.1f, 2f); EmitSmoke(FogRight, 0.1f, 2f);
            }
            if (now >= _nextSparkle) { _nextSparkle = now + 0.25f; SparklePickups(); }
            TrackHazards();
            _rings.Update(now); _discs.Update(now); _discsA.Update(now); _lines.Update(now);
        }

        void SparklePickups()
        {
            var list = _arena.Roster.Of(EntityKind.Pickup);
            int emitted = 0;
            for (int i = 0; i < list.Count && emitted < 5; i++)
            {
                var e = list[i];
                if (e == null || e.VisualKey != "mark" || Random.value > 0.3f) continue;
                _glow.Emit(W(e.Position, 0.45f) + new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f)), Vector3.up * 0.4f, new Color(1f, 0.85f, 0.3f, 0.85f), Random.Range(0.25f, 0.45f), 0.4f);
                emitted++;
            }
        }

        void TrackHazards()
        {
            var list = _arena.Roster.Of(EntityKind.Hazard);
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.Removed) continue;
                if (e is BassRing br)
                {
                    var f = _rings.FindFollow(e);
                    if (f == null)
                    {
                        f = _rings.Take(FloorFx.Kind.Follow, 0f, new Color(0.3f, 0.6f, 1f, 1f) * 1.6f);
                        f.Follow = e; f.Tag = 1; f.Width = 0.55f;
                    }
                    f.A = W(br.Position, 0.07f); f.Rx = Mathf.Max(0.05f, br.CurrentRadius * _s); f.Alpha = Mathf.Clamp01(1.15f - br.Progress);
                }
                else if (e.VisualKey == "toxic")
                {
                    var f = _discs.FindFollow(e);
                    if (f == null)
                    {
                        f = _discs.Take(FloorFx.Kind.Follow, 0f, new Color(0.3f, 1f, 0.35f, 0.7f));
                        f.Follow = e; f.Tag = 2; f.Aspect = 0.4f;
                    }
                    var c = _arena.Config.Enemies;
                    f.A = W(e.Position, 0.05f); f.Rx = c.toxicRx * _s * 1.15f; f.Alpha = 0.6f + 0.4f * Mathf.Sin(Time.time * 7f + e.Position.x);
                    f.Aspect = c.toxicRy / Mathf.Max(1f, c.toxicRx);
                }
            }
            // elite auras follow their vampire
            var df = _discs.Items;
            for (int i = 0; i < df.Length; i++)
            {
                var f = df[i];
                if (!f.On || f.Tag != 3 || f.Follow == null) continue;
                f.A = W(f.Follow.Position, 0.04f); f.Alpha = 0.65f + 0.35f * Mathf.Sin(Time.time * 6f);
            }
        }
    }
}

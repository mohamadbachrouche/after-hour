using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Enemies;
using AfterHour.Waves;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// A vampire as in the original (spawnEnemy L3092, updateEnemies L3125, addEyes L3112, turnToDust L3410): the 32x32 sprite
    /// of its type (depth y+16, flipped toward the hero, 300 ms spawn fade, hit flash tint 0xff5a68 for 80 ms, hypnosis
    /// wobble), the shadow ellipse (18x5, tank 28x5) at (x, y+15), glowing eyes only during a blackout, and the death:
    /// grey tint, squash in 380 ms, 22 dust specks and a dust pile. NEW (not in the original, drawn with his own pieces
    /// only): elites are scaled 1.35 with a gold outline; traits get tints and small effects (see <c>docs/ART_TODO_PHILIPP.md</c>).
    /// </summary>
    public sealed class VampireVisual : OriginalVisual
    {
        static readonly int[][] EyePx = { new[] { 13, 13, 18, 13 }, new[] { 13, 11, 18, 11 } };
        PImage _body, _shadow, _pile;
        PImage[] _eyes = new PImage[4];                 // halo, core, halo, core
        PImage[] _outline = new PImage[4];
        PImage _ring;                                   // shield bubble / bloodlink pulse (trait)
        VampireBody _v;
        int[] _eyeDef;                                  // null = no eyes
        float _hitUntil, _deathT0, _nextFx;
        bool _dying, _flip;
        float _baseScale = 1f, _shadowW = 18f;
        // dance party after death (startDanceParty L2708 / updateDance L2727): presentation-only, the frozen entity stays put
        bool _danceOn, _dancing; float _tx, _ty, _px, _py, _danceAngle; int _danceStyle;
        /// <summary>Entity y in canvas px (the dance party sorts by it).</summary>
        public float EntityY { get { UpdatePos(); return Pos.y; } }
        /// <summary>True while the vampire is alive and can join the dance party.</summary>
        public bool CanDance => E != null && _v != null && !_v.Dying;
        public bool Dancing => _danceOn;

        /// <summary>startDanceParty: walk to (x, y) in front of the DJ and dance with <paramref name="style"/> (0 jump, 1 sway, 2 nod).</summary>
        public void StartDance(float x, float y, int style)
        {
            UpdatePos();
            _danceOn = true; _dancing = false; _tx = x; _ty = y; _danceStyle = style; _px = Pos.x; _py = Pos.y; _danceAngle = 0f;
        }

        void DanceStep(float dt)
        {
            double pos = Ch.BeatPos; long beat = (long)System.Math.Floor(pos); float frac = (float)(pos - beat);
            float dx = _tx - _px, dy = _ty - _py, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (!_dancing && d > 2f)
            {
                _px += dx / d * 60f * dt; _py += dy / d * 60f * dt; _flip = dx < 0f;
            }
            else
            {
                _dancing = true;
                float hop = Mathf.Abs(Mathf.Sin(frac * Mathf.PI));
                float s = (float)System.Math.Sin(pos * System.Math.PI);
                if (_danceStyle == 0) { _px = _tx; _py = _ty - hop * 4f; _danceAngle = 0f; _flip = beat % 2 == 0; }
                else if (_danceStyle == 1) { _px = _tx + s * 3f; _py = _ty - hop * 1.5f; _danceAngle = s * 10f; }
                else { _px = _tx; _py = _ty - (frac < 0.3f ? 2f : 0f); _danceAngle = beat % 2 != 0 ? -6f : 6f; _flip = (long)System.Math.Floor(pos / 2.0) % 2 == 0; }
            }
            Pos = new Vector2(_px, _py);
        }

        protected override void OnBind()
        {
            _v = E as VampireBody;
            if (_body == null)
            {
                _shadow = PShape.Ellipse(transform, A, 18f, 5f, 0x0e0e12, 1f, 0f, "Shadow");
                _body = Image("raver", 0.5f, 0.5f, PBlend.Normal, "Body");
                for (int i = 0; i < 4; i++)
                {
                    _eyes[i] = Image("px1", 0.5f, 0.5f, (i % 2 == 0) ? PBlend.Add : PBlend.Normal, i % 2 == 0 ? "EyeHalo" : "EyeCore");
                    _outline[i] = Image("raver", 0.5f, 0.5f, PBlend.Normal, "Outline" + i);
                }
            }
            string key = _v != null ? _v.TypeId : "raver";
            _body.SetTexture(key);
            for (int i = 0; i < 4; i++) _outline[i].SetTexture(key);
            _eyeDef = key == "raver_tank" ? null : (key == "raver_thrower" ? EyePx[1] : EyePx[0]);
            _shadowW = key == "raver_tank" ? 28f : 18f;
            _baseScale = _v != null && _v.Def != null ? _v.Def.visualScale : 1f;
            _hitUntil = 0f; _dying = false; _nextFx = 0f; _danceOn = false; _dancing = false;
            _body.AngleDeg = 0f; _body.ScaleX = _body.ScaleY = 1f; _body.Alpha = 0f; _body.Fill = new Color(1, 1, 1, 0);
            if (_pile != null) { Destroy(_pile.gameObject); _pile = null; }
            if (_ring != null) { Destroy(_ring.gameObject); _ring = null; }
            A.Events.DamageDealt += OnDamage;
        }

        protected override void OnUnbind() { A.Events.DamageDealt -= OnDamage; }

        void OnDamage(SimEntity v, DamageInfo h, float applied) { if (v == E) _hitUntil = Fx.Now + 0.08f; }

        public override void Tick(float dt)
        {
            if (E == null || _v == null) return;
            UpdatePos();
            float now = Fx.Now;
            float sc = SpriteScale(_v, _baseScale);
            bool hypno = _v.Hypnotised(A.SimTime);

            // ---- facing: toward the hero (setFlipX(dx < 0)); after death the dance party moves and flips him
            bool dance = _danceOn && !_v.Dying;
            if (dance) DanceStep(dt);
            else
            {
                var hero = A.Get<IPlayerInfo>()?.Body;
                if (hero != null) { float dx = hero.ChasePoint.x - Pos.x; if (Mathf.Abs(dx) > 0.01f) _flip = dx < 0f; }
            }
            _body.FlipX = _flip;

            float alpha = 1f, scaleY = 1f, yOff = 0f;
            Color tint = Color.white;
            float shadowAlpha = 1f;
            if (_v.Spawning && !dance) alpha = _v.SpawnProgress;
            if (_v.Dying)
            {
                if (!_dying) { _dying = true; _deathT0 = now; Fx.Dust(Pos.x, Pos.y + 16f); }
                float t = now - _deathT0;
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, A.Config.Enemies.dustTime)), ke = Ease.QuadIn(k);
                tint = Px.Rgb(0x9a9088); scaleY = 1f - ke; yOff = 12f * ke; alpha = 1f - ke;
                shadowAlpha = 1f - Mathf.Clamp01(t / Mathf.Max(0.01f, A.Config.Enemies.dustShadowTime));
            }
            else if (now < _hitUntil) tint = Px.Rgb(0xff5a68);
            else tint = TraitTint();

            _body.AngleDeg = dance ? _danceAngle : hypno && !_v.Dying ? Mathf.Sin(now * 1000f / 110f + Pos.x) * 12f : 0f;   // sin(now/110 + e.x) * 12 deg
            _body.X = Pos.x; _body.Y = Pos.y + yOff; _body.Depth = Pos.y + 16f;
            _body.ScaleX = sc; _body.ScaleY = sc * scaleY; _body.Tint = tint; _body.Alpha = alpha;
            _shadow.X = Pos.x; _shadow.Y = (dance && _dancing ? _ty : Pos.y) + 15f; _shadow.Depth = Pos.y + 14f;
            if (_shadow.ScaleX != sc) _shadow.ScaleX = _shadow.ScaleY = sc;
            _shadow.Alpha = shadowAlpha;

            // ---- eyes (only in a blackout): halo scale 4 tint 0xff2234 a.35 ADD depth 9500, core tint 0xff4050 depth 9501
            bool eyesOn = Ch.Blackout && _eyeDef != null && !_v.Dying;
            for (int i = 0; i < 4; i++)
            {
                var e = _eyes[i]; e.Visible = eyesOn && _eyeDef != null;
                if (!e.Visible) { e.Apply(); continue; }
                int ex = _eyeDef[(i / 2) * 2], ey = _eyeDef[(i / 2) * 2 + 1];
                if (_flip) ex = 31 - ex;
                e.X = Pos.x - 16f * sc + ex * sc + 0.5f; e.Y = Pos.y - 16f * sc + ey * sc + 0.5f;
                if (i % 2 == 0) { e.Tint = Px.Rgb(0xff2234); e.Alpha = 0.35f; e.ScaleX = e.ScaleY = 4f; e.Depth = 9500f; }
                else { e.Tint = Px.Rgb(0xff4050); e.Alpha = 1f; e.ScaleX = e.ScaleY = 1f; e.Depth = 9501f; }
                e.Apply();
            }

            Overlays(now, sc, alpha, tint);
            _body.Apply(); _shadow.Apply();
        }

        // ------------------------------------------------------------------ new: elites and traits, in his palette
        Color TraitTint()
        {
            switch (_v.Trait)
            {
                case TraitIds.Armoured: return Px.Rgb(0xaab4c8);        // steel (his grey 0xc4cad6, darkened)
                case TraitIds.Fast: return Px.Rgb(0xffe6b0);
                case TraitIds.Regenerating: return Px.Rgb(0xb8f5c4);
                case TraitIds.Splitter: return Px.Rgb(0xd6b8ff);
                case TraitIds.Bloodlink: return Px.Rgb(0xff9aa4);
                default: return Color.white;
            }
        }

        void Overlays(float now, float sc, float alpha, Color tint)
        {
            bool dying = _v.Dying;
            // elite: gold outline = four copies of his sprite filled with his chest gold, 1 px around
            for (int i = 0; i < 4; i++)
            {
                var o = _outline[i]; o.Visible = _v.Elite && !dying;
                if (!o.Visible) { o.Apply(); continue; }
                int dx = i == 0 ? 1 : i == 1 ? -1 : 0, dy = i == 2 ? 1 : i == 3 ? -1 : 0;
                o.X = _body.X + dx; o.Y = _body.Y + dy; o.Depth = _body.Depth - 0.5f; o.FlipX = _flip;
                o.AngleDeg = _body.AngleDeg; o.ScaleX = o.ScaleY = sc; o.Fill = Px.Rgb(0xffd628, 1f); o.Tint = Color.white; o.Alpha = alpha;
                o.Apply();
            }
            bool wantRing = !dying && (_v.Trait == TraitIds.Shielded && _v.ShieldHits > 0 || _v.Trait == TraitIds.Bloodlink);
            if (wantRing && _ring == null)
            {
                bool shield = _v.Trait == TraitIds.Shielded;
                _ring = shield ? PShape.Ring(transform, A, 28f, 30f, 0x7fd8ff, 0.8f, 0f, 1, "ShieldBubble")
                               : PShape.Ring(transform, A, 60f, 20f, 0xe61e30, 0.5f, 0f, 1, "BloodlinkPulse");
            }
            else if (!wantRing && _ring != null) { Destroy(_ring.gameObject); _ring = null; }
            if (_ring != null)
            {
                bool shield = _v.Trait == TraitIds.Shielded;
                _ring.X = Pos.x; _ring.Y = shield ? Pos.y : Pos.y + 15f; _ring.Depth = shield ? Pos.y + 17f : Pos.y + 13f;
                _ring.Alpha = (shield ? 0.8f : 0.5f) * (0.5f + 0.5f * Mathf.Abs(Mathf.Sin(now * 5f)));
                _ring.Apply();
            }
            // fast: his dash ghosts; regenerating: his green sparks rising
            if (!dying && now >= _nextFx)
            {
                if (_v.Trait == TraitIds.Fast && _v.Velocity.sqrMagnitude > 4f)
                {
                    _nextFx = now + 0.07f;
                    var g = Fx.Img(_v.TypeId, Pos.x, Pos.y, Pos.y + 15f); g.FlipX = _flip; g.ScaleX = g.ScaleY = sc;
                    g.Tint = Px.Rgb(0x7fd8ff); g.Alpha = 0.35f; g.Apply();
                    Fx.Tw.Add(0.22f, k => { g.Alpha = 0.35f * (1f - k); g.Apply(); }, () => Fx.Free(g));
                }
                else if (_v.Trait == TraitIds.Regenerating)
                {
                    _nextFx = now + 0.25f;
                    var p = Fx.Img("px", Pos.x + Random.Range(-7, 8), Pos.y + 8f, Pos.y + 17f); p.Tint = Px.Rgb(0x28e66e); p.Apply();
                    float x0 = p.X, y0 = p.Y;
                    Fx.Tw.Add(0.6f, k => { p.Y = y0 - 14f * k; p.X = x0; p.Alpha = 1f - k; p.Apply(); }, () => Fx.Free(p));
                }
                else if (_v.Trait == TraitIds.Splitter) { _nextFx = now + 0.4f; var p = Fx.Img("px", Pos.x + Random.Range(-8, 9), Pos.y + Random.Range(-8, 9), Pos.y + 17f); p.Tint = Px.Rgb(0xb05cff); p.Apply(); Fx.Tw.Add(0.3f, k => { p.Alpha = 1f - k; p.Apply(); }, () => Fx.Free(p)); }
                else _nextFx = now + 0.5f;
            }
        }
    }

    /// <summary>
    /// The fighting boss "Count 909" (L4261-4340): the same 48x48 sprite as the DJ, centre origin, hit flash for 70 ms,
    /// flipped toward his walk direction, depth -6000 while jumping up at the desk and y+24 on the floor (the jump flips it at
    /// the half way point), stone tint after the last fight. The DJ at the booth, the coffin and the choreography belong to
    /// the club / boss part, not here.
    /// </summary>
    public sealed class BossVisual : OriginalVisual
    {
        PImage _body; BossBody _b; float _hitUntil; bool _flip;
        bool _statueFading; float _fadeT, _fadeDur; bool _stone;

        protected override void OnBind()
        {
            _b = E as BossBody;
            if (_body == null) _body = Image("boss", 0.5f, 0.5f, PBlend.Normal, "Body");
            _hitUntil = 0f; _statueFading = false; _fadeT = 0f; _stone = false;
            _body.Alpha = 1f; _body.ScaleX = _body.ScaleY = 1f; _body.AngleDeg = 0f; _body.Visible = true;
            A.Events.DamageDealt += OnDamage;
        }
        protected override void OnUnbind() { A.Events.DamageDealt -= OnDamage; }
        void OnDamage(SimEntity v, DamageInfo h, float applied) { if (v == E) _hitUntil = Fx.Now + 0.07f; }

        /// <summary>continueEndless (L4231): the stone statue fades out in 600 ms (alpha tween) while the coffin flashes.</summary>
        public void FadeStatue() { if (!_statueFading) { _statueFading = true; _fadeT = 0f; _fadeDur = 0.6f; } }

        /// <summary>The body is gone: after the run into the coffin he fades with scaleX 0.6 in 200 ms (L4623), the statue fades in 600 ms.</summary>
        public override bool OnEntityRemoved()
        {
            _stone = _b != null && _b.Mode == BossMode.Statue;
            if (!_statueFading) { _statueFading = true; _fadeT = 0f; _fadeDur = _stone ? 0.6f : 0.2f; }
            return true;
        }

        public override void Tick(float dt)
        {
            float now = Fx.Now;
            if (Orphan)
            {
                _fadeT += dt;
                FadeStep();
                Finished = _fadeT >= _fadeDur;
                return;
            }
            if (E == null || _b == null) return;
            UpdatePos();
            if (Mathf.Abs(_b.Facing.x) > 0.01f) _flip = _b.Facing.x < 0f;
            bool moving = _b.Mode == BossMode.Jumping || _b.Mode == BossMode.Leaving;
            float depth = moving ? (Pos.y < 96f ? -6000f : Pos.y + 24f) : Pos.y + 24f;
            if (_b.Mode == BossMode.Leaving && Pos.y < 60f) depth = -6000f;
            _body.X = Pos.x; _body.Y = Pos.y - Lift; _body.Depth = depth; _body.FlipX = _flip;
            _stone = _b.Mode == BossMode.Statue;
            _body.Tint = _stone ? Px.Rgb(0x8a8a92) : now < _hitUntil ? Px.Rgb(0xff5a68) : Color.white;
            if (_statueFading) { _fadeT += dt; FadeStep(); return; }
            _body.Apply();
        }

        void FadeStep()
        {
            float k = Mathf.Clamp01(_fadeT / Mathf.Max(0.01f, _fadeDur));
            _body.Alpha = 1f - k;
            if (!_stone) _body.ScaleX = Mathf.Lerp(1f, 0.6f, k);
            _body.Tint = _stone ? Px.Rgb(0x8a8a92) : Color.white;
            _body.Apply();
        }
    }
}

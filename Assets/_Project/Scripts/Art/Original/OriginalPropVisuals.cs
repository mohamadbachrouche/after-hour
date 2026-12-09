using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.Player;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Pistol bullet, disco bullet, partner bullet and the Kick-Drum wave shot (L3750, L3824): the generated 4x2 'bullet'
    /// texture rotated by its direction at depth 14000 (disco bullets tinted 0xfff3a0; the partner's is cyan and 0.8 size),
    /// or the red crescent 'waveshot' with additive blending.
    /// </summary>
    public sealed class BulletVisual : OriginalVisual
    {
        PImage _img; bool _wave, _partner; Color _tint = Color.white; float _scale = 1f;

        protected override void OnBind()
        {
            string k = E.VisualKey;
            _wave = k == "waveshot"; _partner = k == "bullet.partner";
            if (_img == null) _img = Image("bullet", 0.5f, 0.5f, PBlend.Normal, "Sprite");
            _img.Blend = _wave ? PBlend.Add : PBlend.Normal;
            _img.SetTexture(_wave ? "waveshot" : "bullet");
            _tint = _wave ? Color.white : E.VisualColor; _tint.a = 1f;
            _scale = _partner ? E.VisualScale : 1f;
            _img.Depth = 14000f; _img.ScaleX = _img.ScaleY = _scale; _img.Tint = _tint;
        }

        public override void Tick(float dt)
        {
            if (E == null) return;
            UpdatePos();
            var d = E.Velocity.sqrMagnitude > 0.01f ? E.Velocity : E.Facing;
            _img.AngleDeg = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            _img.X = Pos.x; _img.Y = Pos.y; _img.Depth = 14000f;
            _img.Apply();
        }
    }

    /// <summary>Boss record 'disc' (L4409): depth 14000, spinning 900 deg/s (the entity's SpinDegrees).</summary>
    public sealed class DiscVisual : OriginalVisual
    {
        PImage _img; DiscProjectile _d;
        protected override void OnBind() { _d = E as DiscProjectile; if (_img == null) _img = Image("disc", 0.5f, 0.5f, PBlend.Normal, "Sprite"); }
        public override void Tick(float dt)
        {
            if (E == null || _d == null) return;
            UpdatePos(); _img.X = Pos.x; _img.Y = Pos.y; _img.Depth = 14000f; _img.AngleDeg = _d.SpinDegrees; _img.Apply();
        }
    }

    /// <summary>Bass-drop ring (L4477): two ADD ellipse strokes, blue 8 px and light blue 2 px, radius 420 * k over 1500 ms.</summary>
    public sealed class BassRingVisual : OriginalVisual
    {
        PGraphics _g; BassRing _r;
        protected override void OnBind() { _r = E as BassRing; if (_g == null) _g = PGraphics.Create(transform, A, 14100f, PBlend.Add, "Ring"); }
        public override void Tick(float dt)
        {
            if (E == null || _r == null) return;
            UpdatePos();
            float k = _r.Progress, rad = _r.CurrentRadius;
            _g.Clear();
            _g.LineStyle(8f, 0x3c8cff, 0.7f * (1f - k)); _g.StrokeEllipse(Pos.x, Pos.y, rad * 2f, rad * 1.3f);
            _g.LineStyle(2f, 0xbfdcff, 0.9f * (1f - k)); _g.StrokeEllipse(Pos.x, Pos.y, rad * 1.94f, rad * 1.26f);
        }
        public override bool OnEntityRemoved() { _g.Clear(); return false; }
    }

    /// <summary>Thrown bottle (L3185): the 5x9 'bottle' image at depth 14000 on its arc, spinning 720 degrees during the flight.</summary>
    public sealed class BottleVisual : OriginalVisual
    {
        PImage _img; float _flight = 0.95f;
        protected override void OnBind() { if (_img == null) _img = Image("bottle", 0.5f, 0.5f, PBlend.Normal, "Sprite"); _flight = Mathf.Max(0.05f, A.Config.Enemies.bottleFlight); }
        public override void Tick(float dt)
        {
            if (E == null) return;
            UpdatePos();
            _img.Visible = A.Phase != RunPhase.GameOver;   // startDanceParty clears the bottles
            float k = Mathf.Clamp01((Fx.Now - BornAt) / _flight);
            _img.X = Pos.x; _img.Y = Pos.y - Lift; _img.Depth = 14000f; _img.AngleDeg = k * 720f; _img.Apply();
        }
    }

    /// <summary>
    /// Pfandmarke (L3463): the 7x7 'mark' coin at depth y; a 160 ms hop (y - 6, yoyo, Quad.Out) when it appears. At the wave
    /// end it flies to the player (450 ms Quad.In) or fades (600 ms) as the original does; walking into it just removes it.
    /// </summary>
    public sealed class MarkVisual : OriginalVisual
    {
        PImage _img; float _x, _y; float _t; string _reason;
        protected override void OnBind() { if (_img == null) _img = Image("mark", 0.5f, 0.5f, PBlend.Normal, "Sprite"); _img.Alpha = 1f; _img.Visible = true; _reason = null; }

        public override void Tick(float dt)
        {
            if (Orphan) { Fly(dt); return; }
            if (E == null) return;
            UpdatePos();
            float t = Fx.Now - BornAt;
            float off = 0f;
            if (t < 0.32f) { float u = t / 0.16f; if (u > 1f) u = 2f - u; off = -6f * Ease.QuadOut(Mathf.Clamp01(u)); }
            _x = Pos.x; _y = Pos.y + off;
            _img.X = _x; _img.Y = _y; _img.Depth = Pos.y; _img.Apply();
        }

        public override bool OnEntityRemoved()
        {
            _reason = Ch.TakeMarkReason(E);
            if (_reason == null) return false;
            _t = 0f; return true;
        }

        void Fly(float dt)
        {
            _t += dt;
            if (_reason == "collect")
            {
                var b = A.Get<IPlayerInfo>()?.Body; var tp = b != null ? b.Position + new Vector2(0f, 8f) : new Vector2(_x, _y);
                float k = Ease.QuadIn(Mathf.Clamp01(_t / 0.45f));
                _img.X = Mathf.Lerp(_x, tp.x, k); _img.Y = Mathf.Lerp(_y, tp.y, k); _img.Alpha = 1f - k;
                Finished = _t >= 0.45f;
            }
            else
            {
                float k = Mathf.Clamp01(_t / 0.6f);
                _img.Y = _y - 4f * k; _img.Alpha = 1f - k;
                Finished = _t >= 0.6f;
            }
            _img.Apply();
        }
    }

    /// <summary>
    /// Toxic puddle (L3432): container at depth -9000 with the outer ellipse 30x11 (0x1fa64a, .45) and the inner 20x7
    /// (0x6dff7a, .5, additive); scale 0.2 to 1 in 250 ms (Back.Out); the inner alpha pulses 0.5 to 0.2 (400 ms yoyo);
    /// when the puddle ends it fades in 400 ms. Drawn at the dead raver's feet (y + 16).
    /// </summary>
    public sealed class ToxicVisual : OriginalVisual
    {
        PImage _outer, _inner; float _x, _y, _t;
        protected override void OnBind()
        {
            if (_outer == null)
            {
                _outer = PShape.Ellipse(transform, A, 30f, 11f, 0x1fa64a, 0.45f, -9000f, "Outer");
                _inner = PShape.Ellipse(transform, A, 20f, 7f, 0x6dff7a, 0.5f, -9000f, "Inner");
                _inner.Blend = PBlend.Add;
            }
            _t = 0f;
        }

        public override void Tick(float dt)
        {
            float now = Fx.Now;
            if (Orphan)
            {
                _t += dt; float f = Mathf.Clamp01(_t / 0.4f);
                _outer.Alpha = 0.45f * (1f - f); _inner.Alpha = 0.2f * (1f - f);
                Finished = f >= 1f;
            }
            else if (E != null)
            {
                UpdatePos(); _x = Pos.x; _y = Pos.y + 16f;
                _outer.Alpha = 0.45f; _inner.Alpha = Mathf.Lerp(0.5f, 0.2f, Tri(now - BornAt, 0.4f));
            }
            float k = Mathf.Clamp01((now - BornAt) / 0.25f), s = Mathf.LerpUnclamped(0.2f, 1f, Ease.BackOut(k));
            _outer.X = _inner.X = _x; _outer.Y = _inner.Y = _y; _outer.ScaleX = _outer.ScaleY = _inner.ScaleX = _inner.ScaleY = s;
            _outer.Depth = _inner.Depth = -9000f;
            _outer.Apply(); _inner.Apply();
        }

        public override bool OnEntityRemoved() { _t = 0f; return true; }
    }

    /// <summary>Treasure chest after a boss (L4180): decor 'crate_0' tinted 0xffd628 at depth y-4, plus the pulsing additive glow circle (r 18, 0xffd628) under it.</summary>
    public sealed class ChestVisual : OriginalVisual
    {
        PImage _crate, _glow;
        protected override void OnBind()
        {
            if (_crate == null)
            {
                _crate = Image("crate_0", 0.5f, 0.5f, PBlend.Normal, "Crate");
                _glow = PShape.Ellipse(transform, A, 36f, 36f, 0xffd628, 0.18f, 0f, "Glow"); _glow.Blend = PBlend.Add;
            }
            _crate.Tint = Px.Rgb(0xffd628);
        }
        public override void Tick(float dt)
        {
            if (E == null) return;
            UpdatePos();
            float k = Tri(Fx.Now - BornAt, 0.7f);
            _crate.X = Pos.x; _crate.Y = Pos.y - 4f; _crate.Depth = Pos.y - 4f; _crate.Apply();
            _glow.X = Pos.x; _glow.Y = Pos.y; _glow.Depth = Pos.y - 5f;
            _glow.ScaleX = _glow.ScaleY = Mathf.Lerp(1f, 1.35f, k); _glow.Alpha = Mathf.Lerp(0.18f, 0.05f, k); _glow.Apply();
        }
    }

    /// <summary>Scherbe item shard (L3249): a broken-bottle decor frame (bbroken_N; the original's 'broken_N' does not exist) at (x, y+4), depth y.</summary>
    public sealed class ShardVisual : OriginalVisual
    {
        PImage _img;
        protected override void OnBind() { if (_img == null) _img = Image("bbroken_0", 0.5f, 0.5f, PBlend.Normal, "Sprite"); _img.SetTexture("bbroken_" + Random.Range(0, 3)); }
        public override void Tick(float dt)
        {
            if (E == null) return;
            UpdatePos(); _img.Visible = A.Phase != RunPhase.GameOver;   // startDanceParty clears the shards
            _img.X = Pos.x; _img.Y = Pos.y + 4f; _img.Depth = Pos.y; _img.Apply();
        }
    }
}

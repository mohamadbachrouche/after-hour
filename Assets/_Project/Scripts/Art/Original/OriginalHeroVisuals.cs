using System.Collections.Generic;
using AfterHour.Core;
using AfterHour.Partner;
using AfterHour.Player;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// The player as in the original (L2262-2273, L3989-4015, hurt L3321-3345, abilities L4063-4177): the 32x32 sprite of
    /// the current weapon (never flipped), ground shadow ellipse 20x6 and ring 26x9 at the feet, depth = feet y, hurt tint
    /// + alpha blink, Unkaputtbar blink, weapon-switch squash, dash ghosts, Darkroom / bats / mist alpha, crowdsurf lift
    /// (depth y+40) and the grey game-over tint. The king-of-the-dance-floor ring alternates red / white.
    /// </summary>
    public sealed class PlayerVisual : OriginalVisual
    {
        PImage _body, _shadow, _ring;
        float _hurtUntil, _unbreakUntil, _dashUntil, _batsUntil, _mistT0 = -10f, _squashT0 = -10f, _lastGhost;
        PlayerBody _p;

        protected override void OnBind()
        {
            if (_body == null)
            {
                _shadow = PShape.Ellipse(transform, A, 20f, 6f, 0x0e0e12, 1f, 0f, "Shadow");
                _ring = PShape.Ring(transform, A, 26f, 9f, 0xc8c8d2, 0.9f, 0f, 1, "Ring");
                _body = Image("player_pistol", 0.5f, 0.5f, PBlend.Normal, "Body");
            }
            _p = E as PlayerBody;
            _hurtUntil = _unbreakUntil = _dashUntil = _batsUntil = 0f; _mistT0 = _squashT0 = -10f;
            A.Events.StateFx += OnState; A.Events.DamageDealt += OnDamage; A.Events.CueRaised += OnCue;
        }

        protected override void OnUnbind() { A.Events.StateFx -= OnState; A.Events.DamageDealt -= OnDamage; A.Events.CueRaised -= OnCue; }

        void OnState(SimEntity who, string id, float secs)
        {
            if (who != E) return;
            float now = Fx.Now;
            switch (id)
            {
                case "dash": _dashUntil = now + secs; _lastGhost = -10f; break;
                case "bats": _batsUntil = now + secs; break;
                case "mist": _mistT0 = now; break;
                case "unbreakable": _unbreakUntil = now + 3f; break;
            }
        }

        void OnDamage(SimEntity v, DamageInfo h, float applied) { if (v == E) _hurtUntil = Fx.Now + 0.6f; }   // tint + alpha 0.35, 75 ms yoyo x4
        void OnCue(Cue c, Vector2 at) { if (c == Cue.WeaponSwitch) _squashT0 = Fx.Now; }

        public override void Tick(float dt)
        {
            if (E == null || _p == null) return;
            UpdatePos();
            float now = Fx.Now;
            var info = A.Get<IPlayerInfo>();
            string tex = info != null && info.UsingKatana ? "player_katana" : "player_pistol";
            _body.SetTexture(tex);
            bool surf = _p.Untouchable;
            float feetY = Pos.y + 16f;
            float depth = surf ? Pos.y + 40f : feetY;
            _body.X = Pos.x; _body.Y = Pos.y - Lift; _body.Depth = depth;
            _shadow.X = _ring.X = Pos.x; _shadow.Y = _ring.Y = feetY - 1f;
            _shadow.Depth = feetY - 2f; _ring.Depth = feetY - 1f;

            Color tint = Color.white; float alpha = 1f;
            if (A.Phase == RunPhase.GameOver) tint = Px.Rgb(0x777777);
            if (_p.Hidden) alpha = 0.35f;                                      // Darkroom after a dash
            if (now < _batsUntil) { alpha = 0.55f; tint = Px.Rgb(0x9a6cff); }
            float mt = now - _mistT0; if (mt >= 0f && mt < 0.2f) alpha = Mathf.Lerp(0.3f, 1f, mt / 0.2f);
            if (now < _hurtUntil) { tint = Px.Rgb(0xff5a68); alpha = Mathf.Lerp(1f, 0.35f, Tri(now - (_hurtUntil - 0.6f), 0.075f)); }
            if (now < _unbreakUntil) alpha = Mathf.Lerp(1f, 0.4f, Tri(now - (_unbreakUntil - 3f), 0.15f));
            _body.Tint = tint; _body.Alpha = alpha;
            float sq = now - _squashT0;
            if (sq >= 0f && sq < 0.12f) { float k = Tri(sq, 0.06f); _body.ScaleX = 1f + 0.15f * k; _body.ScaleY = 1f - 0.1f * k; }
            else _body.ScaleX = _body.ScaleY = 1f;
            _shadow.Alpha = 1f; _ring.Alpha = 0.9f;
            bool king = A.Run != null && A.Run.Stats.danceKing;
            _ring.Tint = king ? Px.Rgb(info != null && info.KingRed ? 0xff2234 : 0xffffff) : Px.Rgb(0xc8c8d2);
            _ring.Alpha = king ? 1f : 0.9f;

            if (now < _dashUntil && now - _lastGhost > 0.025f)
            {
                _lastGhost = now;
                var g = Fx.Img(tex, Pos.x, Pos.y, depth - 1f);
                g.Tint = Px.Rgb(0xe61e30); g.Alpha = 0.5f; g.Apply();
                Fx.Tw.Add(0.22f, k => { g.Alpha = 0.5f * (1f - k); g.Apply(); }, () => Fx.Free(g));
            }
            _body.Apply(); _shadow.Apply(); _ring.Apply();
        }
    }

    /// <summary>
    /// The AI partner (not in the original). A MARKED PLACEHOLDER until Philipp draws it: a palette swap of his player_pistol
    /// (cyan), the same shadow, a cyan ring and a small "AI" tag above the head. When the sprite library contains
    /// <c>partner_pistol</c> (or <c>partner_katana</c>) it is used instead without any code change (docs/ART_TODO_PHILIPP.md).
    /// Hurt invulnerability blinks like the player's; a downed partner is hidden until it respawns.
    /// </summary>
    public sealed class PartnerVisual : OriginalVisual
    {
        PImage _body, _shadow, _ring;
        PText _tag;
        PartnerBody _p;
        bool _wasDown; float _upAt = -10f;
        static readonly Dictionary<string, Sprite> _swap = new Dictionary<string, Sprite>();

        protected override void OnBind()
        {
            if (_body == null)
            {
                _shadow = PShape.Ellipse(transform, A, 20f, 6f, 0x0e0e12, 1f, 0f, "Shadow");
                _ring = PShape.Ring(transform, A, 26f, 9f, 0x7fd8ff, 0.9f, 0f, 1, "Ring");
                _body = Image("player_pistol", 0.5f, 0.5f, PBlend.Normal, "Body");
                _tag = PText.Create(transform, A, "AI", Px.Rgb(0x7fd8ff), 0f, 8f, "PlaceholderTag");   // marks the palette-swap placeholder
            }
            _p = E as PartnerBody; _wasDown = false; _upAt = -10f;
        }

        /// <summary>Sprite for the partner: real art if present, else the cyan palette swap of the player sprite.</summary>
        public static Sprite BodySprite(string wantKey, string fallbackKey, out bool real)
        {
            real = OriginalSprites.Has(wantKey);
            if (real) return OriginalSprites.Get(wantKey, 0.5f, 0.5f);
            if (_swap.TryGetValue(fallbackKey, out var s) && s != null) return s;
            var src = OriginalSprites.Texture(fallbackKey);
            if (src == null) return OriginalSprites.Get(fallbackKey, 0.5f, 0.5f);
            var px = src.GetPixels32();
            var o = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "partner_swap" };
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i]; if (c.a == 0) continue;
                Color.RGBToHSV(c, out float h, out float sat, out float v);
                // his palette: shift every hue to cyan, keep his shading
                h = 0.52f; sat = Mathf.Clamp01(sat * 0.9f + 0.1f); v = Mathf.Clamp01(v * 1.05f);
                var n = Color.HSVToRGB(h, sat, v); px[i] = new Color32((byte)(n.r * 255), (byte)(n.g * 255), (byte)(n.b * 255), c.a);
            }
            o.SetPixels32(px); o.Apply(false, true);
            s = Sprite.Create(o, new Rect(0, 0, o.width, o.height), new Vector2(0.5f, 0.5f), Px.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            _swap[fallbackKey] = s; return s;
        }

        public override void Tick(float dt)
        {
            if (E == null || _p == null) return;
            UpdatePos();
            float now = Fx.Now;
            bool down = _p.IsDown;
            if (_wasDown && !down) _upAt = now;
            _wasDown = down;
            bool vis = !down;
            _body.Visible = _shadow.Visible = _ring.Visible = _tag.Visible = vis;
            if (!vis) { _body.Apply(); _shadow.Apply(); _ring.Apply(); _tag.Apply(); return; }
            _body.SetCustomSprite(BodySprite("partner_pistol", "player_pistol", out bool real));
            float feetY = Pos.y + 16f;
            _body.X = Pos.x; _body.Y = Pos.y; _body.Depth = feetY;
            _shadow.X = _ring.X = Pos.x; _shadow.Y = _ring.Y = feetY - 1f; _shadow.Depth = feetY - 2f; _ring.Depth = feetY - 1f;
            float alpha = 1f;
            if (_p.Invulnerable) alpha = Mathf.Lerp(1f, 0.35f, Tri(now, 0.075f));
            float up = now - _upAt; if (up >= 0f && up < 0.3f) alpha = Mathf.Min(alpha, up / 0.3f);
            _body.Alpha = alpha;
            // placeholder tag: a small cyan marker above the head (only while the art is the palette swap)
            _tag.Visible = !real; _tag.X = Pos.x; _tag.Y = Pos.y - 22f; _tag.Depth = feetY + 1f;
            _body.Apply(); _shadow.Apply(); _ring.Apply(); _tag.Apply();
        }
    }
}

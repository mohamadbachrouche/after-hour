using System.Collections.Generic;
using AfterHour.Boss;
using AfterHour.Core;
using AfterHour.UI;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Generic effects of the original (After_Hour.html): hitSpark, floatText damage numbers and notices, blast rings and
    /// sparks, katana arcs, laser, muzzle flash, fog / hypnosis circles, bottle landing marker, subwoofer box, camera flash
    /// and the Strobo-Blendung call into the lights. Listens to arena events only (presentation, never feeds back). Owns the
    /// tween manager and small pools (spark pixels, texts) because the original spawns hundreds of short-lived objects.
    /// Other parts reach it with <c>stage.Get&lt;OriginalFx&gt;()</c>. Line numbers refer to reference/After_Hour.html.
    /// </summary>
    public sealed class OriginalFx : OriginalStage.IPart
    {
        public OriginalStage Stage { get; private set; }
        public Arena A { get; private set; }
        public Transform Root { get; private set; }
        public readonly OriginalTweens Tw = new OriginalTweens();
        /// <summary>Presentation clock in seconds (advances with the stage tick).</summary>
        public float Now { get; private set; }

        readonly Stack<PImage> _imgs = new Stack<PImage>();
        readonly Stack<PText> _texts = new Stack<PText>();
        PGraphics _flash;
        float _flashT, _flashDur;
        const int Cap = 600;

        public void Attach(OriginalStage stage)
        {
            Stage = stage; A = stage.Arena;
            Root = new GameObject("Fx").transform;
            Root.SetParent(stage.transform, false);
            _flash = PGraphics.Create(Root, A, 30000f, PBlend.Normal, "CameraFlash");
            _flash.Visible = false;
            var e = A.Events;
            e.DamageDealt += OnDamage; e.LevelUp += OnLevelUp; e.Message += OnMessage; e.FloatTextRequested += OnFloatText;
            e.SparkRequested += OnSpark; e.MuzzleFlash += OnMuzzle; e.BlastStarted += OnBlast; e.AttackFx += OnAttackFx;
            e.CueRaised += OnCue;
        }

        public void Detach()
        {
            if (A == null || A.Events == null) return;
            var e = A.Events;
            e.DamageDealt -= OnDamage; e.LevelUp -= OnLevelUp; e.Message -= OnMessage; e.FloatTextRequested -= OnFloatText;
            e.SparkRequested -= OnSpark; e.MuzzleFlash -= OnMuzzle; e.BlastStarted -= OnBlast; e.AttackFx -= OnAttackFx;
            e.CueRaised -= OnCue;
        }

        public void Tick(float dt)
        {
            Tw.Paused = A.Phase == RunPhase.Paused;
            if (Tw.Paused) return;
            Now += dt;
            Tw.Tick(dt);
            if (_flash.Visible)
            {
                _flashT += dt;
                float k = Mathf.Clamp01(_flashT / _flashDur);
                _flash.Alpha = 1f - k;
                if (k >= 1f) _flash.Visible = false;
            }
        }

        // ------------------------------------------------------------------ pools
        /// <summary>A pooled image (scene.add.image): reset to defaults, visible.</summary>
        public PImage Img(string key, float x, float y, float depth, float ox = 0.5f, float oy = 0.5f, PBlend blend = PBlend.Normal)
        {
            PImage im;
            if (_imgs.Count > 0) { im = _imgs.Pop(); im.SetOrigin(ox, oy); im.SetTexture(key); }
            else im = PImage.Create(Root, A, key, x, y, ox, oy, depth, "fx");
            im.X = x; im.Y = y; im.Depth = depth; im.ScaleX = im.ScaleY = 1f; im.AngleDeg = 0f; im.Alpha = 1f;
            im.FlipX = im.FlipY = false; im.Visible = true; im.Tint = Color.white; im.Fill = new Color(1, 1, 1, 0); im.Blend = blend;
            im.Apply();
            return im;
        }

        /// <summary>Gives a pooled image back (destroy()).</summary>
        public void Free(PImage im)
        {
            if (im == null) return;
            im.Visible = false; im.Apply();
            if (_imgs.Count < Cap) _imgs.Push(im); else Object.Destroy(im.gameObject);
        }

        /// <summary>Phaser time.delayedCall.</summary>
        public void After(float seconds, System.Action a) => Tw.Add(seconds, null, a);

        // ------------------------------------------------------------------ hitSpark (L3628)
        public void HitSpark(float x, float y, int rgb)
        {
            for (int i = 0; i < 4; i++)
            {
                var p = Img("px", x, y, 15000f); p.Tint = Px.Rgb(rgb);
                float ang = Random.value * Mathf.PI * 2f, s = 6f + Random.value * 8f;
                float tx = x + Mathf.Cos(ang) * s, ty = y + Mathf.Sin(ang) * s;
                Tw.Add(0.2f, k => { p.X = Mathf.Lerp(x, tx, k); p.Y = Mathf.Lerp(y, ty, k); p.Alpha = 1f - k; p.Apply(); }, () => Free(p));
            }
        }

        // ------------------------------------------------------------------ floatText (L3621)
        public void FloatText(float x, float y, string text, int rgb, float delay = 0f) => FloatText(x, y, text, Px.Rgb(rgb), delay);

        public void FloatText(float x, float y, string text, Color color, float delay = 0f)
        {
            PText t = _texts.Count > 0 ? _texts.Pop() : PText.Create(Root, A, text, color, 15000f);
            t.Text = text; t.Color = color; t.X = x; t.Y = y; t.Alpha = 0f; t.Depth = 15000f; t.Visible = true;
            t.Apply();
            // text object exists from the call; with a delay it is created later (delayedCall), so keep it hidden until then
            Tw.Add(0.6f, k => { t.Alpha = 1f - k; t.Y = y - 14f * k; t.Visible = true; t.Apply(); },
                () => { t.Visible = false; t.Apply(); if (_texts.Count < 64) _texts.Push(t); else Object.Destroy(t.gameObject); }, delay);
        }

        // ------------------------------------------------------------------ camera flash
        /// <summary>cameras.main.flash(duration, r, g, b): full-canvas rectangle fading from alpha 1.</summary>
        public void Flash(float seconds, int rgb)
        {
            _flash.Clear().FillStyle(rgb, 1f).FillRect(0, 0, Px.W, Px.H);
            _flash.Alpha = 1f; _flash.Visible = true; _flashT = 0f; _flashDur = Mathf.Max(0.001f, seconds);
        }

        // ------------------------------------------------------------------ damage numbers (L3369, L4319, L3327)
        static string Num(float v) => (Mathf.Round(v * 10f) / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        void OnDamage(SimEntity victim, DamageInfo hit, float applied)
        {
            if (victim == null || applied <= 0f) return;
            var p = victim.Position;
            if (victim is HeroBody)
            {
                if (victim is AfterHour.Player.PlayerBody) FloatText(p.x, p.y - 22f, "-" + Num(applied), 0xff5a68);
                return;
            }
            string t = (hit.IsCrit ? "!" : "-") + Num(applied);
            int col = hit.IsCrit ? 0xffd628 : 0xffffff;
            if (victim is BossBody) FloatText(p.x + Random.Range(-10, 11), p.y - 28f, t, col);
            else FloatText(p.x, p.y - 20f, t, col);
        }

        void OnLevelUp(int lvl)
        {
            var b = A.Get<IPlayerInfo>()?.Body; if (b == null) return;
            FloatText(b.Position.x, b.Position.y - 34f, "LEVEL UP", 0x28e66e);
        }

        static string L(string key, string fallback) { try { if (Loc.Has(key)) return Loc.T(key); } catch { } return fallback; }

        void OnMessage(string key)
        {
            var b = A.Get<IPlayerInfo>()?.Body;
            if (b == null) return;
            var p = b.Position;
            switch (key)
            {
                case "float.dodge": FloatText(p.x, p.y - 22f, L(key, "Ausgewichen"), 0xc4cad6); break;
                case "float.block": FloatText(p.x, p.y - 22f, L(key, "Geblockt"), 0xb05cff); break;
                case "float.unbreakable": FloatText(p.x, p.y - 30f, L(key, "UNKAPUTTBAR"), 0xff3040); break;
                case "float.secondLife": FloatText(p.x, p.y - 30f, L(key, "ZWEITES LEBEN"), 0xb05cff); break;
                case "float.ultReady": FloatText(p.x, p.y - 26f, L(key, "ULT BEREIT"), 0xff5a68); break;
                case "float.poppers": FloatText(p.x, p.y - 34f, L(key, "Poppers"), 0xffd628); break;
                case "boss.intro":
                {
                    var bd = A.Get<BossDirector>();
                    var bp = bd != null && bd.Boss != null ? bd.Boss.Position : A.Config.Boss.home;
                    FloatText(bp.x, bp.y - 30f, A.Config.Boss.displayName.ToUpperInvariant(), 0x7fd8ff);
                    break;
                }
                case "boss.crowd":
                {
                    var bd = A.Get<BossDirector>();
                    var bp = bd != null && bd.Boss != null ? bd.Boss.Position : A.Config.Boss.home;
                    FloatText(bp.x, bp.y - 34f, "CROWD CALL!", 0x28e66e);
                    break;
                }
            }
        }

        void OnFloatText(string key, int amount, Vector2 at, int rgb, float delay)
        {
            string text;
            if (key.StartsWith("ticket:"))
            {
                // Afterhour-Ticket (L2591): "<value> <stat name>" of the free grey upgrade, e.g. "+5 Crit chance %"
                var up = System.Array.Find(A.Config.Economy.upgrades, u => u.id == key.Substring(7));
                text = up == null ? key : AfterHour.UI.UiContext.Signed(EconomyConfig.UpgradeValue(up, 0)) + " " + L("stat." + up.stat, up.stat);
            }
            else { text = L(key, key); if (text.Contains("{0}")) text = string.Format(text, amount); }
            FloatText(at.x, at.y, text, rgb, delay);
        }

        void OnSpark(Vector2 at, int rgb) => HitSpark(at.x, at.y, rgb);

        // ------------------------------------------------------------------ muzzle flash (L3739)
        void OnMuzzle(Vector2 at, float ang)
        {
            float x = at.x + Mathf.Cos(ang) * 3f, y = at.y + Mathf.Sin(ang) * 3f;
            var f = PShape.Ellipse(Root, A, 5f, 5f, 0xffffff, 1f, 14001f, "Muzzle");
            f.X = x; f.Y = y; f.Apply();
            Tw.Add(0.07f, k => { f.Alpha = 1f - k; f.ScaleX = f.ScaleY = 1f + 0.8f * k; f.Apply(); }, () => Object.Destroy(f.gameObject));
        }

        // ------------------------------------------------------------------ blasts (L3637)
        void OnBlast(Vector2 c, float R, float dur, bool big, string kind)
        {
            switch (kind)
            {
                case "fog": Fog(c, R); return;
                case "hypnose": HypnoseRing(c, R, dur); return;
                case "boss_land": BlastFx(c.x, c.y, R, 0x7fd8ff, dur); return;
            }
            Blast(c, R, dur, big);
        }

        public void Blast(Vector2 c, float R, float dur, bool big)
        {
            float cx = c.x, cy = c.y;
            if (big)
            {
                Flash(0.14f, (230 << 16) | (30 << 8) | 48);
                var core = PShape.Ellipse(Root, A, 20f, 20f, 0xffffff, 1f, 14500f, "BlastCore");
                core.Blend = PBlend.Add; core.X = cx; core.Y = cy; core.Apply();
                Tw.Add(0.22f, k => { core.ScaleX = core.ScaleY = 1f + 2f * k; core.Alpha = 1f - k; core.Apply(); }, () => Object.Destroy(core.gameObject));
            }
            var ring = PGraphics.Create(Root, A, 14500f, PBlend.Add, "BlastRing");
            Tw.Add(dur, k =>
            {
                float r = R * (1f - Mathf.Pow(1f - k, 2f));
                ring.Clear();
                ring.LineStyle((big ? 6f : 3f) * (1f - k) + 1f, 0xe61e30, 0.9f * (1f - k)); ring.StrokeEllipse(cx, cy, r * 2f, r * 1.3f);
                ring.LineStyle(2f, 0xff8a94, 0.8f * (1f - k)); ring.StrokeEllipse(cx, cy, r * 1.7f, r * 1.1f);
                ring.FillStyle(0xe61e30, 0.12f * (1f - k)); ring.FillEllipse(cx, cy, r * 2f, r * 1.3f);
            }, () => Object.Destroy(ring.gameObject));
            int n = big ? 32 : 14;
            for (int i = 0; i < n; i++)
            {
                float a = (float)i / n * Mathf.PI * 2f + Random.value * 0.1f;
                var p = Img("px", cx, cy, 14600f, 0.5f, 0.5f, PBlend.Add);
                p.Tint = Px.Rgb(i % 3 != 0 ? 0xe61e30 : 0xffffff);
                float tx = cx + Mathf.Cos(a) * R, ty = cy + Mathf.Sin(a) * R * 0.65f;
                Tw.Add(dur + Random.value * 0.12f, k =>
                {
                    p.X = Mathf.Lerp(cx, tx, k); p.Y = Mathf.Lerp(cy, ty, k); p.Alpha = 1f - k; p.ScaleX = p.ScaleY = Mathf.Lerp(1f, 0.5f, k); p.Apply();
                }, () => Free(p), 0f, Ease.QuadOut);
            }
        }

        /// <summary>blastFx (L4547): an ellipse stroke growing in 300 ms, fading out.</summary>
        public void BlastFx(float x, float y, float R, int rgb, float dur = 0.3f)
        {
            var g = PGraphics.Create(Root, A, 14100f, PBlend.Add, "BlastFx");
            Tw.Add(dur, k => { g.Clear(); g.LineStyle(3f, rgb, 1f - k); g.StrokeEllipse(x, y, R * 2f * k, R * 1.2f * k); }, () => Object.Destroy(g.gameObject));
        }

        // ------------------------------------------------------------------ fog (L3242, L4146)
        void Fog(Vector2 c, float R)
        {
            bool mist = Mathf.Abs(R - A.Config.Abilities.mistRadius) < 0.01f && Mathf.Abs(R - A.Config.Tuning.fogRadius) > 0.01f;
            float rad = mist ? 50f : 55f, alpha = mist ? 0.25f : 0.22f, grow = mist ? 1.2f : 1.15f, dur = mist ? 1.8f : 1.6f;
            float y = mist ? c.y + 6f : c.y;
            var g = PShape.Ellipse(Root, A, rad * 2f, rad * 2f, 0xe8e6ea, alpha, 9000f, "Fog");
            g.X = c.x; g.Y = y; g.Apply();
            Tw.Add(dur, k => { g.Alpha = alpha * (1f - k); g.ScaleX = g.ScaleY = Mathf.Lerp(1f, grow, k); g.Apply(); }, () => Object.Destroy(g.gameObject));
        }

        // ------------------------------------------------------------------ hypnosis ring (L4113)
        void HypnoseRing(Vector2 c, float R, float dur)
        {
            var g = PGraphics.Create(Root, A, 14400f, PBlend.Normal, "HypnoseRing");
            float x = c.x, y = c.y + 6f;
            Tw.Add(dur, k =>
            {
                float r = Mathf.Lerp(10f, R, k);
                g.Clear(); g.FillStyle(0xff6ad5, 0.25f); g.FillCircle(x, y, r); g.LineStyle(2f, 0xff6ad5, 0.9f); g.StrokeCircle(x, y, r);
                g.Alpha = 1f - k;
            }, () => Object.Destroy(g.gameObject));
        }

        // ------------------------------------------------------------------ attack fx
        void OnAttackFx(string id, Vector2 a, Vector2 b)
        {
            switch (id)
            {
                case "katana": Katana(a, b, false); break;
                case "katana_whirl": Katana(a, b, true); break;
                case "laser": Laser(a, b); break;
                case "strobe": Stage.Get<OriginalLights>()?.FlashStrobe(0.25f); break;
                case "bottle_marker": BottleMarker(a, b.x); break;
                case "subwoofer_box": SubwooferBox(a, b.x); break;
                case "subwoofer_pulse": SubwooferPulse(a); break;
            }
        }

        void Katana(Vector2 c, Vector2 dir, bool whirl)
        {
            var t = A.Config.Tuning; var st = A.Run.Stats;
            float r = t.katanaRadius * st.katanaRange;
            float ang = Mathf.Atan2(dir.y, dir.x);
            float width = whirl ? Mathf.PI * 2f : t.katanaArc;
            var g = PGraphics.Create(Root, A, 14000f, PBlend.Normal, "KatanaArc");
            float cx = c.x, cy = c.y + 2f;
            g.LineStyle(4f, 0xe61e30, 0.85f); g.StrokeArc(cx, cy, r + 2f, ang - width / 2f, ang + width / 2f);
            g.LineStyle(2f, 0xffffff, 1f); g.StrokeArc(cx, cy, r - 1f, ang - width / 2f, ang + width / 2f);
            Tw.Add(0.16f, k => g.Alpha = 1f - k, () => Object.Destroy(g.gameObject));
        }

        void Laser(Vector2 from, Vector2 to)
        {
            var g = PGraphics.Create(Root, A, 14500f, PBlend.Normal, "Laser");
            g.LineStyle(3f, 0xff2234, 0.9f); g.LineBetween(from.x, from.y, to.x, to.y);
            g.LineStyle(1f, 0xffffff, 1f); g.LineBetween(from.x, from.y, to.x, to.y);
            Tw.Add(0.25f, k => g.Alpha = 1f - k, () => Object.Destroy(g.gameObject));
        }

        void BottleMarker(Vector2 target, float flight)
        {
            var m = PShape.Ring(Root, A, 6f, 3f, 0xff2234, 0.9f, target.y - 1f, 1, "BottleMarker");
            m.X = target.x; m.Y = target.y; m.Apply();
            Tw.Add(flight, k => { m.ScaleX = m.ScaleY = Mathf.Lerp(1f, 2.4f, k); m.Apply(); }, () => Object.Destroy(m.gameObject));
        }

        PImage _subBox;
        void SubwooferBox(Vector2 at, float life)
        {
            var box = Img("ab_sub", at.x, at.y + 10f, at.y + 10f);
            _subBox = box;
            Tw.Add(life, null, () => { if (_subBox == box) _subBox = null; Free(box); });
        }

        void SubwooferPulse(Vector2 at)
        {
            var box = _subBox; if (box == null) return;
            Tw.Add(0.07f, k => { box.ScaleX = box.ScaleY = Mathf.Lerp(1f, 1.3f, k); box.Apply(); }, () => { box.ScaleX = box.ScaleY = 1f; box.Apply(); }, 0f, null, true);
        }


        // ------------------------------------------------------------------ turnToDust particles (L3417-3430)
        static readonly int[] DustCols = { 0x8a827a, 0xa89f94, 0x6e6760, 0xc2b8aa };

        /// <summary>The 22 dust specks and the dust pile of a dying vampire; (x, y) = its feet (e.y + 16).</summary>
        public void Dust(float x, float y)
        {
            for (int i = 0; i < 22; i++)
            {
                var p = Img("px1", x + Random.Range(-8, 9), y - Random.Range(2, 29), y + 1f);
                p.Tint = Px.Rgb(DustCols[i % 4]); p.ScaleX = p.ScaleY = Random.Range(1, 3); p.Apply();
                float x0 = p.X, y0 = p.Y, x1 = x0 + Random.Range(-10, 11), y1 = y0 - Random.Range(6, 21);
                Tw.Add(Random.Range(500, 901) / 1000f, k => { p.X = Mathf.Lerp(x0, x1, k); p.Y = Mathf.Lerp(y0, y1, k); p.Alpha = 1f - k; p.Apply(); },
                    () => Free(p), Random.Range(0, 201) / 1000f, Ease.SineOut);
            }
            var pile = PShape.Ellipse(Root, A, 14f, 4f, 0x6e6760, 0.8f, y - 1f, "DustPile");
            pile.X = x; pile.Y = y - 1f; pile.Apply();
            Tw.Add(0.9f, k => { pile.Alpha = 0.8f * (1f - k); pile.Apply(); }, () => Object.Destroy(pile.gameObject), 0.6f);
        }

        // ------------------------------------------------------------------ cues
        void OnCue(Cue cue, Vector2 at)
        {
            switch (cue)
            {
                case Cue.BottleShatter:
                    for (int i = 0; i < 8; i++) HitSpark(at.x, at.y - 2f, i % 2 == 1 ? 0x6a4a2a : 0xd8f0e0);
                    break;
                case Cue.EliteSpawn:     // new: a short flash of his sparks where an elite appears
                    for (int i = 0; i < 2; i++) HitSpark(at.x, at.y, 0xffd628);
                    break;
                case Cue.ShieldBreak:    // new: the bubble pops (his blast spark colours)
                    HitSpark(at.x, at.y, 0x7fd8ff); HitSpark(at.x, at.y, 0xffffff);
                    break;
                case Cue.Split:          // new: the splitter bursts
                    HitSpark(at.x, at.y, 0xb05cff); HitSpark(at.x, at.y, 0xb05cff);
                    break;
            }
        }
    }
}

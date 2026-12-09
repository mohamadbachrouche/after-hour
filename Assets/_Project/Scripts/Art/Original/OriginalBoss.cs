using System.Collections.Generic;
using AfterHour.Boss;
using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Count 909 choreography of the original (After_Hour.html ~4222-4636), everything that is not the fighting sprite itself
    /// (that is <see cref="BossVisual"/>): the DJ image at the booth (sway lives in <see cref="OriginalLights"/>, only while the
    /// decor is 'dj'), bossLeavesCoffin (alpha fade 250 ms, move 500 ms Quad.InOut after 300 ms), flashCoffin (L4255), the DJ
    /// hidden while he fights / sleeps in the coffin / stands as stone, the 24 stone specks (L4592), the statue waking again in
    /// endless (continueEndless L4228) and the attack telegraphs: the bass warning ellipse (L4449) and the scratch line (L4505),
    /// removed like clearBossTelegraph as soon as the boss stops fighting. Driven by <c>BossDirector.DecorChanged</c>, cues and
    /// attack-fx events only: presentation, never feeds back.
    /// </summary>
    public sealed class OriginalBoss : OriginalStage.IPart
    {
        OriginalStage _stage; Arena _a; OriginalFx _fx; OriginalClub _club; OriginalLights _lights; BossDirector _dir;
        Transform _root;
        struct Tele { public PGraphics G; public float T0, Dur; public bool Bass; public Vector2 C; }
        readonly List<Tele> _tele = new List<Tele>();
        public BossDecor Decor { get; private set; } = BossDecor.Dj;

        public void Attach(OriginalStage stage)
        {
            _stage = stage; _a = stage.Arena;
            _fx = stage.Get<OriginalFx>(); _club = stage.Get<OriginalClub>(); _lights = stage.Get<OriginalLights>();
            _root = new GameObject("BossFx").transform;
            _root.SetParent(stage.transform, false);
            _dir = _a.Get<BossDirector>();
            _a.Events.AttackFx += OnAttackFx;
            _a.Events.CueRaised += OnCue;
            _a.Events.PhaseChanged += OnPhase;
            if (_dir != null) { _dir.DecorChanged += OnDecor; ShowDecor(_dir.Decor, false); }
        }

        public void Detach()
        {
            if (_a == null || _a.Events == null) return;
            _a.Events.AttackFx -= OnAttackFx; _a.Events.CueRaised -= OnCue; _a.Events.PhaseChanged -= OnPhase;
            if (_dir != null) _dir.DecorChanged -= OnDecor;
        }

        void OnDecor(BossDecor d) => ShowDecor(d, true);

        // ------------------------------------------------------------------ decor states (bossDecor dj | leaving | fight | coffin | stone)
        /// <summary>Shows a decor state (also used by tests and snapshots): DJ image visible / hidden, coffin walk, stone specks.</summary>
        public void ShowDecor(BossDecor d, bool animate)
        {
            Decor = d;
            if (_lights != null) _lights.DjSway = d == BossDecor.Dj;
            var dj = _club != null ? _club.Boss : null;
            if (dj == null) return;
            _fx?.Tw.Kill(this);
            var c = _a.Config.Boss;
            switch (d)
            {
                case BossDecor.Dj:
                    dj.Visible = true; dj.Alpha = 1f; dj.Tint = Color.white; dj.AngleDeg = 0f;
                    dj.X = c.home.x; dj.Y = c.home.y; dj.Apply();
                    break;
                case BossDecor.Leaving:
                    // bossLeavesCoffin: visible, alpha 0 at the coffin, angle 0, tint cleared; fade in 250 ms; walk to the desk (300 ms delay, 500 ms Quad.InOut)
                    dj.Visible = true; dj.Alpha = 0f; dj.Tint = Color.white; dj.AngleDeg = 0f;
                    dj.X = c.coffin.x; dj.Y = c.coffin.y; dj.Apply();
                    if (_fx == null || !animate) { dj.Alpha = 1f; dj.X = c.home.x; dj.Y = c.home.y; dj.Apply(); break; }
                    _fx.Tw.Add(0.25f, k => { dj.Alpha = k; dj.Apply(); }, null, 0f, null, false, 0, this);
                    _fx.Tw.Add(0.5f, k => { dj.X = Mathf.Lerp(c.coffin.x, c.home.x, k); dj.Y = Mathf.Lerp(c.coffin.y, c.home.y, k); dj.Apply(); }, null, 0.3f, Ease.QuadInOut, false, 0, this);
                    break;
                case BossDecor.Fight:
                case BossDecor.Coffin:
                    dj.Visible = false; dj.Apply();
                    break;
                case BossDecor.Stone:
                    dj.Visible = false; dj.Apply();
                    if (animate) StoneSpecks();
                    break;
            }
        }

        // ------------------------------------------------------------------ flashCoffin (L4255)
        public void FlashCoffin()
        {
            if (_fx == null) return;
            var cf = _a.Config.Boss.coffin;
            var g = PGraphics.Create(_root, _a, -5500f, PBlend.Add, "CoffinFlash");
            g.FillStyle(0xff2234, 0.5f).FillRect(cf.x - 11f, cf.y - 26f - 25f, 22f, 50f);     // rectangle(263, 34, 22, 50)
            _fx.Tw.Add(0.5f, k => g.Alpha = 1f - k, () => Object.Destroy(g.gameObject));
        }

        void OnCue(Cue cue, Vector2 at) { if (cue == Cue.BossCoffin) FlashCoffin(); }

        // ------------------------------------------------------------------ stone specks (L4592): 24 grey pixels falling off the statue
        void StoneSpecks()
        {
            var b = _dir != null ? _dir.Boss : null;
            if (b == null || _fx == null) return;
            var p0 = b.Position;
            float depth = p0.y + 24f + 1f;
            for (int k = 0; k < 24; k++)
            {
                float x = p0.x + Random.Range(-16, 17), y = p0.y + Random.Range(-20, 21);
                var p = _fx.Img("px", x, y, depth); p.Tint = Px.Rgb(0x9a9aa2); p.Apply();
                _fx.Tw.Add(0.9f, t => { p.Y = y + 20f * t; p.Alpha = 1f - t; p.Apply(); }, () => _fx.Free(p), k * 0.02f);
            }
        }

        // ------------------------------------------------------------------ endless: the statue wakes (continueEndless L4228)
        void OnPhase(RunPhase from, RunPhase to)
        {
            if (from != RunPhase.Win || _dir == null) return;
            var b = _dir.Boss;
            if (b == null || b.Mode != BossMode.Statue) return;
            var v = _stage.Get<OriginalCharacters>()?.VisualOf(b) as BossVisual;
            if (v == null) return;
            FlashCoffin(); v.FadeStatue();
        }

        // ------------------------------------------------------------------ telegraphs on the boss fx graphics (depth 14100)
        void OnAttackFx(string id, Vector2 a, Vector2 b)
        {
            if (_fx == null) return;
            var cfg = _a.Config.Boss;
            if (id == "bass_warn")
            {
                var g = PGraphics.Create(_root, _a, 14100f, PBlend.Add, "BassWarn");
                _tele.Add(new Tele { G = g, T0 = _fx.Now, Dur = cfg.bassTelegraph, Bass = true, C = a });
            }
            else if (id == "scratch_line")
            {
                var g = PGraphics.Create(_root, _a, 14100f, PBlend.Normal, "ScratchWarn");
                g.LineStyle(3f, 0xe61e30, 0.6f); g.LineBetween(a.x, a.y, b.x, b.y);
                _tele.Add(new Tele { G = g, T0 = _fx.Now, Dur = cfg.scratchTelegraph });
                _fx.Tw.Add(0.1f, k => { if (g != null) g.Alpha = 1f - 0.8f * k; }, null, 0f, null, true, 2, g);   // alpha 0.2, 100 ms, yoyo, repeat 2
            }
        }

        public void Tick(float dt)
        {
            if (_fx == null || _tele.Count == 0) return;
            var boss = _dir != null ? _dir.Boss : null;
            bool fighting = boss != null && boss.Live;
            float now = _fx.Now;
            for (int i = _tele.Count - 1; i >= 0; i--)
            {
                var t = _tele[i];
                float k = (now - t.T0) / Mathf.Max(0.01f, t.Dur);
                if (t.G == null) { _tele.RemoveAt(i); continue; }
                if (k >= 1f || !fighting || _a.Phase == RunPhase.GameOver) { _fx.Tw.Kill(t.G); t.G.Clear(); t.G.Visible = false; Object.Destroy(t.G.gameObject); _tele.RemoveAt(i); continue; }
                if (t.Bass)
                {
                    t.G.Clear();
                    t.G.LineStyle(2f, 0x7fd8ff, 0.4f + 0.4f * Mathf.Abs(Mathf.Sin(k * 12f)));
                    t.G.StrokeEllipse(t.C.x, t.C.y, 70f, 30f);
                }
            }
        }
    }
}

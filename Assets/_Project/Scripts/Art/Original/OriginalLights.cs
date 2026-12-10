using System;
using System.Collections.Generic;
using AfterHour.Core;
using AfterHour.UI;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// The light show of the original club, ported from After_Hour.html: LAMPS (~2154), the beams graphics (ADD, depth
    /// 9000), drawLights (~3490), the 'dark' canvas (renderDark ~3532, here a CPU-drawn 640x360 texture at depth 8500),
    /// setBlackout / switchLights / flashStrobe / bwFlash / dropHit / onBeat (~3563–3620), the per-frame beat logic of
    /// updateFrame (~3905–3945: build-up sub-beats, black/white strobe, boss sway, bar glow), house lights (8400) in the
    /// intermission, bar glow (8450) and the camera flash of the drop. Music comes only from <c>stage.MusicNow</c>; while
    /// it is not Running a fallback clock plays the original arrangement at the run's BPM. The original blacks out on every
    /// 8th beat (BLACKOUT_EVERY); the Unity wave event "blackout" (IWaveInfo.Blackout) additionally keeps the dark layer
    /// on for the whole wave. Presentation only: it listens to the arena and may raise camera shakes.
    /// </summary>
    public sealed class OriginalLights : OriginalStage.IPart
    {
        // ------------------------------------------------------------------ constants of the original
        const int BlackoutEvery = 8;
        const float LampY = 13f, Axis = 323f;
        /// <summary>The strobe rectangle of the original is created with fillAlpha 0, so flashStrobe never shows anything (Phaser multiplies fill and object alpha). Set to 1 to see it.</summary>
        public const float StrobeFillAlpha = 0f;
        /// <summary>updateFrame has <c>const bwOn = false &amp;&amp; …</c>: the black/white strobe is switched off in the original.</summary>
        public const bool BwStrobeEnabled = false;

        struct Lamp { public float x; public bool red; public string pair; public Vector2[] targets; }

        static Vector2[] V(params float[] xy) { var r = new Vector2[xy.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]); return r; }
        static Vector2[] Mirror(Vector2[] p) { var r = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) r[i] = new Vector2(2 * Axis - p[i].x, p[i].y); return r; }

        static readonly Vector2[] Red163 = V(90, 206, 230, 158, 200, 320), Red243 = V(140, 130, 280, 225, 470, 300),
            White203 = V(80, 149, 250, 225, 120, 320), White283 = V(150, 225, 300, 140, 420, 320);
        static readonly Lamp[] Lamps =
        {
            new Lamp { x = 163, red = true,  pair = "r1", targets = Red163 },
            new Lamp { x = 203, red = false, pair = "w1", targets = White203 },
            new Lamp { x = 243, red = true,  pair = "r2", targets = Red243 },
            new Lamp { x = 283, red = false, pair = "w2", targets = White283 },
            new Lamp { x = 323, red = true,  pair = "rc", targets = V(Axis, 149, Axis, 239, Axis, 320) },
            new Lamp { x = 363, red = false, pair = "w2", targets = Mirror(White283) },
            new Lamp { x = 403, red = true,  pair = "r2", targets = Mirror(Red243) },
            new Lamp { x = 443, red = false, pair = "w1", targets = Mirror(White203) },
            new Lamp { x = 483, red = true,  pair = "r1", targets = Mirror(Red163) },
        };

        // ------------------------------------------------------------------ state
        OriginalStage _stage;
        Arena _a;
        PGraphics _beams, _house, _barGlow, _strobe, _bw, _camFlash;
        PImage _dark;
        Texture2D _darkTex;
        float[] _darkA;
        Color32[] _darkPx;
        readonly float[] _cov = new float[Px.W];

        readonly Dictionary<string, int> _lampState = new Dictionary<string, int>();
        readonly Dictionary<string, Vector2> _lampFrom = new Dictionary<string, Vector2>();
        double _sweepStart, _sweepBeats, _allRedUntil = -1;
        long _lastSub = -1, _lastBeat = -1;
        int _lastDropId = -1, _curBuId = -1; long _lastBwStep = -1;
        bool _bwMode, _bwActive, _lightRed = true, _blackout, _houseOn;
        float _clock, _strobeT = 1f, _strobeStart, _bwFlashLeft, _camFlashLeft;
        const float CamFlashDuration = 0.38f, StrobeDuration = 0.07f, BwDelay = 0.045f;
        System.Random _rng;
        OriginalArrangement.Section _sec;
        bool _eventDark;

        /// <summary>True while the dark layer is shown (the vampires' eyes glow then).</summary>
        public bool Blackout => _blackout;
        /// <summary>Test/parity hook: keeps the blackout on for the whole wave.</summary>
        public bool PinBlackout;
        /// <summary>Test/parity hook: draws the dark layer now.</summary>
        public void ForceBlackoutNow() { RenderDark(); SetBlackout(true); }
        public bool LightRed => _lightRed;
        bool _frozen;
        /// <summary>Parity hook: freezes the show on one colour and one target per lamp pair (r1, w1, r2, w2, rc) and suppresses the periodic blackout / drop, so the beams can be compared 1:1 with the web capture.</summary>
        public void PinLamps(bool red, int r1, int w1, int r2, int w2, int rc)
        {
            _lampState["r1"] = r1; _lampState["w1"] = w1; _lampState["r2"] = r2; _lampState["w2"] = w2; _lampState["rc"] = rc;
            _lightRed = red; _sweepBeats = 0; _allRedUntil = -1; _frozen = true; SetBlackout(false);
        }
        /// <summary>Ends <see cref="PinLamps"/> and <see cref="PinBlackout"/>.</summary>
        public void Unpin() { _frozen = false; PinBlackout = false; }
        /// <summary>Beat position of the light clock (music position, or the free-running clock without music); the dance party moves to it.</summary>
        public double BeatPos { get; private set; }
        /// <summary>Raised whenever the blackout turns on/off (the characters show eyes during it).</summary>
        public event Action<bool> BlackoutChanged;
        /// <summary>When false the DJ sways no more (set by <see cref="OriginalBoss"/>: only the decor state 'dj' sways, like bossDecor === 'dj').</summary>
        public bool DjSway = true;

        public void Attach(OriginalStage stage)
        {
            _stage = stage; _a = stage.Arena;
            _rng = new System.Random(unchecked(_a.Seed * 104729 + 0x11C47));
            var root = new GameObject("Lights").transform;
            root.SetParent(stage.transform, false);
            _beams = PGraphics.Create(root, _a, 9000f, PBlend.Add, "Beams");
            foreach (var l in Lamps) _lampState[l.pair] = Between(0, 2);
            _strobe = PGraphics.Create(root, _a, 19000f, PBlend.Add, "Strobe");
            _bw = PGraphics.Create(root, _a, 19500f, PBlend.Normal, "BlackWhite");
            _bw.Alpha = 0f;
            _camFlash = PGraphics.Create(root, _a, 30000f, PBlend.Normal, "CameraFlash");
            _camFlash.Visible = false;
            _house = PGraphics.Create(root, _a, 8400f, PBlend.Normal, "HouseLights");
            _house.FillStyle(0xfff1dc, 0.13f).FillRect(0, 0, Px.W, Px.H);
            _house.Visible = false;
            _barGlow = PGraphics.Create(root, _a, 8450f, PBlend.Add, "BarGlow");
            _barGlow.FillStyle(0xff2234, 0.12f).FillRect(525, 90, 52, 202);       // BAR_ZONE.x0 + 10, y0, 52 x (y1 - y0)
            _barGlow.Visible = false;

            _darkTex = new Texture2D(Px.W, Px.H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "dark" };
            _darkA = new float[Px.W * Px.H];
            _darkPx = new Color32[Px.W * Px.H];
            var spr = Sprite.Create(_darkTex, new Rect(0, 0, Px.W, Px.H), new Vector2(0f, 1f), Px.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            _dark = PImage.Create(root, _a, "px", 0, 0, 0f, 0f, 8500f, "Dark");
            _dark.SetCustomSprite(spr);
            _dark.Visible = false; _dark.Apply();

            _a.Events.PhaseChanged += OnPhase;
            _a.Events.WaveStarted += OnWave;
        }

        public void Detach()
        {
            if (_a != null && _a.Events != null) { _a.Events.PhaseChanged -= OnPhase; _a.Events.WaveStarted -= OnWave; }
            if (_darkTex != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(_darkTex); else UnityEngine.Object.DestroyImmediate(_darkTex); }
        }

        // ------------------------------------------------------------------ random (Phaser.Math.Between)
        int Between(int a, int b) => (int)Math.Floor(_rng.NextDouble() * (b - a + 1) + a);

        // ------------------------------------------------------------------ phase hooks
        void OnPhase(RunPhase from, RunPhase to)
        {
            // enterIntermission / gameOver / win call setBlackout(false); intermission also turns the house lights on
            if (to != RunPhase.Playing) SetBlackout(false);
            if (to == RunPhase.Intermission) { _houseOn = true; _beams.Clear(); }
            else if (to == RunPhase.Title) _houseOn = false;
        }

        void OnWave(int wave)
        {
            _houseOn = false;                                     // startWave: houseLights/barGlow hidden
            var wi = _a.Get<IWaveInfo>();
            _eventDark = wi != null && wi.Blackout;
            if (_eventDark && _lastBeat >= 0) UpdateDark(_lastBeat, _sec.Kind);
        }

        // ------------------------------------------------------------------ per frame (ClubScene.updateFrame)
        public void Tick(float dt)
        {
            _clock += dt;
            var m = _stage.MusicNow;
            double pos;
            if (m.Running) { pos = Math.Max(0.0, m.Beat); _sec = OriginalArrangement.From(m); }
            else
            {
                int bpm = _a.Run != null && _a.Run.BpmPreset > 0 ? _a.Run.BpmPreset : 140;
                pos = _clock * bpm / 60.0; _sec = OriginalArrangement.At(pos);
            }
            BeatPos = pos;
            var phase = _a.Phase;
            bool live = phase == RunPhase.Playing || phase == RunPhase.Intermission || phase == RunPhase.Title || phase == RunPhase.Shop;

            long beat = (long)Math.Floor(pos);
            if (_sec.DropId >= 0 && _sec.DropId != _lastDropId) { _lastDropId = _sec.DropId; DropHit(pos); }
            if (beat != _lastBeat) { _lastBeat = beat; OnBeat(beat, live); }
            // build-up: lights change ever faster (half, then quarter beats)
            bool bu = _sec.Kind == "buildup";
            int div = bu ? (_sec.Prog > 0.8f ? 4 : _sec.Prog > 0.5f ? 2 : 1) : 1;
            long sub = (long)Math.Floor(pos * div);
            if (div > 1 && sub != _lastSub && sub % div != 0)
            {
                SwitchLights(pos, 0);
                if (_blackout && _eventDark) RenderDark();
            }
            _lastSub = sub;
            // each build-up has a 33 % chance of the black/white strobe in its second half
            if (bu && _sec.BuId != _curBuId) { _curBuId = _sec.BuId; _bwMode = _rng.NextDouble() < 0.33; }
            if (!bu) _curBuId = -1;
            bool bwOn = BwStrobeEnabled && _bwMode && bu && _sec.Prog > 0.5f && live;
            if (bwOn)
            {
                _bwActive = true;
                if (sub != _lastBwStep) { _lastBwStep = sub; BwFlash(); }
            }
            else if (_bwActive) { _bwActive = false; _lastBwStep = -1; _bw.Alpha = 0f; }
            double frac = pos * div - Math.Floor(pos * div);

            bool draw = phase == RunPhase.Playing || phase == RunPhase.Title || phase == RunPhase.GameOver;
            if (draw) DrawLights(frac, pos); else _beams.Clear();

            UpdateBoss(beat, frac);
            _house.Visible = _houseOn;
            _barGlow.Visible = _houseOn;
            if (_houseOn) _barGlow.Alpha = (float)(0.6 + 0.4 * (1 - frac));

            // tweens: strobe (alpha → 0 in 70 ms), black/white colour swap, camera flash
            if (_strobeT < 1f)
            {
                _strobeT = Mathf.Min(1f, _strobeT + dt / StrobeDuration);
                _strobe.Alpha = _strobeStart * (1f - _strobeT);
            }
            _strobe.Clear().FillStyle(0xffffff, StrobeFillAlpha).FillRect(0, 0, Px.W, Px.H);
            if (_bwFlashLeft > 0f)
            {
                _bwFlashLeft -= dt;
                if (_bwFlashLeft <= 0f && _bwActive) { SetBw(0x000000, 0.85f); }
            }
            if (_camFlashLeft > 0f)
            {
                _camFlashLeft = Mathf.Max(0f, _camFlashLeft - dt);
                _camFlash.Visible = _camFlashLeft > 0f;
                _camFlash.Alpha = _camFlashLeft / CamFlashDuration;
            }
        }

        // ------------------------------------------------------------------ DJ sway (boss decor 'dj', updateFrame ~3934)
        void UpdateBoss(long beat, double frac)
        {
            var boss = _stage.Get<OriginalClub>()?.Boss;
            if (boss == null || !DjSway || !boss.Visible) return;
            float side = beat % 2 == 0 ? 1f : -1f;
            float s = (float)Math.Sin(frac * Math.PI);
            boss.X = 320f + side * 2f * s;
            boss.Y = 66f + (frac < 0.3 ? 2f : 0f);
            boss.AngleDeg = side * 3f * s;
            boss.Apply();
        }

        // ------------------------------------------------------------------ light logic
        void SetBlackout(bool on)
        {
            if (_blackout == on) return;
            _blackout = on;
            _dark.Visible = on; _dark.Apply();
            BlackoutChanged?.Invoke(on);
        }

        /// <summary>switchLights: swap colour, pick new targets (sweepBeats &gt; 0 = slow pan). Does nothing if the Lights setting is off.</summary>
        void SwitchLights(double pos, double sweepBeats)
        {
            if (!Settings.Lights || _frozen) return;
            _lightRed = !_lightRed;
            var pairs = new List<string>();
            foreach (var l in Lamps) if (l.red == _lightRed && !pairs.Contains(l.pair)) pairs.Add(l.pair);
            foreach (var pair in pairs)
            {
                Lamp? lamp = null;
                foreach (var l in Lamps) if (l.pair == pair && l.x < Axis) { lamp = l; break; }
                if (lamp == null) foreach (var l in Lamps) if (l.pair == pair) { lamp = l; break; }
                _lampFrom[pair] = lamp.Value.targets[_lampState[pair]];
                int next;
                do { next = Between(0, 2); } while (next == _lampState[pair]);
                _lampState[pair] = next;
            }
            _sweepStart = pos; _sweepBeats = sweepBeats;
        }

        /// <summary>flashStrobe(alpha): see <see cref="StrobeFillAlpha"/>; the Strobo-Blendung item calls this.</summary>
        public void FlashStrobe(float alpha)
        {
            _strobeStart = alpha; _strobeT = 0f; _strobe.Alpha = alpha;
        }

        void SetBw(int hex, float alpha)
        {
            _bw.Clear().FillStyle(hex, 1f).FillRect(-20, -20, Px.W + 40, Px.H + 40);
            _bw.Alpha = alpha;
        }

        void BwFlash() { SetBw(0xffffff, 0.8f); _bwFlashLeft = BwDelay; }

        /// <summary>dropHit: big white camera flash, strong shake, all lamps red for 2 beats, blackout off.</summary>
        void DropHit(double pos)
        {
            _camFlash.Clear().FillStyle(0xffffff, 1f).FillRect(-40, -40, Px.W + 80, Px.H + 80);
            _camFlashLeft = CamFlashDuration; _camFlash.Visible = true; _camFlash.Alpha = 1f;
            if (Settings.ScreenShake) _a.Events.RaiseShake(0.014f, 0.38f);
            if (!_frozen) _allRedUntil = pos + 2;
            SetBlackout(false);
        }

        void OnBeat(long beat, bool live)
        {
            string kind = _sec.Kind;
            if (kind == "breakdown") { if (beat % 4 == 0) SwitchLights(beat, 3); }
            else SwitchLights(beat, 0);
            if (Settings.ScreenShake && live && kind != "breakdown")
            {
                float amp = kind == "buildup" ? 0.0018f * (1f + 2.5f * _sec.Prog) : kind == "drop" ? 0.003f : 0.0018f;
                _a.Events.RaiseShake(amp, 0.07f);
            }
            UpdateDark(beat, kind);
        }

        void UpdateDark(long beat, string kind)
        {
            bool wave = _a.Phase == RunPhase.Playing;
            bool dark = wave && (kind == "normal" || kind == "drop") && beat >= _allRedUntil && beat % BlackoutEvery == BlackoutEvery - 1;
            if (_frozen) dark = false;
            if (wave && PinBlackout) dark = true;                              // parity tour: the web capture pins the blackout
            if (wave && _eventDark && beat >= _allRedUntil) dark = true;      // Unity wave event "blackout": dark all wave long
            if (dark) RenderDark();
            SetBlackout(dark);
        }

        // ------------------------------------------------------------------ drawLights (~3490)
        void DrawLights(double frac, double pos)
        {
            var g = _beams;
            g.Clear();
            bool allRed = pos < _allRedUntil;
            bool red = allRed || _lightRed;
            int col = red ? 0xff2234 : 0xffffff;
            float boost = red ? 1.6f : 1f;
            string kind = _sec.Kind;
            float strength = 0.55f + 0.45f * (1f - (float)frac);
            if (kind == "breakdown") strength = 0.45f + 0.1f * (1f - (float)frac);
            else if (kind == "buildup") strength *= 0.7f + 0.5f * _sec.Prog;
            double k = _sweepBeats > 0 ? Math.Min(1.0, Math.Max(0.0, (pos - _sweepStart) / _sweepBeats)) : 1.0;
            float ease = (float)(k * k * (3 - 2 * k));
            float[,] widths = { { 26, 0.07f }, { 18, 0.08f }, { 10, 0.1f } };
            float[,] radii = { { 30, 0.1f }, { 20, 0.12f }, { 11, 0.16f } };
            foreach (var lamp in Lamps)
            {
                if (!allRed && lamp.red != _lightRed) continue;
                var t = lamp.targets[_lampState[lamp.pair]];
                float tx = t.x, ty = t.y;
                if (_lampFrom.TryGetValue(lamp.pair, out var from) && ease < 1f)
                {
                    float fx = lamp.x < Axis ? from.x : 2 * Axis - from.x, fy = from.y;
                    tx = fx + (t.x - fx) * ease; ty = fy + (t.y - fy) * ease;
                }
                float ang = Mathf.Atan2(ty - LampY, tx - lamp.x);
                float nx = -Mathf.Sin(ang), ny = Mathf.Cos(ang);
                for (int i = 0; i < 3; i++)
                {
                    float wid = widths[i, 0], a = widths[i, 1];
                    g.FillStyle(col, a * strength * boost);
                    g.FillPoints(new[]
                    {
                        new Vector2(lamp.x + nx * 2, LampY + ny * 2), new Vector2(tx + nx * wid, ty + ny * wid * 0.55f),
                        new Vector2(tx - nx * wid, ty - ny * wid * 0.55f), new Vector2(lamp.x - nx * 2, LampY - ny * 2),
                    });
                }
                for (int i = 0; i < 3; i++)
                {
                    float rx = radii[i, 0], a = radii[i, 1];
                    g.FillStyle(col, a * strength * boost);
                    g.FillEllipse(tx, ty, rx * 2, rx * 1.1f, 32);
                }
                g.FillStyle(col, 0.9f);
                g.FillCircle(lamp.x, 11, 3);
            }
        }

        // ------------------------------------------------------------------ renderDark (~3532)
        /// <summary>Black layer (alpha 0.95) with the beams of the current colour cut out (canvas destination-out), as a CPU texture.</summary>
        void RenderDark()
        {
            for (int i = 0; i < _darkA.Length; i++) _darkA[i] = 0.95f;
            foreach (var lamp in Lamps)
            {
                if (lamp.red != _lightRed) continue;
                var t = lamp.targets[_lampState[lamp.pair]];
                float tx = t.x, ty = t.y;
                float ang = Mathf.Atan2(ty - LampY, tx - lamp.x);
                float nx = -Mathf.Sin(ang), ny = Mathf.Cos(ang);
                float[] wids = { 30, 20 }, alphas = { 0.45f, 1f };
                for (int i = 0; i < 2; i++)
                {
                    float wid = wids[i], a = alphas[i];
                    var q = new[]
                    {
                        new Vector2(lamp.x + nx * 2, LampY + ny * 2), new Vector2(tx + nx * wid, ty + ny * wid * 0.55f),
                        new Vector2(tx - nx * wid, ty - ny * wid * 0.55f), new Vector2(lamp.x - nx * 2, LampY - ny * 2),
                    };
                    CutPolygon(q, a);
                    CutEllipse(tx, ty, wid + 4, (wid + 4) * 0.55f, a);
                }
            }
            for (int y = 0; y < Px.H; y++)
            {
                int row = (Px.H - 1 - y) * Px.W;
                for (int x = 0; x < Px.W; x++)
                    _darkPx[row + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(Mathf.Clamp01(_darkA[y * Px.W + x]) * 255f));
            }
            _darkTex.SetPixels32(_darkPx);
            _darkTex.Apply(false);
        }

        const int Sub = 4;

        /// <summary>destination-out of a convex polygon with alpha a: dst *= 1 - a * coverage (4 sub-rows, exact horizontal coverage).</summary>
        void CutPolygon(Vector2[] p, float a)
        {
            float ymin = float.MaxValue, ymax = float.MinValue;
            foreach (var v in p) { ymin = Mathf.Min(ymin, v.y); ymax = Mathf.Max(ymax, v.y); }
            for (int y = Mathf.Max(0, Mathf.FloorToInt(ymin)); y <= Mathf.Min(Px.H - 1, Mathf.CeilToInt(ymax)); y++)
            {
                int x0 = Px.W, x1 = -1;
                for (int s = 0; s < Sub; s++)
                {
                    float sy = y + (s + 0.5f) / Sub, l = float.MaxValue, r = float.MinValue;
                    for (int e = 0; e < p.Length; e++)
                    {
                        var u = p[e]; var w = p[(e + 1) % p.Length];
                        if ((u.y <= sy && w.y > sy) || (w.y <= sy && u.y > sy))
                        {
                            float x = u.x + (sy - u.y) / (w.y - u.y) * (w.x - u.x);
                            l = Mathf.Min(l, x); r = Mathf.Max(r, x);
                        }
                    }
                    AddSpan(l, r, ref x0, ref x1);
                }
                ApplyRow(y, x0, x1, a);
            }
        }

        void CutEllipse(float cx, float cy, float rx, float ry, float a)
        {
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - ry)); y <= Mathf.Min(Px.H - 1, Mathf.CeilToInt(cy + ry)); y++)
            {
                int x0 = Px.W, x1 = -1;
                for (int s = 0; s < Sub; s++)
                {
                    float sy = y + (s + 0.5f) / Sub, d = (sy - cy) / ry;
                    if (d * d >= 1f) continue;
                    float h = rx * Mathf.Sqrt(1f - d * d);
                    AddSpan(cx - h, cx + h, ref x0, ref x1);
                }
                ApplyRow(y, x0, x1, a);
            }
        }

        void AddSpan(float l, float r, ref int x0, ref int x1)
        {
            if (r <= l || r <= 0f || l >= Px.W) return;
            int a = Mathf.Max(0, Mathf.FloorToInt(l)), b = Mathf.Min(Px.W - 1, Mathf.CeilToInt(r) - 1);
            for (int x = a; x <= b; x++) _cov[x] += (Mathf.Min(r, x + 1) - Mathf.Max(l, x)) / Sub;
            x0 = Mathf.Min(x0, a); x1 = Mathf.Max(x1, b);
        }

        void ApplyRow(int y, int x0, int x1, float a)
        {
            for (int x = x0; x <= x1; x++)
            {
                _darkA[y * Px.W + x] *= 1f - a * Mathf.Min(1f, _cov[x]);
                _cov[x] = 0f;
            }
        }
    }
}

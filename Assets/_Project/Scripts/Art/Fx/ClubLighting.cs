using AfterHour.Audio;
using AfterHour.Core;
using AfterHour.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// The club light rig, ported from drawLights / switchLights / onBeat of the original: nine moving
    /// spot lights hanging at <c>Config.Arena.lampX</c> (red / white pairs sweeping between three targets on
    /// every beat, faster in build-ups, all red after a drop), each with a fake volumetric cone and a floor
    /// glow; three coloured fill lights, neon floor strips, white strobe flashes, blackout beats (only
    /// the red lamps cut through the dark, <see cref="ClubLightingState.Blackout"/> tells the character art to
    /// glow the vampire eyes) and warm house lights in intermission / shop. Settings.Lights off = calm static
    /// lighting. At most 9 lamp + 3 fill lights exist and never more than ~8 are on at once (URP forward limit).
    /// Presentation only: it listens to arena events and the music clock and never feeds back.
    /// </summary>
    public sealed class ClubLighting : MonoBehaviour
    {
        // ---- look (tuned in the build, see docs) -----------------------------------------------------
        const float LampHeight = 4.6f, SpotBase = 150f, SpotAngle = 34f, SpotInner = 12f, SpotRange = 34f;
        const float FogDensity = 0.006f, FillBase = 55f, FillRange = 18f;
        static readonly Color Red = new Color(1f, 0.04f, 0.07f), White = new Color(0.82f, 0.9f, 1f);
        static readonly Color ClubSun = new Color(0.72f, 0.8f, 1f), HouseSun = new Color(1f, 0.86f, 0.68f);     // cold top light keeps the play area readable
        static readonly Color ClubAmb = new Color(0.2f, 0.22f, 0.3f), HouseAmb = new Color(0.58f, 0.48f, 0.40f);
        const float ClubSunI = 0.6f, HouseSunI = 1.3f, BreakdownK = 0.4f;
        const int BlackoutEvery = 8;                       // TODO(config) BLACKOUT_EVERY of the original

        // target tables of the original (sim px), per pair: r1, w1, r2, w2, rc; right lamps mirror around axis
        static readonly Vector2[][] PairTargets =
        {
            new[] { new Vector2(90, 206), new Vector2(230, 158), new Vector2(200, 320) },
            new[] { new Vector2(80, 149), new Vector2(250, 225), new Vector2(120, 320) },
            new[] { new Vector2(140, 130), new Vector2(280, 225), new Vector2(470, 300) },
            new[] { new Vector2(150, 225), new Vector2(300, 140), new Vector2(420, 320) },
            new[] { new Vector2(323, 149), new Vector2(323, 239), new Vector2(323, 320) },
        };
        static readonly int[] PairOf = { 0, 1, 2, 3, 4, 3, 2, 1, 0 };

        sealed class Lamp
        {
            public int Pair; public bool Red, Mirror; public float X, Level;
            public Light Spot; public Transform Bulb, Pool; public MeshRenderer[] Cones = new MeshRenderer[2];
            public Material[] ConeMats = new Material[2]; public Material PoolMat, BulbMat;
            public MeshRenderer PoolR, BulbR;
        }

        sealed class Fill { public Light L; public Color C; public float Phase; public float Level; }

        Arena _arena; Transform _cam; ClubLightingState _state;
        AudioDirector _audio; AfterHour.UI.GameRoot _root;
        Lamp[] _lamps; Fill[] _fills; MeshRenderer[] _neon; Material[] _neonMats;
        Light _sun;
        readonly int[] _lampState = new int[5]; readonly Vector2[] _from = new Vector2[5]; readonly bool[] _hasFrom = new bool[5];
        bool _lightRed = true;
        float _sweepStart, _sweepDur;
        int _beat; float _lastBeatTime, _lastRealBeat = -100f, _beatDur = 0.4286f;
        float _allRedUntil, _strobe, _house, _dark; bool _darkBeat;
        int _lastSub;
        float _axis, _lampY;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public void Attach(Arena arena, CameraRig rig, ClubLightingState state)
        {
            _arena = arena; _state = state;
            _cam = rig != null && rig.Camera != null ? rig.Camera.transform : null;
            _root = GetComponentInParent<AfterHour.UI.GameRoot>();
            var cfg = arena.Config.Arena;
            _axis = cfg.axis; _lampY = cfg.lampY;
            FindSun();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = FogDensity;   // warehouse haze
            RenderSettings.fogColor = new Color(0.06f, 0.07f, 0.09f);
            BuildLamps(cfg);
            BuildFills();
            BuildNeon(cfg);
            for (int i = 0; i < _lampState.Length; i++) _lampState[i] = i % 3;
            arena.Events.BeatTick += OnBeatEvent;
            arena.Events.DropTick += OnDrop;
            arena.Events.AttackFx += OnAttackFx;
            arena.Events.PhaseChanged += OnPhase;
        }

        void OnDestroy()
        {
            if (_arena == null || _arena.Events == null) return;
            _arena.Events.BeatTick -= OnBeatEvent; _arena.Events.DropTick -= OnDrop;
            _arena.Events.AttackFx -= OnAttackFx; _arena.Events.PhaseChanged -= OnPhase;
        }

        // ------------------------------------------------------------------ construction
        void FindSun()
        {
            _sun = RenderSettings.sun;
            if (_sun == null)
            {
                var all = FindObjectsByType<Light>(FindObjectsSortMode.None);       // presentation-only, scene key light
                for (int i = 0; i < all.Length; i++) if (all[i].type == LightType.Directional) { _sun = all[i]; break; }
            }
            if (_sun == null)
            {
                var go = new GameObject("ClubKeyLight"); go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
                _sun = go.AddComponent<Light>(); _sun.type = LightType.Directional;
            }
            RenderSettings.sun = _sun;
        }

        void BuildLamps(ArenaConfig cfg)
        {
            var xs = cfg.lampX;
            int n = Mathf.Min(xs.Length, PairOf.Length);
            _lamps = new Lamp[n];
            var root = new GameObject("Lamps").transform; root.SetParent(transform, false);
            for (int i = 0; i < n; i++)
            {
                var l = new Lamp { Pair = PairOf[i], Red = i % 2 == 0, X = xs[i], Mirror = xs[i] > cfg.axis + 0.5f };
                var go = new GameObject("Lamp" + i); go.transform.SetParent(root, false);
                l.Spot = go.AddComponent<Light>();
                l.Spot.type = LightType.Spot; l.Spot.spotAngle = SpotAngle; l.Spot.innerSpotAngle = SpotInner; l.Spot.range = SpotRange;
                l.Spot.shadows = LightShadows.None; l.Spot.intensity = 0f; l.Spot.enabled = false;
                for (int c = 0; c < 2; c++)
                {
                    l.ConeMats[c] = FxAssets.Clone(true, null);
                    l.Cones[c] = FxAssets.MakeMeshObject("Cone" + c, go.transform, FxAssets.Cone, l.ConeMats[c]);
                    l.Cones[c].enabled = false;
                }
                l.PoolMat = FxAssets.Clone(true, FxAssets.Soft);
                l.PoolR = FxAssets.MakeMeshObject("Pool", root, FxAssets.Quad, l.PoolMat); l.Pool = l.PoolR.transform; l.PoolR.enabled = false;
                l.BulbMat = FxAssets.Clone(true, FxAssets.Soft);
                l.BulbR = FxAssets.MakeMeshObject("Bulb", root, FxAssets.Quad, l.BulbMat); l.Bulb = l.BulbR.transform;
                l.Bulb.localScale = new Vector3(1.1f, 1f, 1.1f);
                l.Bulb.position = _arena.ToWorld(new Vector2(l.X, _lampY), LampHeight);
                _lamps[i] = l;
            }
        }

        void BuildFills()
        {
            var cols = new[] { new Color(1f, 0.08f, 0.1f), new Color(0.75f, 0.85f, 1f), new Color(0.2f, 0.25f, 0.9f) };
            var pos = new[] { new Vector2(110, 235), new Vector2(530, 235), new Vector2(320, 315) };
            _fills = new Fill[3];
            var root = new GameObject("Fills").transform; root.SetParent(transform, false);
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Fill" + i); go.transform.SetParent(root, false);
                go.transform.position = _arena.ToWorld(pos[i], 3.2f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.range = FillRange; l.color = cols[i]; l.shadows = LightShadows.None; l.intensity = 0f;
                _fills[i] = new Fill { L = l, C = cols[i], Phase = i * 0.33f };
            }
        }

        void BuildNeon(ArenaConfig cfg)
        {
            // glowing strips along the four floor edges
            const float inset = 16f;
            var tex = FxAssets.Streak;
            _neon = new MeshRenderer[4]; _neonMats = new Material[4];
            var root = new GameObject("Neon").transform; root.SetParent(transform, false);
            float w = cfg.width, h = cfg.height, s = _arena.WorldScale, thick = 0.5f;
            var centres = new[] { new Vector2(w * 0.5f, 38f), new Vector2(w * 0.5f, h - 18f), new Vector2(inset + 4f, h * 0.5f + 10f), new Vector2(w - inset - 4f, h * 0.5f + 10f) };
            var lens = new[] { (w - inset * 2f) * s, (w - inset * 2f) * s, (h - 70f) * s, (h - 70f) * s };
            for (int i = 0; i < 4; i++)
            {
                _neonMats[i] = FxAssets.Clone(true, tex);
                _neon[i] = FxAssets.MakeMeshObject("Strip" + i, root, FxAssets.Quad, _neonMats[i]);
                var t = _neon[i].transform;
                t.position = _arena.ToWorld(centres[i], 0.05f);
                t.rotation = Quaternion.Euler(0f, i < 2 ? 0f : 90f, 0f);
                t.localScale = new Vector3(lens[i], 1f, thick);
            }
        }

        // ------------------------------------------------------------------ events
        void OnPhase(RunPhase a, RunPhase b) { if (b != RunPhase.Playing) _darkBeat = false; }

        void OnAttackFx(string id, Vector2 a, Vector2 b) { if (id == "strobe" && Settings.Lights) _strobe = Mathf.Max(_strobe, 0.35f); }

        void OnDrop()
        {
            _allRedUntil = Time.time + 2f * _beatDur;
            _darkBeat = false;
            if (Settings.Lights) _strobe = 1f;
        }

        void OnBeatEvent()
        {
            float now = Time.time;
            if (_lastRealBeat > 0f)
            {
                float d = now - _lastRealBeat;
                if (d > 0.2f && d < 1.5f) _beatDur = Mathf.Lerp(_beatDur, d, 0.5f);
            }
            _lastRealBeat = now;
            OnBeat();
        }

        SectionInfo Section() { var a = Audio; return a != null ? a.CurrentSection : default; }

        AudioDirector Audio
        {
            get
            {
                if (_audio == null && _root != null) _audio = _root.Audio;
                return _audio;
            }
        }

        void OnBeat()
        {
            _beat++; _lastBeatTime = Time.time;
            var sec = Section();
            var kind = sec.Kind;
            // cold white strobe on the beat (max ~2.5 Hz): build-ups get stronger towards the drop, drops flash on every beat
            if (Settings.Lights && _arena.Phase == RunPhase.Playing)
            {
                if (kind == SectionKind.Buildup && sec.Progress > 0.35f) _strobe = Mathf.Max(_strobe, 0.15f + 0.4f * sec.Progress);
                else if (kind == SectionKind.Drop) _strobe = Mathf.Max(_strobe, 0.45f);
            }
            if (kind == SectionKind.Breakdown) { if (_beat % 4 == 0) SwitchLights(3f * _beatDur); }
            else SwitchLights(0f);
            var wave = _arena.Get<IWaveInfo>();
            _darkBeat = wave != null && wave.Blackout && _arena.Phase == RunPhase.Playing
                && (kind == SectionKind.Normal || kind == SectionKind.Drop || kind == SectionKind.Intro)
                && Time.time >= _allRedUntil && _beat % BlackoutEvery == BlackoutEvery - 1;
        }

        void SwitchLights(float sweepSeconds)
        {
            if (!Settings.Lights) return;
            _lightRed = !_lightRed;
            for (int p = 0; p < 5; p++)
            {
                bool redPair = p == 0 || p == 2 || p == 4;
                if (redPair != _lightRed) continue;
                _from[p] = PairTargets[p][_lampState[p]]; _hasFrom[p] = true;
                int next; do { next = Random.Range(0, 3); } while (next == _lampState[p]);
                _lampState[p] = next;
            }
            _sweepStart = Time.time; _sweepDur = Mathf.Max(0.12f, sweepSeconds);
        }

        Vector2 TargetOf(Lamp l, float ease)
        {
            var cur = PairTargets[l.Pair][_lampState[l.Pair]];
            if (_hasFrom[l.Pair] && ease < 1f) cur = Vector2.LerpUnclamped(_from[l.Pair], cur, ease);
            if (l.Mirror) cur.x = 2f * _axis - cur.x;
            return cur;
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            if (_arena == null || _lamps == null) return;
            float dt = Time.unscaledDeltaTime, now = Time.time;
            bool lights = Settings.Lights;
            if (now - _lastRealBeat > 2f && now - _lastBeatTime >= _beatDur) OnBeat();       // no music clock: keep the club alive
            float frac = Mathf.Clamp01((now - _lastBeatTime) / _beatDur);
            var sec = Section();
            var kind = sec.Kind;

            // build-up: faster light changes (half, then quarter beats)
            if (lights && kind == SectionKind.Buildup)
            {
                int div = sec.Progress > 0.8f ? 4 : sec.Progress > 0.5f ? 2 : 1;
                int sub = Mathf.FloorToInt((_beat + frac) * div);
                if (div > 1 && sub != _lastSub && sub % div != 0) SwitchLights(0f);
                _lastSub = sub;
            }

            float strength = 0.55f + 0.45f * (1f - frac);
            if (kind == SectionKind.Breakdown) strength = 0.45f + 0.1f * (1f - frac);
            else if (kind == SectionKind.Buildup) strength *= 0.7f + 0.5f * sec.Progress;
            if (!lights) strength = 0.7f;

            var ph = _arena.Phase;
            bool houseT = ph == RunPhase.Intermission || ph == RunPhase.Shop || ph == RunPhase.Chest;
            bool darkT = _darkBeat && ph == RunPhase.Playing;
            bool allRed = lights && now < _allRedUntil;
            _house = Mathf.MoveTowards(_house, houseT ? 1f : 0f, dt * 2.5f);
            _dark = Mathf.MoveTowards(_dark, darkT ? (lights ? 1f : 0.35f) : 0f, dt * (darkT ? 18f : 6f));
            _strobe = Mathf.MoveTowards(_strobe, 0f, dt / 0.12f);

            float k = _sweepDur > 0f ? Mathf.Clamp01((now - _sweepStart) / _sweepDur) : 1f;
            float ease = k * k * (3f - 2f * k);

            for (int i = 0; i < _lamps.Length; i++)
            {
                var l = _lamps[i];
                bool on;
                if (!lights) on = !houseT;
                else if (houseT) on = false;
                else on = allRed || l.Red == _lightRed;
                if (lights && !houseT && kind == SectionKind.Breakdown) on = i == _lamps.Length / 2;       // breakdown: a single beam
                if (darkT && lights) on = l.Red == _lightRed && _lightRed;
                l.Level = Mathf.MoveTowards(l.Level, on ? 1f : 0f, dt * 14f);
                bool vis = l.Level > 0.01f;
                if (l.Spot.enabled != vis) l.Spot.enabled = vis;
                l.PoolR.enabled = vis; l.Cones[0].enabled = vis; l.Cones[1].enabled = vis;
                var col = l.Red ? Red : White;
                float boost = l.Red ? 1.6f : 1f;
                var lampPos = _arena.ToWorld(new Vector2(l.X, _lampY), LampHeight);
                // bulb (always visible, dim when its lamp is off)
                l.BulbMat.SetColor(ColorId, new Color(col.r, col.g, col.b, 0.25f + 0.65f * l.Level));
                l.Bulb.rotation = _cam != null ? _cam.rotation * Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                if (!vis) continue;
                var t = TargetOf(l, lights ? ease : 1f);
                var tw = _arena.ToWorld(t, 0f);
                var dir = tw - lampPos;
                l.Spot.transform.SetPositionAndRotation(lampPos, Quaternion.LookRotation(dir, Vector3.up));
                l.Spot.color = col;
                l.Spot.intensity = SpotBase * l.Level * strength * (l.Red ? 1.25f : 1f);
                float len = dir.magnitude;
                for (int c = 0; c < 2; c++)
                {
                    float rad = c == 0 ? 1.1f : 0.6f, a = (c == 0 ? 0.075f : 0.1f) * strength * boost * l.Level;
                    var ct = l.Cones[c].transform;
                    ct.localPosition = Vector3.zero; ct.localRotation = Quaternion.identity;
                    ct.localScale = new Vector3(rad, rad, len);
                    l.ConeMats[c].SetColor(ColorId, new Color(col.r, col.g, col.b, a));
                }
                l.Pool.position = tw + Vector3.up * 0.04f;
                l.Pool.localScale = new Vector3(4.2f, 1f, 4.2f * 0.58f);
                l.PoolMat.SetColor(ColorId, new Color(col.r, col.g, col.b, 0.38f * strength * boost * l.Level));
            }

            // fill lights + neon: magenta / cyan / purple, pulsing on the beat
            float fillT = houseT ? 0.25f : (1f - _dark) * (kind == SectionKind.Breakdown ? 0.35f : 1f);
            if (!lights) fillT *= 0.7f;
            float pulse = lights ? 0.65f + 0.35f * (1f - frac) : 0.8f;
            for (int i = 0; i < _fills.Length; i++)
            {
                var f = _fills[i];
                f.Level = Mathf.MoveTowards(f.Level, fillT, dt * 6f);
                f.L.enabled = f.Level > 0.01f;
                f.L.intensity = FillBase * f.Level * pulse * (allRed && i != 1 ? 1.5f : 1f);
            }
            float neonA = (0.25f + 0.2f * (1f - frac)) * (1f - _dark * 0.95f) * (1f - _house * 0.6f);
            for (int i = 0; i < _neon.Length; i++)
            {
                var c = (i + (_beat >> 2)) % 2 == 0 ? new Color(1f, 0.06f, 0.08f) : new Color(0.55f, 0.62f, 0.75f);
                c.a = neonA;
                _neonMats[i].SetColor(ColorId, c);
            }

            // key light + ambient: club <-> house, dark beats, strobe
            float sectionK = kind == SectionKind.Breakdown ? BreakdownK : kind == SectionKind.Buildup ? 0.9f + 0.3f * sec.Progress : 1f;
            float sunI = Mathf.Lerp(ClubSunI * sectionK, HouseSunI, _house);
            var sunC = Color.Lerp(ClubSun, HouseSun, _house);
            var amb = Color.Lerp(ClubAmb * sectionK, HouseAmb, _house);
            sunI *= 1f - 0.94f * _dark; amb *= 1f - 0.9f * _dark;
            sunI += _strobe * 2.4f; amb += Color.white * (_strobe * 0.45f);
            _sun.intensity = sunI; _sun.color = sunC; RenderSettings.ambientLight = amb;

            _state.Blackout = _dark > 0.5f; _state.Darkness = _dark; _state.HouseLights = houseT; _state.Strobe = _strobe; _state.AllRed = allRed;
        }
    }
}

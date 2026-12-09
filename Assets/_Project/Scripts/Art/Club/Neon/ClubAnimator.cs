using AfterHour.Core;
using UnityEngine;

namespace AfterHour.Art.Club.Neon
{
    /// <summary>
    /// Brings the club to life. Listens to <c>BeatTick</c>/<c>DropTick</c> (and free-runs at 130 BPM when no
    /// music clock ticks, e.g. on the title screen) to animate the LED dance floor texture, the DJ stage LED strip,
    /// the equaliser wall, the wall lamp beams and fog puffs; flashes EXIT signs on <c>AttackFx "exit_flash"</c>;
    /// and lights the bar in Intermission/Shop. Presentation only: it reads events and never touches the simulation.
    /// Neon theme: frozen copy of this file as it was in the overnight build (commit 027b323), selected by
    /// <see cref="AfterHour.Core.ThemePrefs"/>. Keep it unchanged so the original look stays available.
    /// </summary>
    public sealed class ClubAnimator : MonoBehaviour
    {
        // ---- wiring (filled by ClubBuilder)
        public Arena Arena;
        public Transform CameraTransform;
        public Texture2D TileTex, LedTex, EqTex;
        public int TilesX, TilesY;
        public Material[] ExitSign, ExitGlow;
        public Vector2[] ExitPos;
        public Material LampA, LampB, BarGlow, BarSign;
        public Transform[] Puffs; public Renderer[] PuffRenderers; public Vector3 PuffOrigin, PuffDir;

        // ---- tuning
        const float TileIdle = 0.10f, TileLit = 0.5f, TextureHz = 22f, FreeBeat = 0.4615f;
        static readonly Color[] Pal =
        {
            new Color(1f, 0.12f, 0.62f), new Color(0.1f, 0.85f, 1f), new Color(0.55f, 0.2f, 1f), new Color(0.15f, 0.35f, 1f),
        };

        // dance floor avoids purple/cyan/white so vampires, hero and partner stay readable on it
        static readonly Color[] TilePal =
        {
            new Color(1f, 0.12f, 0.55f), new Color(0.1f, 0.35f, 1f), new Color(0.05f, 0.85f, 0.6f), new Color(1f, 0.55f, 0.1f),
        };

        float _lastBeat = -10f, _lastDrop = -10f, _nextTex, _bar, _barTarget;
        int _beat;
        float[] _flash;
        float[] _eq = new float[32], _eqTarget = new float[32];
        Color32[] _tilePx, _ledPx, _eqPx;
        MaterialPropertyBlock _mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Start()
        {
            _flash = new float[ExitSign != null ? ExitSign.Length : 0];
            _tilePx = new Color32[TilesX * TilesY]; _ledPx = new Color32[LedTex.width]; _eqPx = new Color32[EqTex.width * EqTex.height];
            _mpb = new MaterialPropertyBlock();
            if (Arena == null) return;
            Arena.Events.BeatTick += OnBeat; Arena.Events.DropTick += OnDrop;
            Arena.Events.AttackFx += OnFx; Arena.Events.PhaseChanged += OnPhase;
            _barTarget = IsShopPhase(Arena.Phase) ? 1f : 0f; _bar = _barTarget;
        }

        void OnDestroy()
        {
            if (Arena != null && Arena.Events != null)
            {
                Arena.Events.BeatTick -= OnBeat; Arena.Events.DropTick -= OnDrop;
                Arena.Events.AttackFx -= OnFx; Arena.Events.PhaseChanged -= OnPhase;
            }
            if (TileTex != null) Destroy(TileTex);
            if (LedTex != null) Destroy(LedTex);
            if (EqTex != null) Destroy(EqTex);
        }

        static bool IsShopPhase(RunPhase p) => p == RunPhase.Intermission || p == RunPhase.Shop;

        void OnBeat() { RegisterBeat(); }
        void OnDrop() { _lastDrop = Time.time; }
        void OnPhase(RunPhase from, RunPhase to) { _barTarget = IsShopPhase(to) ? 1f : 0f; }

        void OnFx(string id, Vector2 from, Vector2 to)
        {
            if (id != "exit_flash" || ExitPos == null) return;
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < ExitPos.Length; i++) { float d = (ExitPos[i] - from).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            if (best < _flash.Length) _flash[best] = 0.9f;
        }

        void RegisterBeat()
        {
            _lastBeat = Time.time; _beat++;
            for (int i = 0; i < 32; i++) if (Random.value < 0.45f) _eqTarget[i] = Random.Range(0.25f, 1f);
        }

        void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            if (now - _lastBeat > FreeBeat * 2.2f) { RegisterBeat(); _lastBeat = now - 0.0001f; }
            float pulse = Mathf.Exp(-(now - _lastBeat) * 4.5f);
            float dropK = Mathf.Clamp01(1f - (now - _lastDrop) / 2.2f);

            if (now >= _nextTex)
            {
                _nextTex = now + 1f / TextureHz;
                UpdateTiles(pulse, dropK); UpdateLed(pulse); UpdateEq(dt * 1.0f * TextureHz * 0.045f);
            }
            UpdateLamps(pulse);
            UpdateExits(now, dt);
            UpdateBar(now, dt);
            UpdateFog(now);
        }

        // ------------------------------------------------------------------ dance floor
        static uint Hash(int x, int y, int z) { unchecked { uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h; } }

        void UpdateTiles(float pulse, float dropK)
        {
            int mode = (_beat / 8) % 3;
            for (int y = 0; y < TilesY; y++)
                for (int x = 0; x < TilesX; x++)
                {
                    bool lit;
                    switch (mode)
                    {
                        case 0: lit = ((x + y + _beat) & 1) == 0; break;
                        case 1: lit = ((x + _beat) % 5) == 0 || ((y + _beat) % 4) == 0; break;
                        default: lit = Hash(x, y, _beat) % 3 == 0; break;
                    }
                    var col = TilePal[(x + y + _beat / 2) % TilePal.Length];
                    float b = TileIdle + (lit ? TileLit * (0.4f + 0.6f * pulse) : 0f);
                    if (dropK > 0f)
                    {
                        col = TilePal[Hash(x, y, _beat) % (uint)TilePal.Length];
                        b = Mathf.Max(b, dropK * (0.55f + 0.35f * ((Hash(x, y, _beat >> 1) & 1) == 0 ? 1f : 0f)));
                    }
                    _tilePx[y * TilesX + x] = new Color(col.r * b, col.g * b, col.b * b, 1f);
                }
            TileTex.SetPixels32(_tilePx); TileTex.Apply(false);
        }

        void UpdateLed(float pulse)
        {
            for (int i = 0; i < _ledPx.Length; i++)
            {
                float t = ((i + _beat * 2) % 7) / 7f;
                var c = Pal[(i / 7 + _beat) % Pal.Length];
                float b = t < 0.32f ? 0.45f + 0.55f * pulse : 0.07f;
                _ledPx[i] = new Color(c.r * b, c.g * b, c.b * b, 1f);
            }
            LedTex.SetPixels32(_ledPx); LedTex.Apply(false);
        }

        void UpdateEq(float smooth)
        {
            int w = EqTex.width, h = EqTex.height;
            for (int x = 0; x < w; x++)
            {
                _eq[x] = Mathf.Lerp(_eq[x], _eqTarget[x], 0.35f);
                _eqTarget[x] = Mathf.Max(0.05f, _eqTarget[x] - 0.035f);
                int top = Mathf.CeilToInt(_eq[x] * h);
                for (int y = 0; y < h; y++)
                {
                    Color c;
                    if (y < top) { float k = y / (float)(h - 1); c = k < 0.5f ? Color.Lerp(Pal[1], Pal[0], k * 2f) : Color.Lerp(Pal[0], new Color(1f, 0.9f, 0.3f), (k - 0.5f) * 2f); c *= 0.85f; }
                    else c = new Color(0.07f, 0.03f, 0.14f);
                    _eqPx[y * w + x] = c;
                }
            }
            EqTex.SetPixels32(_eqPx); EqTex.Apply(false);
        }

        // ------------------------------------------------------------------ lamps, exits, bar, fog
        void UpdateLamps(float pulse)
        {
            bool odd = (_beat & 1) == 1; float a = 0.35f + 0.5f * pulse;
            var c1 = Pal[0]; var c2 = Pal[1];
            if (LampA != null) LampA.SetColor(BaseColor, new Color(odd ? c1.r : c2.r, odd ? c1.g : c2.g, odd ? c1.b : c2.b, a));
            if (LampB != null) LampB.SetColor(BaseColor, new Color(odd ? c2.r : c1.r, odd ? c2.g : c1.g, odd ? c2.b : c1.b, a));
        }

        void UpdateExits(float now, float dt)
        {
            if (ExitSign == null) return;
            for (int i = 0; i < ExitSign.Length; i++)
            {
                _flash[i] = Mathf.Max(0f, _flash[i] - dt);
                bool flashing = _flash[i] > 0f, on = ((int)(now * 12f) & 1) == 0;
                Color sign = flashing ? (on ? new Color(3.2f, 3.4f, 3.2f, 1f) : new Color(0.25f, 0.5f, 0.3f, 1f)) : new Color(1.35f, 1.5f, 1.35f, 1f);
                float glow = flashing ? (on ? 0.9f : 0.25f) : 0.1f + 0.03f * Mathf.Sin(now * 2f + i);
                ExitSign[i].SetColor(BaseColor, sign);
                ExitGlow[i].SetColor(BaseColor, new Color(0.2f, 1f, 0.4f, glow));
            }
        }

        void UpdateBar(float now, float dt)
        {
            _bar = Mathf.MoveTowards(_bar, _barTarget, dt * 2.5f);
            if (BarGlow != null) BarGlow.SetColor(BaseColor, new Color(1f, 0.45f, 0.85f, _bar * (0.5f + 0.1f * Mathf.Sin(now * 3f))));
            if (BarSign != null) { float k = 1.15f + _bar * 1.1f + 0.1f * Mathf.Sin(now * 9f); BarSign.SetColor(BaseColor, new Color(k, k, k, 1f)); }
        }

        void UpdateFog(float now)
        {
            if (Puffs == null || CameraTransform == null) return;
            for (int i = 0; i < Puffs.Length; i++)
            {
                if (Puffs[i] == null) continue;
                float k = (now * 0.09f + i / (float)Puffs.Length) % 1f;
                Puffs[i].position = PuffOrigin + PuffDir * (k * 5f) + Vector3.up * (0.4f + k * 1.1f) + new Vector3(0, 0, Mathf.Sin(now * 0.7f + i) * 0.4f);
                Puffs[i].localScale = Vector3.one * (1.6f + k * 3.4f);
                Puffs[i].rotation = CameraTransform.rotation;
                _mpb.SetColor(BaseColor, new Color(0.75f, 0.55f, 1f, 0.16f * Mathf.Sin(k * Mathf.PI)));
                PuffRenderers[i].SetPropertyBlock(_mpb);
            }
        }
    }
}

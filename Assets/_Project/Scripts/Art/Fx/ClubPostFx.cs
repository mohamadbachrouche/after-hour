using AfterHour.Core;
using AfterHour.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Post-processing of the club: a global URP Volume (loaded from Resources/Fx/ClubVolume, rebuilt in
    /// code if the asset is missing) with bloom on emissives, neutral tonemapping, vignette, film grain
    /// and a desaturated grade with cool shadows and warm highlights, plus a second red vignette volume for "player hurt" and a low-HP pulse.
    /// Drops add a short white exposure flash and a subtle chromatic-aberration pulse (disabled when
    /// Settings.Lights is off). Presentation only; it listens to arena events and never feeds back.
    /// </summary>
    public sealed class ClubPostFx : MonoBehaviour
    {
        const float LowHpFraction = 0.3f, BaseExposure = 0.1f;

        Arena _arena;
        Volume _club, _damage;
        ChromaticAberration _ca;
        ColorAdjustments _color;
        Bloom _bloom;
        float _flash, _caPulse, _hurt;
        float _baseBloom;

        // ------------------------------------------------------------------ profile recipes (shared with the asset builder)
        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c)) c = p.Add<T>(true);
            c.active = true;
            return c;
        }

        public static void ConfigureClub(VolumeProfile p)
        {
            var bloom = Get<Bloom>(p);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(1.0f); bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.9f)); bloom.highQualityFiltering.Override(false);
            var tm = Get<Tonemapping>(p);
            tm.mode.Override(TonemappingMode.Neutral);
            var vig = Get<Vignette>(p);
            vig.intensity.Override(0.34f); vig.smoothness.Override(0.5f); vig.color.Override(new Color(0.01f, 0.01f, 0.015f));
            var col = Get<ColorAdjustments>(p);
            col.postExposure.Override(BaseExposure); col.contrast.Override(16f); col.saturation.Override(-18f);
            var smh = Get<ShadowsMidtonesHighlights>(p);          // cool shadows, warm/red highlights
            smh.shadows.Override(new Vector4(0.9f, 0.96f, 1.12f, 0f)); smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f)); smh.highlights.Override(new Vector4(1.1f, 0.98f, 0.96f, 0f));
            var grain = Get<FilmGrain>(p);
            grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.22f); grain.response.Override(0.8f);
            var ca = Get<ChromaticAberration>(p);
            ca.intensity.Override(0.03f);
        }

        public static void ConfigureDamage(VolumeProfile p)
        {
            var vig = Get<Vignette>(p);
            vig.intensity.Override(0.58f); vig.smoothness.Override(0.55f); vig.rounded.Override(false);
            vig.color.Override(new Color(0.85f, 0.02f, 0.06f));
        }

        static VolumeProfile LoadOrBuild(string name, System.Action<VolumeProfile> configure, System.Func<VolumeProfile, bool> valid)
        {
            var p = Resources.Load<VolumeProfile>("Fx/" + name);
            if (p != null && valid(p)) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            configure(p);
            return p;
        }

        // ------------------------------------------------------------------ attach
        public void Attach(Arena arena, CameraRig rig)
        {
            _arena = arena;
            if (rig != null && rig.Camera != null)
            {
                var data = rig.Camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;   // MSAA is off for performance
            }
            var clubProfile = LoadOrBuild("ClubVolume", ConfigureClub, p => false);      // always the code recipe: the Berlin grade must not depend on a stale asset
            _club = MakeVolume("ClubVolume", clubProfile, 10f, 1f);
            var inst = _club.profile;         // runtime clone: safe to animate
            inst.TryGet(out _ca); inst.TryGet(out _color); inst.TryGet(out _bloom);
            if (_bloom != null) _baseBloom = _bloom.intensity.value;
            var dmgProfile = LoadOrBuild("DamageVolume", ConfigureDamage, p => p.TryGet(out Vignette _));
            _damage = MakeVolume("DamageVolume", dmgProfile, 20f, 0f);

            arena.Events.DropTick += OnDrop;
            arena.Events.CueRaised += OnCue;
            arena.Events.AttackFx += OnAttackFx;
        }

        Volume MakeVolume(string name, VolumeProfile profile, float priority, float weight)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true; v.priority = priority; v.weight = weight; v.sharedProfile = profile;
            return v;
        }

        void OnDestroy()
        {
            if (_arena == null || _arena.Events == null) return;
            _arena.Events.DropTick -= OnDrop; _arena.Events.CueRaised -= OnCue; _arena.Events.AttackFx -= OnAttackFx;
        }

        void OnDrop() { if (!Settings.Lights) return; _flash = 1f; _caPulse = 1f; }
        void OnCue(Cue c, Vector2 at) { if (c == Cue.PlayerHurt) _hurt = 1f; }
        void OnAttackFx(string id, Vector2 a, Vector2 b) { if (id == "strobe" && Settings.Lights) _flash = Mathf.Max(_flash, 0.25f); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.4f);
            _caPulse = Mathf.MoveTowards(_caPulse, 0f, dt / 0.9f);
            _hurt = Mathf.MoveTowards(_hurt, 0f, dt / 0.55f);

            if (_color != null) _color.postExposure.value = BaseExposure + 2.4f * _flash * _flash;
            if (_ca != null) _ca.intensity.value = 0.03f + 0.42f * _caPulse;
            if (_bloom != null) _bloom.intensity.value = _baseBloom + 1.2f * _flash;

            float low = 0f;
            var hero = _arena != null && _arena.Roster != null ? _arena.Roster.Player as HeroBody : null;
            if (hero != null && hero.IsAlive && hero.MaxHp > 0f)
            {
                float f = hero.Hp / hero.MaxHp;
                if (f < LowHpFraction) low = (0.3f + 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f))) * (1f - f / LowHpFraction * 0.6f);
            }
            if (_damage != null) _damage.weight = Mathf.Clamp01(Mathf.Max(_hurt * 0.9f, low));
        }
    }
}

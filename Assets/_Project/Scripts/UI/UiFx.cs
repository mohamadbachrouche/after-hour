using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>Easing helpers for the bouncy UI motion (all driven by unscaled time so they run while paused).</summary>
    public static class UiEase
    {
        public static float OutBack(float t, float s = 1.9f) { t = Mathf.Clamp01(t) - 1f; return t * t * ((s + 1f) * t + s) + 1f; }
        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t); if (t <= 0f) return 0f; if (t >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
        }
    }

    /// <summary>Scale-in with overshoot every time the object becomes active (screen open, card deal).</summary>
    public sealed class PopIn : MonoBehaviour
    {
        public float Delay, Duration = 0.38f, From = 0.55f;
        float _t0; Vector3 _base = Vector3.one; bool _hasBase, _done;
        CanvasGroup _cg;

        void Awake() { _cg = GetComponent<CanvasGroup>(); if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>(); }
        void OnEnable()
        {
            if (!_hasBase) { _base = transform.localScale; _hasBase = true; }
            _t0 = Time.unscaledTime; _done = false; Apply(0f);
        }
        void OnDisable() { transform.localScale = _base; if (_cg != null) _cg.alpha = 1f; }
        void Update()
        {
            if (_done) return;
            float t = (Time.unscaledTime - _t0 - Delay) / Duration;
            Apply(t);
            if (t >= 1f) { transform.localScale = _base; _cg.alpha = 1f; _done = true; }
        }
        void Apply(float t)
        {
            if (t < 0f) { transform.localScale = _base * From; _cg.alpha = 0f; return; }
            float e = UiEase.OutBack(t); float s = Mathf.LerpUnclamped(From, 1f, e);
            transform.localScale = _base * s; _cg.alpha = Mathf.Clamp01(t * 4f);
        }
    }

    /// <summary>
    /// Shows the cyan accent strip on dark-steel (secondary) buttons only: hides it when the button is tinted
    /// by a bright colour (primary / on) or the neutral "off" grey, so toggle states stay readable.
    /// </summary>
    public sealed class SteelAccent : MonoBehaviour
    {
        public Image Strip; Image _host;
        void Awake() { _host = GetComponent<Image>(); }
        void LateUpdate()
        {
            if (Strip == null || _host == null) return;
            var c = _host.color;
            bool steel = c.b - c.r > 0.04f && c.b < 0.5f;
            if (Strip.enabled != steel) Strip.enabled = steel;
        }
    }

    /// <summary>Button feel: hover grow, press squash, release bounce. Spring on unscaled time.</summary>
    public sealed class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float HoverScale = 1.06f;
        Vector2 _target = Vector2.one, _cur = Vector2.one, _vel;
        bool _over, _down;

        void OnEnable() { _cur = _target = Vector2.one; _vel = Vector2.zero; transform.localScale = Vector3.one; }
        public void OnPointerEnter(PointerEventData e) { _over = true; Retarget(); }
        public void OnPointerExit(PointerEventData e) { _over = false; _down = false; Retarget(); }
        public void OnPointerDown(PointerEventData e) { _down = true; Retarget(); }
        public void OnPointerUp(PointerEventData e)
        {
            _down = false; Retarget();
            _vel += new Vector2(-2.2f, 3.0f);        // little wobble on release
        }
        void Retarget() { _target = _down ? new Vector2(1.07f, 0.88f) : _over ? Vector2.one * HoverScale : Vector2.one; }
        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            var d = _target - _cur;
            _vel += d * 380f * dt; _vel *= Mathf.Exp(-14f * dt);
            _cur += _vel * dt;
            transform.localScale = new Vector3(_cur.x, _cur.y, 1f);
        }
    }

    /// <summary>Card feel: hover grow + wiggle, staggered deal-in with overshoot.</summary>
    public sealed class CardFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float Delay;
        float _t0, _hover = -10f, _scale = 1f, _target = 1f; bool _over;
        void OnEnable() { _t0 = Time.unscaledTime; _scale = 1f; _target = 1f; _over = false; Apply(); }
        public void OnPointerEnter(PointerEventData e) { _over = true; _hover = Time.unscaledTime; _target = 1.06f; }
        public void OnPointerExit(PointerEventData e) { _over = false; _target = 1f; }
        void Update() { Apply(); }
        void Apply()
        {
            float now = Time.unscaledTime;
            _scale = Mathf.Lerp(_scale, _target, 1f - Mathf.Exp(-14f * Mathf.Min(Time.unscaledDeltaTime, 0.05f)));
            float t = (now - _t0 - Delay) / 0.45f;
            float deal = t < 0f ? 0f : Mathf.LerpUnclamped(0.4f, 1f, UiEase.OutBack(t, 2.2f));
            float a = 0f;
            if (_over || now - _hover < 0.6f) { float k = now - _hover; a = Mathf.Sin(k * 22f) * Mathf.Exp(-k * 6f) * 3.2f; }
            transform.localScale = Vector3.one * (deal * _scale);
            transform.localRotation = Quaternion.Euler(0, 0, a);
        }
    }

    /// <summary>Number pop: scale spike that settles back (marks / xp gain). Call <see cref="Pop"/>.</summary>
    public sealed class NumberPop : MonoBehaviour
    {
        float _t0 = -10f, _amp = 0.35f;
        public void Pop(float amp = 0.35f) { _t0 = Time.unscaledTime; _amp = amp; }
        void Update()
        {
            float k = Time.unscaledTime - _t0;
            float s = 1f + (k < 0.5f ? _amp * Mathf.Exp(-k * 7f) * Mathf.Cos(k * 18f) : 0f);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>Slow pulse (alpha / scale) for glows and ready-state highlights.</summary>
    public sealed class Pulse : MonoBehaviour
    {
        public float Speed = 3f, ScaleAmp = 0.04f, AlphaMin = 0.55f, AlphaMax = 1f;
        Graphic _g; Color _c;
        void Awake() { _g = GetComponent<Graphic>(); if (_g != null) _c = _g.color; }
        void Update()
        {
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Speed);
            transform.localScale = Vector3.one * (1f + ScaleAmp * s);
            if (_g != null) { var c = _g.color; c.a = _c.a * Mathf.Lerp(AlphaMin, AlphaMax, s); _g.color = c; }
        }
    }

    /// <summary>Banner slam: huge scale -> 1 with a hit shake and fade-out; driven by the HUD.</summary>
    public sealed class BannerSlam : MonoBehaviour
    {
        float _t0 = -10f, _dur = 2.2f; CanvasGroup _cg; Vector2 _home;
        void Awake() { _cg = GetComponent<CanvasGroup>(); if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>(); _home = ((RectTransform)transform).anchoredPosition; }
        public void Play(float duration) { _t0 = Time.unscaledTime; _dur = duration; }
        void Update()
        {
            float k = Time.unscaledTime - _t0, t = k / _dur;
            if (t > 1f) { _cg.alpha = 0f; return; }
            float slam = Mathf.Clamp01(k / 0.22f);
            float s = Mathf.Lerp(3.2f, 1f, slam * slam);
            if (k > 0.22f) s = 1f + 0.12f * Mathf.Exp(-(k - 0.22f) * 8f) * Mathf.Cos((k - 0.22f) * 20f);
            transform.localScale = new Vector3(s, s, 1f);
            float shake = k > 0.2f && k < 0.55f ? (0.55f - k) * 40f : 0f;
            ((RectTransform)transform).anchoredPosition = _home + new Vector2(Mathf.Sin(k * 90f), Mathf.Cos(k * 70f)) * shake;
            transform.localRotation = Quaternion.Euler(0, 0, k < 0.22f ? Mathf.Lerp(-6f, 0f, slam) : 0f);
            _cg.alpha = Mathf.Clamp01(k / 0.08f) * (t > 0.78f ? (1f - t) / 0.22f : 1f);
        }
    }

    /// <summary>Gentle idle bob (logo, sold stamp).</summary>
    public sealed class Bob : MonoBehaviour
    {
        public float Amp = 8f, Speed = 2f, Rot = 0f;
        Vector2 _last;
        void OnEnable() { _last = Vector2.zero; }
        void OnDisable() { _last = Vector2.zero; }
        void Update()
        {
            // apply only the change of the offset so layout groups may move the rect meanwhile
            var r = (RectTransform)transform; float t = Time.unscaledTime * Speed;
            var off = new Vector2(0, Mathf.Sin(t) * Amp);
            r.anchoredPosition += off - _last; _last = off;
            if (Rot != 0f) r.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.7f) * Rot);
        }
    }
}

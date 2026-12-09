using AfterHour.Art.Original;
using AfterHour.Core;
using AfterHour.UI;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHour.Art
{
    /// <summary>
    /// The Original (Phaser) camera: orthographic, straight top-down, renders the arena into a 640x360
    /// RenderTexture (point filter, no MSAA, Phaser pixelArt + roundPixels) that is shown in the largest 16:9 rect
    /// of the screen, centred, with #0d0d10 bars (Phaser Scale.FIT + CENTER_BOTH; the page background of the original).
    /// Adds Phaser camera shake on <c>Events.ShakeRequested</c> (offset ±intensity × canvas size, whole pixels),
    /// respecting Settings.ScreenShake. <see cref="GameRect"/> is the on-screen game area the HTML-style UI is laid
    /// out in, <see cref="ScreenToSim"/> maps the mouse into canvas pixels. Presentation only.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        /// <summary>Page background of the original (also the letterbox colour).</summary>
        public static readonly Color PageBackground = new Color32(0x0d, 0x0d, 0x10, 255);

        public Camera Camera { get; private set; }
        public RenderTexture Target { get; private set; }
        /// <summary>The game area on screen in pixels (origin bottom-left, like Input mouse positions).</summary>
        public Rect GameRect { get; private set; }

        Arena _arena;
        Camera _clear;
        RawImage _view;
        RectTransform _viewRt;
        Canvas _canvas;
        float _shakeIntensity, _shakeLeft;
        Vector2Int _lastScreen;

        void Awake() { Camera = GetComponent<Camera>(); }

        public void Attach(Arena arena)
        {
            if (Camera == null) Camera = GetComponent<Camera>();
            _arena = arena;
            Target = new RenderTexture(Px.W, Px.H, 16, RenderTextureFormat.ARGB32)
            {
                name = "OriginalCanvas", filterMode = FilterMode.Point, antiAliasing = 1, useMipMap = false, autoGenerateMips = false,
            };
            // batch mode without a graphics device (tests, bots): no canvas to render into
            bool gfx = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (gfx) Target.Create();
            Camera.orthographic = true;
            Camera.orthographicSize = Px.H * arena.WorldScale * 0.5f;
            Camera.nearClipPlane = 0.05f; Camera.farClipPlane = 100f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = PageBackground;           // Phaser backgroundColor '#0d0d10'
            Camera.allowMSAA = false; Camera.allowHDR = false;
            Camera.transparencySortMode = TransparencySortMode.Orthographic;
            Camera.targetTexture = gfx ? Target : null;
            if (!gfx) Camera.enabled = false;
            Camera.depth = 0;

            // a camera that only clears the real screen (the letterbox bars) – everything else is the canvas image
            var cgo = new GameObject("ScreenClear");
            cgo.transform.SetParent(transform, false);
            _clear = cgo.AddComponent<Camera>();
            _clear.cullingMask = 0; _clear.clearFlags = CameraClearFlags.SolidColor; _clear.backgroundColor = PageBackground;
            _clear.depth = -10; _clear.allowMSAA = false; _clear.allowHDR = false; _clear.orthographic = true;

            // the presenter: the 640x360 canvas scaled into the 16:9 game rect (point filtered = image-rendering: pixelated)
            var pgo = new GameObject("CanvasPresenter");
            pgo.transform.SetParent(transform, false);
            _canvas = pgo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = -1000;                       // under every UI canvas
            var vgo = new GameObject("View");
            vgo.transform.SetParent(pgo.transform, false);
            _view = vgo.AddComponent<RawImage>();
            _view.texture = Target; _view.raycastTarget = false;
            _viewRt = _view.rectTransform;
            _viewRt.anchorMin = _viewRt.anchorMax = Vector2.zero; _viewRt.pivot = Vector2.zero;

            arena.Events.ShakeRequested += OnShake;
            Layout(true);
            Place(Vector2.zero);
        }

        void OnDestroy()
        {
            if (_arena != null && _arena.Events != null) _arena.Events.ShakeRequested -= OnShake;
            if (Camera != null) Camera.targetTexture = null;
            if (Target != null) { Target.Release(); Destroy(Target); }
        }

        /// <summary>Phaser cameras.main.shake(duration, intensity) without force: a new shake is ignored while one is running (no fall-off).</summary>
        void OnShake(float intensity, float duration)
        {
            if (!Settings.ScreenShake) return;
            if (_shakeLeft > 0f) return;
            _shakeIntensity = intensity; _shakeLeft = Mathf.Max(0.016f, duration);
        }

        void LateUpdate()
        {
            if (_arena == null) return;
            Layout(false);
            var off = Vector2.zero;
            if (_shakeLeft > 0f)
            {
                _shakeLeft -= Time.unscaledDeltaTime;
                if (_shakeLeft > 0f)
                    off = new Vector2(Mathf.Round((Random.value * 2f - 1f) * _shakeIntensity * Px.W),
                                      Mathf.Round((Random.value * 2f - 1f) * _shakeIntensity * Px.H));
            }
            Place(off);
        }

        /// <summary>Fits the 16:9 game rect into the screen (Scale.FIT, CENTER_BOTH).</summary>
        void Layout(bool force)
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (!force && size == _lastScreen) return;
            _lastScreen = size;
            float sw = Mathf.Max(1, size.x), sh = Mathf.Max(1, size.y);
            float scale = Mathf.Min(sw / Px.W, sh / Px.H);
            float w = Mathf.Round(Px.W * scale), h = Mathf.Round(Px.H * scale);
            GameRect = new Rect(Mathf.Floor((sw - w) * 0.5f), Mathf.Floor((sh - h) * 0.5f), w, h);
            if (_viewRt != null)
            {
                float cs = _canvas != null ? _canvas.scaleFactor : 1f;
                _viewRt.anchoredPosition = GameRect.position / cs;
                _viewRt.sizeDelta = GameRect.size / cs;
            }
        }

        /// <summary>Camera over the canvas centre; the shake offset moves the view like Phaser's camera shake.</summary>
        void Place(Vector2 shakePx)
        {
            var centre = Px.World(_arena, Px.W * 0.5f - shakePx.x, Px.H * 0.5f - shakePx.y, 0f);
            transform.position = centre + Vector3.up * 50f;
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        /// <summary>Screen pixel (origin bottom-left) → canvas pixel (y down). Outside the game rect it is clamped.</summary>
        public Vector2 ScreenToSim(Vector2 screen)
        {
            var r = GameRect;
            float u = r.width > 0 ? (screen.x - r.x) / r.width : 0.5f;
            float v = r.height > 0 ? (screen.y - r.y) / r.height : 0.5f;
            return new Vector2(Mathf.Clamp01(u) * Px.W, (1f - Mathf.Clamp01(v)) * Px.H);
        }
    }
}

using AfterHour.Core;
using AfterHour.UI;
using UnityEngine;

namespace AfterHour.Art
{
    /// <summary>
    /// Fixed Brawl-Stars-like camera: perspective, pitch ~55 degrees, distance computed every frame so the
    /// whole 640x360 arena fits at any aspect ratio. Adds screen shake on <c>Events.ShakeRequested</c>
    /// (respecting Settings.ScreenShake). Presentation only; it never feeds back into the simulation.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public float Pitch = 55f;
        public float VerticalFov = 30f;
        /// <summary>Extra framing margin around the arena (1 = exact).</summary>
        public float Margin = 1.06f;
        /// <summary>Shake amplitude in metres per unit of requested intensity (intensity is a fraction of screen width in the original).</summary>
        public float ShakeScale = 32f;

        public Camera Camera { get; private set; }
        Arena _arena;
        float _shakeAmp, _shakeTime, _shakeLen;

        void Awake() { Camera = GetComponent<Camera>(); }

        public void Attach(Arena arena)
        {
            if (Camera == null) Camera = GetComponent<Camera>();
            _arena = arena;
            Camera.orthographic = false;
            Camera.fieldOfView = VerticalFov;
            Camera.nearClipPlane = 0.3f; Camera.farClipPlane = 200f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.02f, 0.015f, 0.03f);
            arena.Events.ShakeRequested += OnShake;
            Place(Vector3.zero);
        }

        void OnDestroy() { if (_arena != null && _arena.Events != null) _arena.Events.ShakeRequested -= OnShake; }

        void OnShake(float intensity, float duration)
        {
            if (!Settings.ScreenShake) return;
            float amp = Mathf.Min(intensity * ShakeScale, 1.5f);
            if (amp >= _shakeAmp * Mathf.Clamp01(_shakeTime / Mathf.Max(0.0001f, _shakeLen)))
            {
                _shakeAmp = amp; _shakeLen = Mathf.Max(0.05f, duration); _shakeTime = _shakeLen;
            }
        }

        void LateUpdate()
        {
            if (_arena == null) return;
            var off = Vector3.zero;
            if (_shakeTime > 0f)
            {
                _shakeTime -= Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_shakeTime / _shakeLen);
                var r = Random.insideUnitCircle * (_shakeAmp * k);
                off = new Vector3(r.x, r.y, 0f);
            }
            Place(off);
        }

        void Place(Vector3 localShake)
        {
            var a = _arena.Config.Arena;
            Vector3 centre = _arena.ToWorld(new Vector2(a.width * 0.5f, a.height * 0.5f));
            float w = a.width * _arena.WorldScale * Margin, d = a.height * _arena.WorldScale;
            float vfov = VerticalFov * Mathf.Deg2Rad;
            float aspect = Camera.aspect > 0.01f ? Camera.aspect : 16f / 9f;
            float hfov = 2f * Mathf.Atan(Mathf.Tan(vfov * 0.5f) * aspect);
            float distW = w * 0.5f / Mathf.Tan(hfov * 0.5f);
            // projected depth of the arena on screen: d*sin(pitch) plus some wall height
            float distH = (d * Mathf.Sin(Pitch * Mathf.Deg2Rad) * Margin + 2f) * 0.5f / Mathf.Tan(vfov * 0.5f);
            float dist = Mathf.Max(distW, distH);
            var rot = Quaternion.Euler(Pitch, 0f, 0f);
            transform.rotation = rot;
            transform.position = centre - rot * Vector3.forward * dist + rot * localShake;
        }
    }
}

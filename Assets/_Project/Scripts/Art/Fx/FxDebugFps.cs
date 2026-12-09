using UnityEngine;

namespace AfterHour.Art.Fx
{
    /// <summary>
    /// Tiny on-screen frame-rate counter (also logged every 5 s) that exists only when the game is started
    /// with <c>-afterhourFps</c>; used to check the 60 fps target of the lighting / VFX pass.
    /// </summary>
    public sealed class FxDebugFps : MonoBehaviour
    {
        float _acc, _min = 1000f, _nextLog = 5f; int _frames; string _text = "";

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            _acc += dt; _frames++; _min = Mathf.Min(_min, 1f / dt);
            if (_acc >= 0.5f)
            {
                _text = (_frames / _acc).ToString("0") + " fps (min " + _min.ToString("0") + ")";
                _acc = 0f; _frames = 0; _min = 1000f;
            }
            if (Time.unscaledTime >= _nextLog) { _nextLog = Time.unscaledTime + 5f; Debug.Log("[AfterHour] FPS " + _text); }
        }

        void OnGUI() { GUI.Label(new Rect(8f, 8f, 260f, 24f), _text); }
    }
}

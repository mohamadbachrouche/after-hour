using AfterHour.Core;
using TMPro;
using UnityEngine;

namespace AfterHour.Art.Original
{
    /// <summary>
    /// Phaser Text in the canvas: 'monospace' bold 10 px, fill colour, black stroke (default 3 px), origin 0.5, at a
    /// canvas position and Phaser depth. A TextMeshPro 3D text lying flat under the top-down camera (Cascadia Mono Bold
    /// font asset from Resources/Original, built by Tools/AfterHour/Build Original Font); 1 font unit = 1 canvas px.
    /// Why: damage numbers and floating texts are drawn inside the 640x360 canvas and must sort with sprites.
    /// </summary>
    public sealed class PText : MonoBehaviour
    {
        public float X, Y, Depth = 15000f, Alpha = 1f, ScaleX = 1f, ScaleY = 1f;
        public bool Visible = true;
        public Color Color = Color.white;
        public string Text { get => _text; set { if (_text == value) return; _text = value; _dirty = true; } }

        public const string FontResource = "Original/CascadiaMonoBoldSDF";
        static TMP_FontAsset _font; static bool _fontTried;
        TextMeshPro _tmp;
        Arena _arena;
        string _text = "";
        bool _dirty = true;
        Color _applied = new Color(-1, -1, -1, -1);

        public static TMP_FontAsset Font
        {
            get
            {
                if (!_fontTried) { _fontTried = true; _font = Resources.Load<TMP_FontAsset>(FontResource); if (_font == null) Debug.LogWarning("[AfterHour] Original font asset missing (Tools/AfterHour/Build Original Font)"); }
                return _font;
            }
        }

        public static PText Create(Transform parent, Arena arena, string text, Color color, float depth = 15000f, float size = 10f, string name = "Text")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<PText>();
            t._arena = arena;
            t._tmp = go.AddComponent<TextMeshPro>();
            var f = Font; if (f != null) t._tmp.font = f;
            t._tmp.isOrthographic = true;
            t._tmp.fontSize = size;
            t._tmp.textWrappingMode = TextWrappingModes.NoWrap;
            t._tmp.alignment = TextAlignmentOptions.Center;
            t._tmp.overflowMode = TextOverflowModes.Overflow;
            t._tmp.richText = false;
            t._tmp.raycastTarget = false;
            t.Color = color; t._text = text; t.Depth = depth;
            t.Apply();
            return t;
        }

        /// <summary>Writes the fields to the transform and text component.</summary>
        public void Apply()
        {
            if (_tmp == null) return;
            bool on = Visible && Alpha > 0f;
            if (_tmp.enabled != on) _tmp.enabled = on;
            if (!on) return;
            float s = _arena != null ? _arena.WorldScale : 0.05f;
            var tr = transform;
            tr.position = Px.World(_arena, Mathf.Round(X), Mathf.Round(Y), Depth);
            tr.rotation = Px.Flat;
            tr.localScale = new Vector3(s * ScaleX, s * ScaleY, s);
            var c = Color; c.a *= Alpha;
            if (c != _applied) { _applied = c; _tmp.color = c; }
            if (_dirty) { _dirty = false; _tmp.text = _text; _tmp.ForceMeshUpdate(); }
        }
    }
}

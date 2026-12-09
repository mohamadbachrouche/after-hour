using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// Discrete "segmented slider": a track with N evenly spaced stops, every option label printed at its stop
    /// (the active one sits on the knob, the others are dimmed) and a knob you drag left/right; on release it
    /// snaps to the nearest stop. Clicking a label or the track jumps there, left/right keys (or gamepad) step.
    /// Why: language / club style / music track must scale from 2 to ~10 choices, which cycling buttons cannot.
    /// With many options (labels would not fit) only the knob shows the current label and the other stops are dots.
    /// Build it with <see cref="UiKit.OptionSlider"/>; the owner supplies get/set callbacks, the control keeps no state of its own.
    /// </summary>
    public sealed class OptionSlider : Selectable, IDragHandler
    {
        const float Pad = 6f;

        Func<int> _get; Action<int> _set;
        string[] _labels = new string[0];
        int _fontSize = UiTheme.SizeBody;
        RectTransform _rt, _knob;
        TextMeshProUGUI _knobLabel;
        TextMeshProUGUI[] _dim = new TextMeshProUGUI[0];
        Image[] _dots = new Image[0];
        float[] _xs = new float[0];
        float _kw, _pos, _target;
        bool _compact, _dragging, _ready;
        int _index;

        /// <summary>Currently selected stop (what the owner's getter last returned, or the stop a drag was released on).</summary>
        public int Index => _index;
        public int Count => _labels.Length;
        /// <summary>Knob centre in the track's local x (animated).</summary>
        public float KnobX => _pos;
        public bool Compact => _compact;
        /// <summary>Local x of stop <paramref name="i"/> (the centre of the knob when snapped there).</summary>
        public float StopX(int i) => _xs.Length == 0 ? 0f : _xs[Mathf.Clamp(i, 0, _xs.Length - 1)];

        /// <summary>Wires the control (called by <see cref="UiKit.OptionSlider"/>).</summary>
        public void Init(RectTransform knob, TextMeshProUGUI knobLabel, int fontSize, Func<int> get, Action<int> set, string[] labels)
        {
            _rt = (RectTransform)transform; _knob = knob; _knobLabel = knobLabel; _fontSize = fontSize; _get = get; _set = set;
            transition = Transition.None;
            SetOptions(labels);
        }

        /// <summary>Replaces the option labels (also changes the number of stops); cheap when nothing changed.</summary>
        public void SetOptions(string[] labels)
        {
            labels = labels ?? new string[0];
            bool same = labels.Length == _labels.Length;
            for (int i = 0; same && i < labels.Length; i++) same = labels[i] == _labels[i];
            if (same && _ready) { UpdateKnobLabel(); return; }
            bool countChanged = labels.Length != _labels.Length;
            _labels = (string[])labels.Clone();
            if (countChanged || !_ready) Rebuild(); else for (int i = 0; i < _dim.Length; i++) _dim[i].text = _labels[i];
            UpdateKnobLabel();
            Refresh(!_ready || countChanged);
        }

        /// <summary>Re-reads the value from the owner's getter and animates the knob there (no-op while dragging).</summary>
        public void Refresh() => Refresh(false);

        void Refresh(bool snap)
        {
            if (_dragging || _get == null || _xs.Length == 0) return;
            _index = Mathf.Clamp(_get(), 0, _xs.Length - 1);
            _target = _xs[_index];
            if (snap || !_ready) _pos = _target;
            _ready = true; Apply();
        }

        void Rebuild()
        {
            if (_rt == null) return;
            foreach (var d in _dim) if (d != null) Destroy(d.gameObject);
            foreach (var d in _dots) if (d != null) Destroy(d.gameObject);
            int n = _labels.Length;
            float w = _rt.sizeDelta.x, h = _rt.sizeDelta.y;
            float inner = w - 2f * Pad, seg = n > 0 ? inner / n : inner;
            float minSeg = Mathf.Max(100f, _fontSize * 3.6f);
            _compact = n > 1 && seg < minSeg;
            _kw = _compact ? Mathf.Min(inner * 0.4f, Mathf.Max(minSeg * 1.4f, 180f)) : seg;
            _xs = new float[n];
            for (int i = 0; i < n; i++) _xs[i] = -w * 0.5f + Pad + _kw * 0.5f + (n > 1 ? (inner - _kw) * i / (n - 1) : (inner - _kw) * 0.5f);
            _knob.sizeDelta = new Vector2(_kw, h - 2f * Pad);
            _dim = new TextMeshProUGUI[_compact ? 0 : n];
            _dots = new Image[_compact ? n : 0];
            var dimCol = new Color(UiTheme.TextDim.r, UiTheme.TextDim.g, UiTheme.TextDim.b, 0.8f);
            for (int i = 0; i < n; i++)
            {
                if (_compact)
                {
                    var dot = UiKit.Sprite(_rt, "Tick", UiSprites.Badge, new Color(dimCol.r, dimCol.g, dimCol.b, 0.6f));
                    UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(_xs[i], 0), new Vector2(10, 10));
                    _dots[i] = dot;
                }
                else
                {
                    var t = UiKit.Label(_rt, _labels[i], _fontSize, dimCol, TextAlignmentOptions.Center);
                    FitLabel(t, seg - 10f, h - 2f * Pad);
                    UiKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(_xs[i], 0), new Vector2(seg - 10f, h - 2f * Pad));
                    _dim[i] = t;
                }
            }
            _knob.SetAsLastSibling();
            FitLabel(_knobLabel, _kw - 14f, h - 2f * Pad);
        }

        void FitLabel(TextMeshProUGUI t, float width, float height)
        {
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
            t.enableAutoSizing = true; t.fontSizeMax = _fontSize; t.fontSizeMin = _fontSize * 0.5f; t.characterSpacing = 0.5f;
            t.margin = new Vector4(2, 0, 2, 2);
            t.rectTransform.sizeDelta = new Vector2(width, height);
        }

        int Nearest(float x)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < _xs.Length; i++) { float d = Mathf.Abs(_xs[i] - x); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        void UpdateKnobLabel()
        {
            if (_knobLabel == null || _labels.Length == 0 || _xs.Length == 0) return;
            string s = _labels[Mathf.Clamp(Nearest(_pos), 0, _labels.Length - 1)];
            if (_knobLabel.text != s) _knobLabel.text = s;
        }

        void Apply()
        {
            if (_knob == null) return;
            _knob.anchoredPosition = new Vector2(_pos, 0f);
            UpdateKnobLabel();
        }

        // ---- input (also callable directly with a local x: tests and scripted use) ----

        /// <summary>Pointer pressed at local x: the knob starts following it.</summary>
        public void PointerDown(float localX) { if (_xs.Length == 0) return; _dragging = true; _target = Clamp(localX); }
        /// <summary>Pointer moved while pressed.</summary>
        public void PointerDrag(float localX) { if (_dragging) _target = Clamp(localX); }
        /// <summary>Pointer released at local x: snaps to the nearest stop and commits it to the owner.</summary>
        public void PointerUp(float localX)
        {
            if (!_dragging) return;
            _dragging = false; Select(Nearest(localX));
        }

        /// <summary>Selects stop <paramref name="i"/> (animated) and tells the owner when it changed.</summary>
        public void Select(int i)
        {
            if (_xs.Length == 0) return;
            i = Mathf.Clamp(i, 0, _xs.Length - 1);
            _target = _xs[i];
            if (i != _index) { _index = i; _set?.Invoke(i); }
            Refresh();
        }

        float Clamp(float x) => Mathf.Clamp(x, _xs[0], _xs[_xs.Length - 1]);

        bool Local(PointerEventData e, out float x)
        {
            x = 0f;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out var lp)) return false;
            x = lp.x; return true;
        }

        public override void OnPointerDown(PointerEventData e) { base.OnPointerDown(e); if (e.button == PointerEventData.InputButton.Left && Local(e, out var x)) PointerDown(x); }
        public void OnDrag(PointerEventData e) { if (Local(e, out var x)) PointerDrag(x); }
        public override void OnPointerUp(PointerEventData e) { base.OnPointerUp(e); if (Local(e, out var x)) PointerUp(x); else PointerUp(_target); }

        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Select(_index - 1); e.Use(); }
            else if (e.moveDir == MoveDirection.Right) { Select(_index + 1); e.Use(); }
            else base.OnMove(e);
        }

        /// <summary>Advances the knob animation by <paramref name="dt"/> seconds (called from Update on unscaled time).</summary>
        public void Step(float dt)
        {
            if (_knob == null) return;
            float k = _dragging ? 40f : 16f;
            _pos = Mathf.Abs(_target - _pos) < 0.05f ? _target : Mathf.Lerp(_pos, _target, 1f - Mathf.Exp(-k * Mathf.Min(dt, 0.05f)));
            Apply();
        }

        void Update() { Step(Time.unscaledDeltaTime); }
    }
}

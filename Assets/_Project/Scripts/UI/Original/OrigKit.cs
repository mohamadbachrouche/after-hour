using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>Text shadow variants of the CSS: none, black glow of .hud (0 0 0.3cqw #000 x2), red glow of #banner.</summary>
    public enum TextShadow { None, Hud, Glow }

    /// <summary>
    /// The two Cascadia Mono font assets of the UI (Resources/Original, built by OriginalUiFontBuilder) and their
    /// shadow material variants. Missing assets fall back to the TMP default font so tests never fail on the look.
    /// </summary>
    public static class OrigStyle
    {
        static TMP_FontAsset _reg, _bold;
        static Material _regShadow, _regGlow, _boldShadow, _boldGlow;
        static bool _loaded;

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _reg = Resources.Load<TMP_FontAsset>("Original/CascadiaMono-UI SDF");
            _bold = Resources.Load<TMP_FontAsset>("Original/CascadiaMono-UI-Bold SDF");
            foreach (var m in Resources.LoadAll<Material>("Original/CascadiaMono-UI SDF"))
            { if (m.name.EndsWith(" Shadow") && !m.name.Contains("Bold")) _regShadow = m; else if (m.name.EndsWith(" Glow") && !m.name.Contains("Bold")) _regGlow = m; }
            foreach (var m in Resources.LoadAll<Material>("Original/CascadiaMono-UI-Bold SDF"))
            { if (m.name.EndsWith(" Shadow")) _boldShadow = m; else if (m.name.EndsWith(" Glow")) _boldGlow = m; }
        }

        public static TMP_FontAsset Font(bool bold) { Load(); return bold && _bold != null ? _bold : _reg; }

        public static Material Material(bool bold, TextShadow s)
        {
            Load();
            if (s == TextShadow.None) return null;
            if (bold) return s == TextShadow.Hud ? _boldShadow : _boldGlow;
            return s == TextShadow.Hud ? _regShadow : _regGlow;
        }
    }

    /// <summary>
    /// Layout element for wrapping text: preferred width = single-line width clamped to <see cref="MaxWidth"/> (or the
    /// width the parent gives when <see cref="Fill"/>), preferred height = height of the wrapped text. Needed because
    /// the CSS boxes shrink-to-fit text up to a maximum width while TMP alone only reports the unwrapped size.
    /// </summary>
    public sealed class TextBox : MonoBehaviour, ILayoutElement
    {
        public float MaxWidth;          // design units, 0 = unlimited
        public bool Fill;               // take the width the parent assigns (flexibleWidth 1)
        public float MinHeight;
        public bool FlexH;              // flex:1 in a column
        TMP_Text _t; float _pw, _ph;

        public float minWidth => 0f;
        public float preferredWidth => Fill ? 0f : _pw;
        public float flexibleWidth => Fill ? 1f : -1f;
        public float minHeight => MinHeight;
        public float preferredHeight => Mathf.Max(_ph, MinHeight);
        public float flexibleHeight => FlexH ? 1f : -1f;
        public int layoutPriority => 10;

        public void CalculateLayoutInputHorizontal()
        {
            if (_t == null) _t = GetComponent<TMP_Text>();
            _pw = _t.GetPreferredValues(_t.text, 100000f, 0f).x;
            if (MaxWidth > 0f) _pw = Mathf.Min(_pw, MaxWidth);
        }

        public void CalculateLayoutInputVertical()
        {
            if (_t == null) _t = GetComponent<TMP_Text>();
            float w = Fill ? Mathf.Max(1f, ((RectTransform)transform).rect.width) : Mathf.Max(1f, _pw);
            _ph = _t.GetPreferredValues(_t.text, w, 0f).y;
        }

        void OnEnable() { LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform); }
    }

    /// <summary>
    /// Handle to a bordered box (CSS border + background): the root image is the (possibly translucent) background,
    /// four edge strips draw the border on top, <see cref="Inner"/> is the padding box for content such as bar fills.
    /// </summary>
    public sealed class Box
    {
        public RectTransform Rt; public Image Bg; public Image[] Edges = new Image[0];
        public float BorderCqw;
        RectTransform _inner;
        public RectTransform Inner
        {
            get
            {
                if (_inner == null) { _inner = OK.Rect(Rt, "Inner"); OK.Fill(_inner, BorderCqw); OK.Ignore(_inner); }
                return _inner;
            }
        }
        public void SetBorder(Color c) { foreach (var e in Edges) e.color = c; }
        /// <summary>border-style: dashed. Chrome draws dashes of 2 x width with gaps of 1 x width (3 px wide border: 6 on, 3 off).</summary>
        public void SetDashed(bool on)
        {
            if (!on || Edges == null) return;
            float w = Mathf.Max(1f, Cqw.U(BorderCqw));
            for (int i = 0; i < Edges.Length; i++)
            {
                var e = Edges[i]; if (e == null) continue;
                e.sprite = OrigSprites.Dash(i < 2, Mathf.RoundToInt(w));
                e.type = Image.Type.Tiled;
            }
        }
        public void SetColors(Color bg, Color border) { Bg.color = bg; SetBorder(border); }
    }

    /// <summary>
    /// Tiny uGUI factory that builds the CSS of the original: flex rows/columns (layout groups), bordered boxes,
    /// Cascadia Mono labels, .btn buttons, checkboxes, range sliders, text inputs and tooltips. Everything is sized in
    /// cqw through <see cref="Cqw.U"/>. Why: the whole UI is created at runtime from code (no prefabs), so the
    /// style lives in one place and each screen only composes these pieces like the DOM of the HTML.
    /// </summary>
    public static class OK
    {
        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Fill(RectTransform r, float insetCqw = 0f)
        {
            float p = Cqw.U(insetCqw);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(p, p); r.offsetMax = new Vector2(-p, -p);
        }

        /// <summary>Absolute placement (CSS position:absolute): anchor/pivot in 0..1, offset and size in cqw (0 size = stretch is not implied).</summary>
        public static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, float xCqw, float yCqw, float wCqw, float hCqw)
        {
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot;
            r.anchoredPosition = new Vector2(Cqw.U(xCqw), Cqw.U(yCqw)); r.sizeDelta = new Vector2(Cqw.U(wCqw), Cqw.U(hCqw));
        }

        public static LayoutElement Le(Component c, float prefWCqw = -1, float prefHCqw = -1, float flexW = -1, float flexH = -1, float minHCqw = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            if (prefWCqw >= 0) le.preferredWidth = Cqw.U(prefWCqw);
            if (prefHCqw >= 0) le.preferredHeight = Cqw.U(prefHCqw);
            if (minHCqw >= 0) le.minHeight = Cqw.U(minHCqw);
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        public static LayoutElement Ignore(Component c) { var le = c.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true; return le; }

        /// <summary>display:flex; flex-direction:column. <paramref name="stretch"/> = align-items:stretch (children fill the width) else children keep their own width.</summary>
        public static VerticalLayoutGroup V(Component c, float gapCqw = 0f, TextAnchor align = TextAnchor.UpperCenter, bool stretch = false,
            float padL = 0, float padR = 0, float padT = 0, float padB = 0)
        {
            Le(c, -1, -1, 0, 0);
            var g = c.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = Cqw.U(gapCqw); g.childAlignment = align;
            g.childControlWidth = true; g.childControlHeight = true; g.childForceExpandWidth = stretch; g.childForceExpandHeight = false;
            g.childScaleWidth = g.childScaleHeight = false;
            g.padding = new RectOffset(Mathf.RoundToInt(Cqw.U(padL)), Mathf.RoundToInt(Cqw.U(padR)), Mathf.RoundToInt(Cqw.U(padT)), Mathf.RoundToInt(Cqw.U(padB)));
            return g;
        }

        /// <summary>display:flex (row). <paramref name="stretchH"/> = align-items:stretch (the default), else children keep their height.</summary>
        public static HorizontalLayoutGroup H(Component c, float gapCqw = 0f, TextAnchor align = TextAnchor.MiddleCenter, bool stretchH = true,
            float padL = 0, float padR = 0, float padT = 0, float padB = 0)
        {
            Le(c, -1, -1, 0, 0);
            var g = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = Cqw.U(gapCqw); g.childAlignment = align;
            g.childControlWidth = true; g.childControlHeight = true; g.childForceExpandWidth = false; g.childForceExpandHeight = stretchH;
            g.childScaleWidth = g.childScaleHeight = false;
            g.padding = new RectOffset(Mathf.RoundToInt(Cqw.U(padL)), Mathf.RoundToInt(Cqw.U(padR)), Mathf.RoundToInt(Cqw.U(padT)), Mathf.RoundToInt(Cqw.U(padB)));
            return g;
        }

        public static RectTransform Row(Transform parent, string name, float gapCqw = 1f, TextAnchor align = TextAnchor.MiddleCenter, bool stretchH = true)
        { var r = Rect(parent, name); H(r, gapCqw, align, stretchH); return r; }

        public static RectTransform Col(Transform parent, string name, float gapCqw = 0f, TextAnchor align = TextAnchor.UpperCenter, bool stretch = false)
        { var r = Rect(parent, name); V(r, gapCqw, align, stretch); return r; }

        /// <summary>Plain rectangle (background-color only).</summary>
        public static Image Panel(Transform parent, string name, Color color, bool raycast = false)
        {
            var r = Rect(parent, name); var img = r.gameObject.AddComponent<Image>(); img.color = color; img.raycastTarget = raycast; return img;
        }

        /// <summary>border: Xcqw solid + background (content-box semantics are handled by the caller's padding, which must include the border).</summary>
        public static Box MakeBox(Transform parent, string name, Color bg, Color border, float borderCqw, bool raycast = false)
        {
            borderCqw = Cqw.Bw(borderCqw);
            var b = new Box { BorderCqw = borderCqw };
            b.Rt = Rect(parent, name);
            b.Bg = b.Rt.gameObject.AddComponent<Image>(); b.Bg.color = bg; b.Bg.raycastTarget = raycast;
            if (borderCqw > 0f)
            {
                float w = Cqw.U(borderCqw);
                b.Edges = new Image[4];
                for (int i = 0; i < 4; i++)
                {
                    var e = Rect(b.Rt, "Edge" + i); Ignore(e);
                    var img = e.gameObject.AddComponent<Image>(); img.color = border; img.raycastTarget = false; b.Edges[i] = img;
                    switch (i)
                    {
                        case 0: e.anchorMin = new Vector2(0, 1); e.anchorMax = new Vector2(1, 1); e.pivot = new Vector2(0.5f, 1); e.sizeDelta = new Vector2(0, w); break;
                        case 1: e.anchorMin = new Vector2(0, 0); e.anchorMax = new Vector2(1, 0); e.pivot = new Vector2(0.5f, 0); e.sizeDelta = new Vector2(0, w); break;
                        case 2: e.anchorMin = new Vector2(0, 0); e.anchorMax = new Vector2(0, 1); e.pivot = new Vector2(0, 0.5f); e.sizeDelta = new Vector2(w, 0); break;
                        default: e.anchorMin = new Vector2(1, 0); e.anchorMax = new Vector2(1, 1); e.pivot = new Vector2(1, 0.5f); e.sizeDelta = new Vector2(w, 0); break;
                    }
                    e.anchoredPosition = Vector2.zero;
                }
            }
            return b;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float sizeCqw, Color color, bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.Center,
            TextShadow shadow = TextShadow.None, bool wrap = false, float letterSpacingCqw = 0f, string name = "Text")
        {
            var r = Rect(parent, name);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            var f = OrigStyle.Font(bold); if (f != null) t.font = f;
            var m = OrigStyle.Material(bold, shadow); if (m != null) t.fontSharedMaterial = m;
            t.fontSize = Cqw.U(sizeCqw); t.color = color; t.alignment = align; t.richText = true; t.raycastTarget = false;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            t.characterSpacing = letterSpacingCqw / sizeCqw * 100f;     // TMP: 1/100 em
            t.text = text ?? "";
            if (wrap) r.gameObject.AddComponent<TextBox>();
            return t;
        }

        /// <summary>Wrapping paragraph limited to <paramref name="maxWidthCqw"/> (0 = take the parent's width).</summary>
        public static TextMeshProUGUI Para(Transform parent, string text, float sizeCqw, Color color, float maxWidthCqw, bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.Center,
            TextShadow shadow = TextShadow.None, float letterSpacingCqw = 0f)
        {
            var t = Label(parent, text, sizeCqw, color, bold, align, shadow, true, letterSpacingCqw);
            var tb = t.GetComponent<TextBox>();
            if (maxWidthCqw > 0f) tb.MaxWidth = Cqw.U(maxWidthCqw); else tb.Fill = true;
            return t;
        }

        public static void SetText(TMP_Text t, string s) { if (t != null && t.text != s) t.text = s; }
        public static void SetActive(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

        /// <summary>Rich-text colour wrap.</summary>
        public static string Tint(string s, Color c) => "<color=#" + ColorUtility.ToHtmlStringRGB(c) + ">" + s + "</color>";

        public static Image Icon(Transform parent, string key, float sizeCqw, string name = "Icon")
        {
            var r = Rect(parent, name); var img = r.gameObject.AddComponent<Image>();
            img.sprite = OrigIcons.Sprite(key); img.raycastTarget = false; img.preserveAspect = true;
            Le(r, sizeCqw, sizeCqw, 0, 0);
            r.sizeDelta = new Vector2(Cqw.U(sizeCqw), Cqw.U(sizeCqw));
            return img;
        }

        // ---------------------------------------------------------------- buttons

        /// <summary>.btn (red border) / .btn.ghost (grey border) with hover = red fill, optional .diff on-state.</summary>
        public static OrigButton Button(Transform parent, string text, Action click, bool ghost = false, float fontCqw = 1.5f, string name = "Btn",
            float padVCqw = 0.7f, float padHCqw = 1.8f, bool bold = false, float borderCqw = 0.2f)
        {
            borderCqw = Cqw.Bw(borderCqw);
            var box = MakeBox(parent, name, OrigColors.Panel, ghost ? OrigColors.Edge : OrigColors.Red, borderCqw, true);
            H(box.Rt, 0, TextAnchor.MiddleCenter, true, borderCqw + padHCqw, borderCqw + padHCqw, borderCqw + padVCqw, borderCqw + padVCqw);
            var lab = Label(box.Rt, text, fontCqw, Color.white, bold);
            var b = box.Rt.gameObject.AddComponent<OrigButton>();
            b.Box = box; b.Label = lab; b.NormalBorder = ghost ? OrigColors.Edge : OrigColors.Red; b.Click = click;
            b.Apply();
            return b;
        }

        // ---------------------------------------------------------------- checkbox, range, input

        /// <summary>.set: checkbox (2cqw, red when checked) + text.</summary>
        public static OrigCheck Check(Transform parent, string text, bool value, Action<bool> changed, float fontCqw = 1.7f)
        {
            var row = Rect(parent, "Set"); H(row, 1.2f, TextAnchor.MiddleCenter, false);
            var img = row.gameObject.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0); img.raycastTarget = true;
            var boxRt = Rect(row, "Box"); Le(boxRt, 2f, 2f, 0, 0);
            var bg = boxRt.gameObject.AddComponent<Image>(); bg.sprite = OrigSprites.RoundBox; bg.type = Image.Type.Sliced; bg.raycastTarget = false;
            var mark = Label(boxRt, "✓", 1.9f, Color.white, true); Fill(mark.rectTransform);
            var lab = Label(row, text, fontCqw, OrigColors.Text);
            var c = row.gameObject.AddComponent<OrigCheck>(); c.Bg = bg; c.Mark = mark; c.Label = lab; c.Changed = changed; c.Set(value, false);
            return c;
        }

        /// <summary>input[type=range] 0..100 step 5 in Chromium's default look (6 px track, blue fill and thumb).</summary>
        public static OrigRange Range(Transform parent, float widthCqw, int value, Action<int> changed)
        {
            var rt = Rect(parent, "Range"); Le(rt, widthCqw, 1.6f, 0, 0);
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true;
            var track = Rect(rt, "Track"); track.anchorMin = new Vector2(0, 0.5f); track.anchorMax = new Vector2(1, 0.5f); track.pivot = new Vector2(0.5f, 0.5f);
            track.sizeDelta = new Vector2(0, Cqw.U(0.32f)); track.anchoredPosition = Vector2.zero;
            var tImg = track.gameObject.AddComponent<Image>(); tImg.sprite = OrigSprites.RoundBox; tImg.type = Image.Type.Sliced; tImg.color = OrigColors.Hex("efefef"); tImg.raycastTarget = false;
            var fill = Rect(track, "Fill"); fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(1, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            var fImg = fill.gameObject.AddComponent<Image>(); fImg.sprite = OrigSprites.RoundBox; fImg.type = Image.Type.Sliced; fImg.color = OrigColors.Hex("0075ff"); fImg.raycastTarget = false;
            var thumb = Rect(rt, "Thumb"); thumb.sizeDelta = new Vector2(Cqw.U(0.72f), Cqw.U(0.72f));
            var thImg = thumb.gameObject.AddComponent<Image>(); thImg.sprite = OrigSprites.Circle; thImg.color = OrigColors.Hex("0075ff"); thImg.raycastTarget = false;
            var r = rt.gameObject.AddComponent<OrigRange>(); r.Fill = fill; r.Thumb = thumb; r.Changed = changed; r.SetValue(value, false);
            return r;
        }

        /// <summary>Text input (bg #17161b, 0.15cqw #3a3940 border, white text).</summary>
        public static TMP_InputField Input(Transform parent, float widthCqw, float fontCqw, bool password, string placeholder = "", string text = "", bool number = false)
        {
            var box = MakeBox(parent, "Input", OrigColors.Panel, OrigColors.Edge, 0.15f, true);
            Le(box.Rt, widthCqw, -1);
            float bwi = Cqw.Bw(0.15f);
            V(box.Rt, 0, TextAnchor.MiddleCenter, true, bwi + 0.6f, bwi + 0.6f, bwi + 0.3f, bwi + 0.3f);
            var view = Rect(box.Rt, "Viewport"); view.gameObject.AddComponent<RectMask2D>();
            var txt = Label(view, "", fontCqw, Color.white, false, TextAlignmentOptions.Left); Fill(txt.rectTransform);
            txt.textWrappingMode = TextWrappingModes.NoWrap; txt.raycastTarget = false;
            var ph = Label(view, placeholder, fontCqw, OrigColors.Hex("757575"), false, TextAlignmentOptions.Left, TextShadow.None, false, 0, "Placeholder"); Fill(ph.rectTransform);
            Le(view, -1, fontCqw * 1.2f, 1, 0);
            var inp = box.Rt.gameObject.AddComponent<TMP_InputField>();
            inp.textViewport = view; inp.textComponent = txt; inp.placeholder = ph; inp.targetGraphic = box.Bg; inp.transition = Selectable.Transition.None;
            inp.contentType = password ? TMP_InputField.ContentType.Password : number ? TMP_InputField.ContentType.DecimalNumber : TMP_InputField.ContentType.Standard;
            inp.lineType = TMP_InputField.LineType.SingleLine; inp.caretColor = Color.white; inp.customCaretColor = true; inp.caretWidth = 2;
            inp.selectionColor = new Color(0.2f, 0.4f, 1f, 0.5f);
            inp.text = text;
            return inp;
        }

        // ---------------------------------------------------------------- rows helpers

        /// <summary>CSS grid of fixed-width cells: rows are flex rows (cells stretch to the tallest of their row), cell width in cqw.</summary>
        public static RectTransform GridRow(Transform parent, string name, float gapCqw)
        {
            var r = Rect(parent, name); H(r, gapCqw, TextAnchor.UpperLeft, true); return r;
        }
    }

    /// <summary>The .btn: hover/focus = red fill, optional .on state (diff buttons, Frau Muschel), disabled look, click callback.</summary>
    public sealed class OrigButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Box Box; public TextMeshProUGUI Label; public Action Click;
        public Color NormalBorder = OrigColors.Red, OnColor = OrigColors.Red;
        public bool Interactable = true;
        bool _hover, _on;
        public bool On { get => _on; set { _on = value; Apply(); } }
        /// <summary>Fixed alpha of the whole button (disabled placeholders).</summary>
        public void SetDisabled(bool disabled)
        {
            Interactable = !disabled;
            if (!TryGetComponent<CanvasGroup>(out var cg)) cg = gameObject.AddComponent<CanvasGroup>();
            cg.alpha = disabled ? 0.4f : 1f;
            Apply();
        }
        public void SetOn(Color on) { OnColor = on; Apply(); }
        public void Apply()
        {
            if (Box == null) return;
            Color bg = OrigColors.Panel, border = NormalBorder;
            if (_on) { bg = OnColor; border = OnColor; }
            else if (_hover && Interactable) bg = OrigColors.Red;
            Box.SetColors(bg, border);
        }
        public void OnPointerEnter(PointerEventData e) { _hover = true; Apply(); }
        public void OnPointerExit(PointerEventData e) { _hover = false; Apply(); }
        void OnDisable() { _hover = false; Apply(); }
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !Interactable) return;
            Click?.Invoke();
        }
    }

    /// <summary>Checkbox row (.set): click anywhere on the row toggles.</summary>
    public sealed class OrigCheck : MonoBehaviour, IPointerClickHandler
    {
        public Image Bg; public TextMeshProUGUI Mark, Label; public Action<bool> Changed;
        public bool Value { get; private set; }
        public void Set(bool v, bool notify)
        {
            Value = v;
            Bg.color = v ? OrigColors.Red : OrigColors.Hex("efefef");
            Mark.enabled = v;
            if (notify) Changed?.Invoke(v);
        }
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Set(!Value, true); }
    }

    /// <summary>Range slider 0..100, step 5: click or drag sets the value, Changed fires on every change.</summary>
    public sealed class OrigRange : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public RectTransform Fill, Thumb; public Action<int> Changed;
        public int Value { get; private set; }
        public int Step = 5;

        public void SetValue(int v, bool notify)
        {
            v = Mathf.Clamp(Mathf.RoundToInt(v / (float)Step) * Step, 0, 100);
            bool changed = v != Value; Value = v;
            float f = v / 100f;
            Fill.anchorMax = new Vector2(f, 1f);
            var rt = (RectTransform)transform; float w = rt.rect.width, th = Thumb.rect.width;
            Thumb.anchorMin = Thumb.anchorMax = new Vector2(0, 0.5f); Thumb.pivot = new Vector2(0.5f, 0.5f);
            Thumb.anchoredPosition = new Vector2(th * 0.5f + f * Mathf.Max(0, w - th), 0);
            if (notify && changed) Changed?.Invoke(v);
        }

        /// <summary>Pointer x (screen) -> value.</summary>
        public void Pointer(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp);
            float w = rt.rect.width, th = Thumb.rect.width;
            float f = Mathf.Clamp01((lp.x - rt.rect.xMin - th * 0.5f) / Mathf.Max(1f, w - th));
            SetValue(Mathf.RoundToInt(f * 100f), true);
        }
        void OnRectTransformDimensionsChange() { if (Fill != null && Thumb != null) SetValue(Value, false); }
        public void OnPointerDown(PointerEventData e) { Pointer(e); }
        public void OnDrag(PointerEventData e) { Pointer(e); }
    }

    /// <summary>translateY(-0.3cqw) on hover (.lvcard:hover), applied after the layout pass so layout groups do not undo it.</summary>
    public sealed class HoverLift : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image Bg; public Color Normal, Hover; public float LiftCqw = 0.3f;
        bool _on; Vector3 _base; bool _applied;
        static readonly List<HoverLift> Live = new List<HoverLift>();
        static bool _hooked;

        void OnEnable() { Live.Add(this); if (!_hooked) { _hooked = true; Canvas.willRenderCanvases += PostLayout; } }
        void OnDisable() { Live.Remove(this); _on = false; _applied = false; if (Bg != null) Bg.color = Normal; }
        public void OnPointerEnter(PointerEventData e) { _on = true; if (Bg != null) Bg.color = Hover; }
        public void OnPointerExit(PointerEventData e) { _on = false; if (Bg != null) Bg.color = Normal; }

        static void PostLayout()
        {
            for (int i = 0; i < Live.Count; i++)
            {
                var h = Live[i]; if (h == null) continue;
                var rt = (RectTransform)h.transform;
                // layout wrote the base position this frame when it was dirty; otherwise our previous lift is still applied
                var p = rt.localPosition;
                if (h._applied) p.y -= Cqw.U(h.LiftCqw);
                h._applied = false;
                if (h._on) { p.y += Cqw.U(h.LiftCqw); h._applied = true; }
                rt.localPosition = p;
            }
        }
    }

    /// <summary>Shows a small text box near the pointer (native title tooltip / cursor:help of the original).</summary>
    public sealed class OrigTooltip : MonoBehaviour
    {
        RectTransform _rt, _game; TextMeshProUGUI _t; GameObject _go;
        public static OrigTooltip Create(Transform gameRoot)
        {
            var r = OK.Rect(gameRoot, "Tooltip");
            var tip = r.gameObject.AddComponent<OrigTooltip>();
            var box = OK.MakeBox(r, "Box", OrigColors.Hex("1c1b22"), OrigColors.Hex("5a5964"), 0.1f);
            OK.V(box.Rt, 0, TextAnchor.UpperLeft, true, 0.1f + 0.5f, 0.1f + 0.5f, 0.1f + 0.3f, 0.1f + 0.3f);
            tip._t = OK.Para(box.Rt, "", 1.2f, OrigColors.Text, 34f, false, TextAlignmentOptions.Left);
            var fit = r.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var lg = r.gameObject.AddComponent<VerticalLayoutGroup>(); lg.childControlWidth = lg.childControlHeight = true; lg.childForceExpandWidth = lg.childForceExpandHeight = false;
            box.Rt.SetParent(r, false);
            tip._rt = r; tip._game = (RectTransform)gameRoot; tip._go = r.gameObject;
            r.pivot = new Vector2(0, 1); r.anchorMin = r.anchorMax = Vector2.zero;
            tip._go.SetActive(false);
            return tip;
        }

        public void Show(string text, Vector2 screenPos)
        {
            if (string.IsNullOrEmpty(text)) { Hide(); return; }
            _t.text = text; _go.SetActive(true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_game, screenPos, null, out var lp);
            lp += new Vector2(0, 0);
            _rt.anchoredPosition = lp + new Vector2(Cqw.U(1.1f), -Cqw.U(1.4f));
            LayoutRebuilder.ForceRebuildLayoutImmediate(_rt);
            var rect = _rt.rect; var pos = _rt.anchoredPosition;     // keep inside the game box
            if (pos.x + rect.width > Cqw.DesignWidth) pos.x = Cqw.DesignWidth - rect.width;
            if (pos.y - rect.height < 0) pos.y = rect.height;
            _rt.anchoredPosition = pos;
        }

        public void Hide() { if (_go != null) _go.SetActive(false); }
    }

    /// <summary>
    /// Reports pointer enter/exit of its element (true/false) and "exit" when the element is hidden mid-hover, so a
    /// hint shown on hover never sticks. Sits next to the element's own hover handler (Unity calls both).
    /// </summary>
    public sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action<bool> Changed;
        bool _on;
        public void OnPointerEnter(PointerEventData e) { _on = true; Changed?.Invoke(true); }
        public void OnPointerExit(PointerEventData e) { Set(false); }
        void OnDisable() { Set(false); }
        void Set(bool v) { if (_on == v) return; _on = v; Changed?.Invoke(v); }
    }

    /// <summary>Hover source for <see cref="OrigTooltip"/>: shows <see cref="Text"/> while the pointer is over the element.</summary>
    public sealed class TipSource : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
    {
        public OrigTooltip Tip; public Func<string> Text;
        public void OnPointerEnter(PointerEventData e) { Tip?.Show(Text?.Invoke(), e.position); }
        public void OnPointerMove(PointerEventData e) { if (Tip != null && gameObject.activeInHierarchy) Tip.Show(Text?.Invoke(), e.position); }
        public void OnPointerExit(PointerEventData e) { Tip?.Hide(); }
        void OnDisable() { Tip?.Hide(); }
    }

    /// <summary>Scroll view whose height follows its content up to a maximum (overflow-y:auto with max-height).</summary>
    public sealed class AutoHeightScroll : MonoBehaviour, ILayoutElement
    {
        public RectTransform Content; public float MaxHeight, PrefWidth;
        public float minWidth => 0; public float preferredWidth => PrefWidth; public float flexibleWidth => -1;
        public float minHeight => 0; public float flexibleHeight => -1; public int layoutPriority => 10;
        public float preferredHeight => Mathf.Min(MaxHeight, LayoutUtility.GetPreferredHeight(Content));
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }
    }
}

using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// Tiny uGUI factory: builds rounded panels, chunky labels, 3D buttons, bars, icons and chips from code
    /// using <see cref="UiTheme"/> and <see cref="UiSprites"/>. Why: the whole UI is created at runtime
    /// (no prefabs), so the style lives here and in the theme; screens only compose these pieces.
    /// </summary>
    public static class UiKit
    {
        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform r, float pad = 0f)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
        }

        /// <summary>Anchors a rect to a corner/edge by anchor and pivot (same values) with an offset and size.</summary>
        public static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = size;
        }

        /// <summary>Flat plain panel (full-screen overlays, invisible layout containers).</summary>
        public static Image Panel(Transform parent, string name, Color color)
        {
            var r = Rect(parent, name);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color; img.raycastTarget = color.a > 0.01f;
            return img;
        }

        /// <summary>Image with a sprite (9-sliced when the sprite has borders), tinted by <paramref name="color"/>.</summary>
        public static Image Sprite(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
        {
            var r = Rect(parent, name);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = raycast;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        /// <summary>Rounded purple panel with dark outline and bright rim.</summary>
        public static Image Round(Transform parent, string name, Color tint, bool raycast = false)
        {
            var p = Sprite(parent, name, UiSprites.Panel, tint, raycast);
            AddEdge(p, UiSprites.Edge, UiTheme.EdgeMagenta, tint.a);
            return p;
        }

        /// <summary>Overlays a thin neon edge ring (child "Edge") on a dark panel/chip; skipped for bright tints.</summary>
        public static void AddEdge(Image host, Sprite ring, Color edge, float hostAlpha = 1f)
        {
            if (host.color.r * 0.3f + host.color.g * 0.6f + host.color.b * 0.1f > 0.38f) return;
            var e = Sprite(host.transform, "Edge", ring, edge);
            Stretch(e.rectTransform);
            var le = e.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true;
        }

        /// <summary>Icon image by <see cref="UiSprites.Icon"/> name, fixed size when used in layouts.</summary>
        /// <summary>Soft glow halo image; <paramref name="spread"/> scales how far the falloff reaches (bigger = softer).</summary>
        public static Image GlowImage(Transform parent, string name, Color color, float spread = 3f)
        {
            var g = Sprite(parent, name, UiSprites.Glow, color);
            g.pixelsPerUnitMultiplier = 1f / spread;
            return g;
        }

        public static Image Icon(Transform parent, string icon, float size, string name = "Icon")
        {
            var img = Sprite(parent, name, UiSprites.Icon(icon), Color.white);
            img.preserveAspect = true;
            FixedSize(img, size, size);
            return img;
        }

        public static void SetIcon(Image img, string icon) { if (img != null) { var s = UiSprites.Icon(icon); if (img.sprite != s) img.sprite = s; } }

        public static TextMeshProUGUI Label(Transform parent, string text, int size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var r = Rect(parent, "Text");
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (UiTheme.Font != null) t.font = UiTheme.Font;
            // the display font has one weight; Bold would only smear the SDF, so keep italic only
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = (style & FontStyles.Italic);
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow;
            t.characterSpacing = 1f;
            return t;
        }

        /// <summary>Chunky 3D button with a centred label, hover/press squash; returns the Button, label via <paramref name="label"/>.</summary>
        public static Button MakeButton(Transform parent, string name, Color color, UnityAction onClick, out TextMeshProUGUI label,
            float width = 420f, float height = 72f, int size = UiTheme.SizeBody)
        {
            var img = Sprite(parent, name, UiSprites.Button, color, true);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height; le.minWidth = width; le.minHeight = height;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img; b.transition = Selectable.Transition.ColorTint;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f); cb.pressedColor = new Color(0.82f, 0.82f, 0.88f);
            cb.selectedColor = Color.white; cb.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.9f); cb.colorMultiplier = 1f; cb.fadeDuration = 0.05f; b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            img.gameObject.AddComponent<ButtonFx>();
            var strip = Sprite(img.transform, "Accent", UiSprites.Plain, UiTheme.AccentCyan);
            strip.rectTransform.anchorMin = new Vector2(0, 0.5f); strip.rectTransform.anchorMax = new Vector2(0, 0.5f); strip.rectTransform.pivot = new Vector2(0, 0.5f);
            strip.rectTransform.anchoredPosition = new Vector2(16f, 5f); strip.rectTransform.sizeDelta = new Vector2(6f, height * 0.5f);
            strip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            img.gameObject.AddComponent<SteelAccent>().Strip = strip;
            label = Label(img.transform, "", size, UiTheme.Text, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 8f);
            label.rectTransform.offsetMin = new Vector2(10f, 14f); label.rectTransform.offsetMax = new Vector2(-10f, -4f);   // clear of the 3D lip
            label.textWrappingMode = TextWrappingModes.NoWrap; label.enableAutoSizing = true; label.fontSizeMin = size * 0.6f; label.fontSizeMax = size;
            return b;
        }

        public static RectTransform VBox(Transform parent, string name, float spacing = 12f, TextAnchor align = TextAnchor.MiddleCenter, bool fitHeight = false)
        {
            var r = Rect(parent, name);
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.childAlignment = align;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = false; v.childForceExpandHeight = false;
            if (fitHeight) r.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return r;
        }

        public static RectTransform HBox(Transform parent, string name, float spacing = 20f, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var r = Rect(parent, name);
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing; h.childAlignment = align;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return r;
        }

        public static void FixedSize(Component c, float w, float h)
        {
            var le = c.GetComponent<LayoutElement>(); if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w; le.preferredHeight = h; le.minWidth = w; le.minHeight = h;
        }

        public static void Gap(Transform parent, float h) { var r = Rect(parent, "Gap"); FixedSize(r, 1, h); }

        /// <summary>
        /// Rounded bar: dark pill with outline, inner mask, glossy gradient fill. Returns the fill image
        /// (set it with <see cref="SetBar"/>); <see cref="BarRoot"/> gives the whole bar for show/hide.
        /// </summary>
        public static Image Bar(Transform parent, string name, Color fill, float width, float height)
        {
            var back = Sprite(parent, name, UiSprites.Pill, UiTheme.BarBack);
            FixedSize(back, width, height);
            AddEdge(back, UiSprites.EdgePill, new Color(UiTheme.EdgeCyan.r, UiTheme.EdgeCyan.g, UiTheme.EdgeCyan.b, 0.4f));
            var inner = Sprite(back.transform, "Inner", UiSprites.PlainPill, Color.white);
            Stretch(inner.rectTransform, 3.5f);
            var m = inner.gameObject.AddComponent<Mask>(); m.showMaskGraphic = false;
            var f = Sprite(inner.transform, "Fill", UiSprites.BarFill, fill);
            Stretch(f.rectTransform);
            f.rectTransform.pivot = new Vector2(0, 0.5f);
            return f;
        }

        public static GameObject BarRoot(Image fill) => fill.transform.parent.parent.gameObject;

        public static void SetBar(Image fill, float t)
        {
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        }

        /// <summary>Round coloured badge (circle with outline) with a centred label (e.g. level number).</summary>
        public static Image BadgeCircle(Transform parent, string name, Color color, float size, out TextMeshProUGUI label, int fontSize)
        {
            var b = Sprite(parent, name, UiSprites.Badge, color);
            FixedSize(b, size, size);
            label = Label(b.transform, "", fontSize, UiTheme.Text, TextAlignmentOptions.Center);
            Stretch(label.rectTransform); label.textWrappingMode = TextWrappingModes.NoWrap;
            return b;
        }

        /// <summary>Pill-shaped chip with optional icon and text, for HUD counters and modifier chips.</summary>
        public static Image Chip(Transform parent, string name, Color color, float width, float height, string icon, out TextMeshProUGUI label, int fontSize,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var c = Sprite(parent, name, UiSprites.Pill, color);
            FixedSize(c, width, height);
            AddEdge(c, UiSprites.EdgePill, UiTheme.EdgeCyan);
            float pad = height * 0.22f; float x = pad + 2f;
            if (icon != null)
            {
                var ic = Sprite(c.transform, "Icon", UiSprites.Icon(icon), Color.white);
                ic.preserveAspect = true; float s = height * 1.05f;
                Place(ic.rectTransform, new Vector2(0, 0.5f), new Vector2(pad - 4f, 0), new Vector2(s, s));
                x = pad + s - 2f;
            }
            label = Label(c.transform, "", fontSize, UiTheme.Text, align);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(x, 2f); label.rectTransform.offsetMax = new Vector2(-pad, 0f);
            label.textWrappingMode = TextWrappingModes.NoWrap; label.enableAutoSizing = true; label.fontSizeMax = fontSize; label.fontSizeMin = fontSize * 0.55f;
            return c;
        }

        /// <summary>
        /// Discrete segmented slider (all option labels on the track, draggable knob snapping to stops, click to jump,
        /// arrow keys step). <paramref name="get"/> returns the selected index, <paramref name="set"/> receives the new one.
        /// Call Refresh() after the value changed elsewhere and SetOptions(labels) after a language/theme change.
        /// </summary>
        public static OptionSlider OptionSlider(Transform parent, string name, float width, float height, string[] optionLabels,
            Func<int> get, Action<int> set, int fontSize = UiTheme.SizeBody)
        {
            var bg = Sprite(parent, name, UiSprites.Pill, UiTheme.BarBack, true);
            FixedSize(bg, width, height);
            bg.rectTransform.sizeDelta = new Vector2(width, height);
            AddEdge(bg, UiSprites.EdgePill, new Color(UiTheme.EdgeCyan.r, UiTheme.EdgeCyan.g, UiTheme.EdgeCyan.b, 0.4f));
            var knob = Sprite(bg.transform, "Knob", UiSprites.Pill, UiTheme.Accent);
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = knob.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            knob.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var lab = Label(knob.transform, "", fontSize, UiTheme.Text, TextAlignmentOptions.Center);
            lab.rectTransform.anchorMin = lab.rectTransform.anchorMax = lab.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var s = bg.gameObject.AddComponent<OptionSlider>();
            s.Init(knob.rectTransform, lab, fontSize, get, set, optionLabels);
            return s;
        }

        public static void SetText(TMP_Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        public static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        /// <summary>Adds the open animation (overshoot scale-in, unscaled time) to a screen's content root.</summary>
        public static PopIn AddPop(Component c, float delay = 0f, float from = 0.6f)
        {
            var p = c.gameObject.AddComponent<PopIn>(); p.Delay = delay; p.From = from; return p;
        }
    }
}

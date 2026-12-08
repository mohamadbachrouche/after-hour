using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// Tiny uGUI factory: builds panels, labels, buttons and bars from code using <see cref="UiTheme"/>.
    /// Why: the whole UI is created at runtime (no prefabs yet), so a style pass only touches the theme
    /// or this class.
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

        public static Image Panel(Transform parent, string name, Color color)
        {
            var r = Rect(parent, name);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color; img.raycastTarget = color.a > 0.01f;
            return img;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, int size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            var r = Rect(parent, "Text");
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (UiTheme.Font != null) t.font = UiTheme.Font;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>Button with a centred label; returns the Button, label via <paramref name="label"/>.</summary>
        public static Button MakeButton(Transform parent, string name, Color color, UnityAction onClick, out TextMeshProUGUI label,
            float width = 420f, float height = 72f, int size = UiTheme.SizeBody)
        {
            var img = Panel(parent, name, color);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.preferredHeight = height; le.minWidth = width; le.minHeight = height;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f); cb.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.8f); b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            label = Label(img.transform, "", size, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(label.rectTransform, 8f);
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
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w; le.preferredHeight = h; le.minWidth = w; le.minHeight = h;
        }

        public static void Gap(Transform parent, float h) { var r = Rect(parent, "Gap"); FixedSize(r, 1, h); }

        /// <summary>Horizontal bar with a left-anchored fill; set fill with <see cref="SetBar"/>.</summary>
        public static Image Bar(Transform parent, string name, Color fill, float width, float height)
        {
            var back = Panel(parent, name, UiTheme.BarBack);
            FixedSize(back, width, height);
            var f = Panel(back.transform, "Fill", fill);
            f.raycastTarget = false;
            Stretch(f.rectTransform);
            f.rectTransform.pivot = new Vector2(0, 0.5f);
            return f;
        }

        public static void SetBar(Image fill, float t)
        {
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        }

        public static void SetText(TMP_Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        public static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}

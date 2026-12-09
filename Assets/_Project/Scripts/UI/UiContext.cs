using System.Collections.Generic;
using System.Text;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// What every UI screen needs: the arena (read-only view of the simulation), null-safe access to the
    /// arena services, and a few shared text helpers (item names, stat lines). Screens never write
    /// simulation state; player decisions go through <see cref="IRunFlow"/>.
    /// </summary>
    public sealed class UiContext
    {
        public Arena Arena;
        public System.Action OpenSettings, StartRun, QuitRun, ToTitle;
        public GameConfig Config => Arena.Config;
        public IRunFlow Flow => Arena.Get<IRunFlow>();
        public IShopView Shop => Arena.Get<IShopView>();
        public IWaveInfo Waves => Arena.Get<IWaveInfo>();
        public IPlayerInfo Player => Arena.Get<IPlayerInfo>();
        public RunState Run => Arena.Run;

        public string ItemName(string id) => Loc.T("item." + id + ".name");
        public string ItemDesc(string id) => Loc.T("item." + id + ".desc");

        /// <summary>Config fallback for item/upgrade texts (German original names).</summary>
        public string ConfigFallback(string key, string lang)
        {
            if (Arena == null || Arena.Config == null || !key.StartsWith("item.")) return null;
            int dot = key.LastIndexOf('.');
            if (dot <= 5) return null;
            var it = Arena.Config.Economy.Item(key.Substring(5, dot - 5));
            if (it == null) return null;
            var suffix = key.Substring(dot + 1);
            return suffix == "name" ? it.nameDe : suffix == "desc" ? it.descDe : null;
        }

        public static string Signed(float v)
        {
            return (v >= 0 ? "+" : "") + (Mathf.Abs(v - Mathf.Round(v)) < 0.01f ? Mathf.Round(v).ToString("0") : v.ToString("0.##"));
        }

        public string StatLines(ItemDef it)
        {
            if (it == null || it.stats == null) return "";
            var sb = new StringBuilder();
            foreach (var s in it.stats)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(ColoredStat(s.stat, s.value));
            }
            return sb.ToString();
        }

        /// <summary>"+5 Max life" in green, "-3 Speed" in red (lower dash cooldown counts as good).</summary>
        public static string ColoredStat(string stat, float value)
        {
            bool good = stat == "dashCdPct" ? value <= 0 : value >= 0;
            return "<color=#" + (good ? "6BFF7A" : "FF6B6B") + ">" + Signed(value) + " " + Loc.T("stat." + stat) + "</color>";
        }

        public string AbilityName(string id) => Loc.T("ability." + id);

        /// <summary>Full cooldown (s) of a movement/Q ability, for converting the 0..1 cooldown to seconds.</summary>
        public float AbilityCooldown(string id)
        {
            var a = Arena.Config.Abilities;
            switch (id)
            {
                case "dash": return Run.Stats != null ? Run.Stats.dashCd : Arena.Config.Tuning.dashCooldown;
                case "bats": return a.batsCd;
                case "mist": return a.mistCd;
                case "surf": return a.surfCd;
                case "subwoofer": return a.subwooferCd;
                case "hypnose": return a.hypnoseCd;
            }
            return 0f;
        }
    }

    /// <summary>
    /// One selectable card (shop item, level-up upgrade, chest ability): rarity-coloured frame, name ribbon,
    /// icon medallion, description, coloured stat lines and a price button with token icon. Built once and
    /// refilled with <see cref="Set"/> so offers cost no allocations beyond strings. Legendary/mythic
    /// tiers get a pulsing glow; hover wiggles, deal-in overshoots (unscaled time).
    /// </summary>
    public sealed class Card
    {
        public GameObject Root;
        Image _frame, _inner, _ribbon, _medal, _icon, _glow, _priceChip, _soldDim;
        TextMeshProUGUI _name, _tag, _desc, _stats, _price, _sold;
        GameObject _priceGo, _soldGo, _medalGo;
        Button _button;
        UnityAction _click;

        public static Card Create(Transform parent, float w = 400f, float h = 520f, float delay = 0f)
        {
            var c = new Card();
            var holder = UiKit.Rect(parent, "CardSlot"); UiKit.FixedSize(holder, w, h);
            var root = UiKit.Rect(holder, "Card"); UiKit.Stretch(root); c.Root = root.gameObject;
            var fx = c.Root.AddComponent<CardFx>(); fx.Delay = delay;
            c._glow = UiKit.GlowImage(root, "Glow", Color.white, 1f);
            UiKit.Stretch(c._glow.rectTransform, -44f);
            c._glow.gameObject.AddComponent<Pulse>().ScaleAmp = 0.03f;
            c._frame = UiKit.Sprite(root, "Frame", UiSprites.Panel, Color.gray, true);
            UiKit.Stretch(c._frame.rectTransform);
            c._button = c._frame.gameObject.AddComponent<Button>();
            c._button.targetGraphic = c._frame;
            var colors = c._button.colors; colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f); colors.disabledColor = new Color(0.7f, 0.7f, 0.7f); colors.fadeDuration = 0.05f;
            c._button.colors = colors;
            c._button.onClick.AddListener(() => c._click?.Invoke());
            c._inner = UiKit.Sprite(c._frame.transform, "Inner", UiSprites.Panel, UiTheme.PanelDark);
            UiKit.Stretch(c._inner.rectTransform, 9f);
            var v = UiKit.VBox(c._inner.transform, "Content", 8f, TextAnchor.UpperCenter);
            UiKit.Stretch(v, 12f);
            bool small = h < 450f;
            float iw = w - 48f;
            // name ribbon
            c._ribbon = UiKit.Sprite(v, "Ribbon", UiSprites.Pill, Color.gray);
            UiKit.FixedSize(c._ribbon, iw, small ? 56 : 64);
            c._name = UiKit.Label(c._ribbon.transform, "", small ? 30 : 32, UiTheme.Text, TextAlignmentOptions.Center);
            UiKit.Stretch(c._name.rectTransform); c._name.rectTransform.offsetMin = new Vector2(14, 6); c._name.rectTransform.offsetMax = new Vector2(-14, -2);
            c._name.enableAutoSizing = true; c._name.fontSizeMax = small ? 30 : 32; c._name.fontSizeMin = 18; c._name.textWrappingMode = TextWrappingModes.Normal;
            // icon medallion
            float ms = small ? 96 : 112;
            c._medal = UiKit.Sprite(v, "Medal", UiSprites.Badge, Color.gray); UiKit.FixedSize(c._medal, ms, ms); c._medalGo = c._medal.gameObject;
            c._icon = UiKit.Sprite(c._medal.transform, "Icon", UiSprites.Icon("star"), Color.white);
            c._icon.preserveAspect = true; UiKit.Stretch(c._icon.rectTransform, ms * 0.18f);
            c._tag = Add(v, 24, UiTheme.TextDim, 30, iw);
            c._desc = Add(v, 24, UiTheme.Text, 60, iw); var dle = c._desc.GetComponent<LayoutElement>(); dle.flexibleHeight = 1f; dle.minHeight = 50; dle.preferredHeight = 50;
            c._desc.alignment = TextAlignmentOptions.Top; c._desc.enableAutoSizing = true; c._desc.fontSizeMax = 24; c._desc.fontSizeMin = 16;
            c._stats = Add(v, 26, UiTheme.Good, small ? 60 : 100, iw); c._stats.richText = true;
            c._stats.alignment = TextAlignmentOptions.Center; c._stats.lineSpacing = -6f;
            c._stats.enableAutoSizing = true; c._stats.fontSizeMax = 26; c._stats.fontSizeMin = 16;
            // price button (token icon + amount)
            c._priceChip = UiKit.Sprite(v, "Price", UiSprites.Button, UiTheme.ButtonGreen);
            UiKit.FixedSize(c._priceChip, iw * 0.78f, 62); c._priceGo = c._priceChip.gameObject;
            var ic = UiKit.Sprite(c._priceChip.transform, "Token", UiSprites.Icon("coin"), Color.white); ic.preserveAspect = true;
            UiKit.Place(ic.rectTransform, new Vector2(0, 0.5f), new Vector2(14, 5), new Vector2(46, 46));
            c._price = UiKit.Label(c._priceChip.transform, "", 34, UiTheme.Text, TextAlignmentOptions.Center);
            UiKit.Stretch(c._price.rectTransform); c._price.rectTransform.offsetMin = new Vector2(56, 12); c._price.rectTransform.offsetMax = new Vector2(-10, -2);
            c._price.textWrappingMode = TextWrappingModes.NoWrap;
            // sold overlay
            c._soldDim = UiKit.Sprite(c._frame.transform, "SoldDim", UiSprites.Panel, new Color(0.1f, 0.06f, 0.2f, 0.82f));
            UiKit.Stretch(c._soldDim.rectTransform); c._soldGo = c._soldDim.gameObject;
            c._sold = UiKit.Label(c._soldDim.transform, "", 64, UiTheme.Bad, TextAlignmentOptions.Center);
            UiKit.Stretch(c._sold.rectTransform); c._sold.rectTransform.localRotation = Quaternion.Euler(0, 0, 12f);
            c._soldGo.SetActive(false);
            return c;
        }

        static TextMeshProUGUI Add(Transform p, int size, Color col, float h, float w)
        {
            var t = UiKit.Label(p, "", size, col, TextAlignmentOptions.Top);
            UiKit.FixedSize(t.rectTransform, w, h);
            return t;
        }

        /// <param name="price">Token amount text; empty hides the price button.</param>
        /// <param name="icon">Icon name from <see cref="UiSprites.Icon"/> for the medallion.</param>
        /// <param name="tier">Rarity tier 0..4 (3 and 4 glow).</param>
        public void Set(Color frame, string name, string tag, string desc, string stats, string price, bool interactable, UnityAction click,
            string icon = "star", int tier = 0, bool affordable = true, string soldText = null)
        {
            bool sold = !string.IsNullOrEmpty(soldText);
            _frame.color = frame;
            _ribbon.color = frame;
            _medal.color = Color.Lerp(frame, Color.black, 0.15f);
            UiKit.SetIcon(_icon, icon ?? "star");
            UiKit.SetText(_name, name); UiKit.SetText(_tag, tag); UiKit.SetText(_desc, desc);
            UiKit.SetText(_stats, stats); UiKit.SetText(_price, price);
            _tag.color = Color.Lerp(frame, Color.white, 0.45f);
            UiKit.SetActive(_priceGo, !string.IsNullOrEmpty(price));
            _priceChip.color = affordable ? UiTheme.ButtonGreen : UiTheme.ButtonDisabled;
            _glow.color = new Color(frame.r, frame.g, frame.b, tier >= 3 ? 0.75f : 0f);
            _glow.gameObject.SetActive(tier >= 3);
            UiKit.SetActive(_soldGo, sold); UiKit.SetText(_sold, soldText ?? "");
            _button.interactable = interactable;
            _click = click;
        }
    }

    /// <summary>Base of the overlay screens: a root object shown/hidden by <see cref="UIRoot"/> and refreshed while visible.</summary>
    public abstract class UiScreen
    {
        public GameObject Root { get; protected set; }
        protected UiContext Ctx;
        public bool Visible => Root != null && Root.activeSelf;

        public void Init(UiContext ctx, Transform canvas) { Ctx = ctx; Build(canvas); }
        protected abstract void Build(Transform canvas);
        /// <summary>Re-reads state into labels (called on show, on phase/language change and ~10x per second while visible).</summary>
        public abstract void Refresh();
        public virtual void SetVisible(bool on)
        {
            if (Root == null) return;
            bool was = Root.activeSelf;
            Root.SetActive(on);
            if (on) Refresh();
            else if (was) OnHidden();
        }
        protected virtual void OnHidden() { }

        protected static Image FullOverlay(Transform canvas, string name, Color col)
        {
            var o = UiKit.Panel(canvas, name, col);
            UiKit.Stretch(o.rectTransform);
            return o;
        }
    }
}

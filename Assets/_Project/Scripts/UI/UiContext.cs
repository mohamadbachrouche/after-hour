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
        public System.Action OpenSettings, StartRun, QuitRun;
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
                sb.Append(Signed(s.value)).Append(' ').Append(Loc.T("stat." + s.stat));
            }
            return sb.ToString();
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
    /// One selectable card (shop item, level-up upgrade, chest ability) with a rarity-coloured frame.
    /// Built once and refilled with <see cref="Set"/> so offers cost no allocations beyond strings.
    /// </summary>
    public sealed class Card
    {
        public GameObject Root;
        Image _frame, _inner;
        TextMeshProUGUI _name, _tag, _desc, _stats, _price;
        Button _button;
        UnityAction _click;

        public static Card Create(Transform parent, float w = 400f, float h = 520f)
        {
            var c = new Card();
            c._frame = UiKit.Panel(parent, "Card", Color.gray);
            c.Root = c._frame.gameObject;
            UiKit.FixedSize(c._frame, w, h);
            c._button = c.Root.AddComponent<Button>();
            c._button.targetGraphic = c._frame;
            var colors = c._button.colors; colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f); colors.disabledColor = new Color(0.6f, 0.6f, 0.6f);
            c._button.colors = colors;
            c._button.onClick.AddListener(() => c._click?.Invoke());
            c._inner = UiKit.Panel(c.Root.transform, "Inner", new Color(0.07f, 0.06f, 0.09f, 1f));
            c._inner.raycastTarget = false;
            UiKit.Stretch(c._inner.rectTransform, 6f);
            var v = UiKit.VBox(c._inner.transform, "Content", 10f, TextAnchor.UpperCenter);
            UiKit.Stretch(v, 16f);
            c._name = Add(v, UiTheme.SizeH2 - 6, UiTheme.Text, FontStyles.Bold, 110);
            c._tag = Add(v, UiTheme.SizeSmall, UiTheme.TextDim, FontStyles.Normal, 30);
            c._desc = Add(v, UiTheme.SizeSmall + 2, UiTheme.Text, FontStyles.Normal, 130);
            c._stats = Add(v, UiTheme.SizeSmall + 2, UiTheme.Good, FontStyles.Normal, 120);
            c._price = Add(v, UiTheme.SizeH2 - 8, UiTheme.Marks, FontStyles.Bold, 50);
            return c;
        }

        static TextMeshProUGUI Add(Transform p, int size, Color col, FontStyles st, float h)
        {
            var t = UiKit.Label(p, "", size, col, TextAlignmentOptions.Top, st);
            UiKit.FixedSize(t.rectTransform, 360, h);
            return t;
        }

        public void Set(Color frame, string name, string tag, string desc, string stats, string price, bool interactable, UnityAction click)
        {
            _frame.color = frame;
            UiKit.SetText(_name, name); UiKit.SetText(_tag, tag); UiKit.SetText(_desc, desc);
            UiKit.SetText(_stats, stats); UiKit.SetText(_price, price);
            _tag.color = frame;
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

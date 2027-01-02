using System.Globalization;
using System.Text;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// What every UI screen needs: the arena (read-only view of the simulation), null-safe access to the arena
    /// services, the shared tooltip and a few shared text helpers (item names, stat lines). Screens never write
    /// simulation state; player decisions go through <see cref="IRunFlow"/>.
    /// </summary>
    public sealed class UiContext
    {
        public Arena Arena;
        public System.Action OpenSettings, CloseSettings, ToggleMenu, StartRun, ContinueRun, QuitRun, ToTitle;
        public OrigTooltip Tip;
        /// <summary>The music player (own songs, song map); null when the game runs without audio.</summary>
        public AfterHour.Audio.MusicPlayer Music;
        public AfterHour.Audio.OwnSongs Songs => Music != null ? Music.Own : null;
        /// <summary>True while no run is going on, so the "Einstellungen" overlay shows only the settings (start / game over / win).</summary>
        public System.Func<bool> SettingsOnly;
        /// <summary>Best wave cleared so far. The run flow stores it (on a win and on game over); the UI only shows it.</summary>
        public int BestWave => Arena.Get<AfterHour.Items.RunFlow>()?.BestWave ?? 0;
        public GameConfig Config => Arena.Config;
        public IRunFlow Flow => Arena.Get<IRunFlow>();
        public IShopView Shop => Arena.Get<IShopView>();
        public IWaveInfo Waves => Arena.Get<IWaveInfo>();
        public IPlayerInfo Player => Arena.Get<IPlayerInfo>();
        public RunState Run => Arena.Run;

        public string ItemName(string id) => Loc.T("item." + id + ".name");

        /// <summary>Description of an item; empty for the pure-stat items of the original (they have no description).</summary>
        public string ItemDesc(string id)
        {
            var it = Arena.Config.Economy.Item(id);
            if (it != null && string.IsNullOrEmpty(it.descDe)) return "";
            return Loc.T("item." + id + ".desc");
        }

        /// <summary>The button click sound of the original (`ui`), played for the start, pause, game-over, win and intermission buttons.</summary>
        public void Click() { Arena?.Events.RaiseCue(Cue.UiClick, Vector2.zero); }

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

        /// <summary>"+5" / "-3.5" (used by the world art for floating numbers).</summary>
        public static string Signed(float v)
        {
            return (v >= 0 ? "+" : "") + (Mathf.Abs(v - Mathf.Round(v)) < 0.01f ? Mathf.Round(v).ToString("0") : v.ToString("0.##"));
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

    /// <summary>Number and stat formatting of the original (fmtStat / fmtVal / statLines of the HTML, L1836-1860, L4745).</summary>
    public static class OrigFmt
    {
        const string Minus = "−";
        public static string Unit(string stat)
        {
            switch (stat)
            {
                case "maxHp": case "regen": case "meleeDmg": case "rangedDmg": case "armor": case "luck": return "";
                default: return "%";
            }
        }
        public static bool Low(string stat) => stat == "dashCdPct";
        static float Round1(float v) => Mathf.Floor(v * 10f + 0.5f) / 10f;
        public static string Num(float v) => Mathf.Abs(Round1(v)).ToString("0.#", CultureInfo.InvariantCulture);
        static string Sign(float v) => v > 0 ? "+" : v < 0 ? Minus : "";
        /// <summary>fmtStat: sign + number + unit glued, then the name ("+5% Pistolen-Schaden").</summary>
        public static string Stat(string stat, float v) => Sign(v) + Num(v) + Unit(stat) + " " + Loc.T("stat." + stat);
        /// <summary>fmtVal: level-upgrade value ("+10", "+5 %").</summary>
        public static string Val(string stat, float v) { var u = Unit(stat); return Sign(v) + Num(v) + (u.Length > 0 ? " " + u : ""); }
        public static bool Good(string stat, float v) => Low(stat) ? v < 0 : v > 0;

        /// <summary>The coloured stat lines of an item (.stl: green up / red down, one line per stat).</summary>
        public static string StatLines(ItemDef it)
        {
            if (it == null || it.stats == null || it.stats.Length == 0) return "";
            var sb = new StringBuilder("<line-height=116%>");
            for (int i = 0; i < it.stats.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                var s = it.stats[i];
                sb.Append(OK.Tint(Stat(s.stat, s.value), Good(s.stat, s.value) ? OrigColors.Green : OrigColors.Bad));
            }
            return sb.ToString();
        }

        public static string StatLinesPlain(ItemDef it)
        {
            if (it == null || it.stats == null) return "";
            var sb = new StringBuilder();
            foreach (var s in it.stats) sb.Append('\n').Append(Stat(s.stat, s.value));
            return sb.ToString();
        }
    }

    /// <summary>Base of the overlay screens: a root object shown/hidden by <see cref="UIRoot"/> and refreshed while visible.</summary>
    public abstract class UiScreen
    {
        public GameObject Root { get; protected set; }
        protected UiContext Ctx;
        public bool Visible => Root != null && Root.activeSelf;

        public void Init(UiContext ctx, Transform gameRoot) { Ctx = ctx; Build(gameRoot); }
        protected abstract void Build(Transform gameRoot);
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

        /// <summary>.ov: absolute inset 0, dark backdrop (0.82), centred flex column with gap 1.1cqw. Returns the root.</summary>
        protected RectTransform Overlay(Transform gameRoot, string name, float gapCqw = 1.1f, TextAnchor align = TextAnchor.MiddleCenter, float padTopCqw = 0f)
        {
            var r = OK.Rect(gameRoot, name); OK.Fill(r);
            var img = r.gameObject.AddComponent<Image>(); img.color = OrigColors.Backdrop; img.raycastTarget = true;
            OK.V(r, gapCqw, align, false, 0, 0, padTopCqw, 0);
            Root = r.gameObject;
            return r;
        }

        /// <summary>A button of the overlays; <paramref name="sound"/> = plays the `ui` click like the original does for those screens.</summary>
        protected OrigButton Btn(Transform parent, string text, System.Action click, bool ghost, float fontCqw = 1.5f, bool sound = true, string name = "Btn")
        {
            System.Action wrapped = () => { if (sound) Ctx.Click(); click?.Invoke(); };
            return OK.Button(parent, text, wrapped, ghost, fontCqw, name);
        }
    }
}

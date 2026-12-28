using System.Collections.Generic;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    // The overlay screens of the original (#start, #ov-inter, #ov-shop, #ov-level, #ov-chest, #ov-over, #ov-win) rebuilt
    // from the CSS/DOM of After_Hour.html with OK (layout groups, cqw sizes). Behaviour and flow calls are unchanged.

    /// <summary>Click on a whole card (button.card.lvcard).</summary>
    sealed class CardClick : MonoBehaviour, IPointerClickHandler
    {
        public System.Action Click;
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Click?.Invoke(); }
    }

    /// <summary>Building blocks of .card: bordered column with icon, name, rarity, description, stat lines.</summary>
    static class CardParts
    {
        public const float Tiny = 16f / 19.2f;     // 16 px: default font size / natural image size of unstyled elements

        public static Box Card(Transform parent, Color border, float widthCqw, float minHCqw, float borderCqw = 0.3f, float padV = 1.2f, float padH = 1f)
        {
            borderCqw = Cqw.Bw(borderCqw);
            var b = OK.MakeBox(parent, "Card", OrigColors.Panel, border, borderCqw, true);
            OK.V(b.Rt, 0.5f, TextAnchor.UpperCenter, true, borderCqw + padH, borderCqw + padH, borderCqw + padV, borderCqw + padV);
            OK.Le(b.Rt, widthCqw, -1, 0, 0, minHCqw);
            return b;
        }

        public static void Head(Transform card, string icon, float iconCqw, string name, string rarity, Color rarityColor, bool rarityDefaultColor = false)
        {
            OK.Icon(card, icon, iconCqw);
            OK.Label(card, name, 1.6f, Color.white, true, TextAlignmentOptions.Center, TextShadow.None, false);
            if (rarity != null)
                OK.Label(card, rarity.ToUpperInvariant(), 1.1f, rarityDefaultColor ? OrigColors.Text : rarityColor, false, TextAlignmentOptions.Center, TextShadow.None, false, 0.1f);
        }

        public static TextMeshProUGUI Desc(Transform card, string text, float size = 1.25f)
        {
            var t = OK.Para(card, "<line-height=116%>" + text, size, OrigColors.Dim, 0f, false, TextAlignmentOptions.Top);
            t.GetComponent<TextBox>().FlexH = true;
            return t;
        }

        public static void Lines(Transform card, ItemDef it)
        {
            string s = OrigFmt.StatLines(it);
            if (s.Length == 0) return;
            var t = OK.Para(card, s, 1.15f, Color.white, 0f);
            OK.Le(t, -1);
        }
    }

    /// <summary>Title screen (#start): AFTER HOUR, difficulty row, own songs row, Weiterspielen / Neuer Run, plus the language row (the only addition to the original).</summary>
    public sealed class StartScreen : UiScreen
    {
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        readonly OrigButton[] _diff = new OrigButton[5];
        TextMeshProUGUI _title; OrigButton _cont, _start, _de, _en;
        TextMeshProUGUI _langLabel, _hint;
        int _hintIndex = -1;   // difficulty button under the pointer (0-3 fixed tempos, 4 Original Tempo), -1 none
        readonly StartSongsRow _songs = new StartSongsRow();
        GameObject _contGo;

        RectTransform MRow(Transform parent, string name, float gap = 1f)
        {
            var wrap = OK.Rect(parent, name + "Wrap"); OK.V(wrap, 0, TextAnchor.UpperCenter, false, 0, 0, 1f, 0);   // #start .row { margin-top: 1cqw }
            return OK.Row(wrap, name, gap, TextAnchor.MiddleCenter, true);
        }

        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "Start");
            _title = OK.Label(o, "", 4f, Color.white, true);
            var row = MRow(o, "Diff");
            for (int i = 0; i < 4; i++)
            {
                int bpm = Bpms[i];
                _diff[i] = Btn(row, "", () => { Settings.Bpm = bpm; Refresh(); }, true);
            }
            _diff[4] = Btn(row, "", () => { Settings.OriginalTempo = true; Refresh(); }, true);   // Original Tempo: random track per pass, game tempo follows it
            // Hover hint (our addition): one muted line in the gap under the row says what the tempo does to the
            // vampires. Outside the layout, so the column stays where the web game has it.
            var hwrap = OK.Rect(row.parent, "DiffHint"); OK.Ignore(hwrap);
            OK.Place(hwrap, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), 0f, -1.05f, 90f, 2f);   // middle of the 2.1cqw gap to the songs row
            _hint = OK.Label(hwrap, "", 1.2f, OrigColors.Muted); OK.Fill(_hint.rectTransform);
            _hint.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                _diff[i].gameObject.AddComponent<HoverRelay>().Changed = on =>
                {
                    if (on) _hintIndex = k; else if (_hintIndex == k) _hintIndex = -1;
                    ShowHint();
                };
            }
            var srow = MRow(o, "Songs");
            _songs.Build(Ctx, srow);   // "Eigene Songs wählen" + status text
            var brow = MRow(o, "Buttons");
            _cont = Btn(brow, "", () => Ctx.ContinueRun?.Invoke(), false); _contGo = _cont.gameObject;
            _start = Btn(brow, "", () => Ctx.StartRun?.Invoke(), false);
            // Language row (our only addition): hangs below the Neuer Run row outside the layout, so the column
            // (title, difficulty, songs, buttons) stays centred exactly like #start in the web game.
            var lwrap = OK.Rect(brow.parent, "LangWrap");
            OK.V(lwrap, 0, TextAnchor.UpperCenter, false).GetComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            OK.Place(lwrap, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), 0f, -2.1f, 0f, 0f);   // .ov gap 1.1cqw + .row margin-top 1cqw
            var fit = lwrap.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            var lrow = OK.Row(lwrap, "Lang", 1f, TextAnchor.MiddleCenter, true);
            _langLabel = OK.Label(lrow, "", 1.3f, OrigColors.Muted);
            _de = Btn(lrow, "Deutsch", () => { Settings.Language = "de"; Refresh(); }, true, 1.3f);
            _en = Btn(lrow, "English", () => { Settings.Language = "en"; Refresh(); }, true, 1.3f);
        }

        /// <summary>Localization key of the hover hint for difficulty button <paramref name="index"/> (0-3 = 130..160 BPM, 4 = Original Tempo).</summary>
        public static string HintKey(int index) => index >= 0 && index < 4 ? "ui.diff.hint." + Bpms[index] : "ui.diff.hint.orig";

        /// <summary>UI tour only: show the hint as if the pointer were over difficulty button <paramref name="index"/> (-1 hides it).</summary>
        public void HoverForTour(int index) { _hintIndex = index; ShowHint(); }

        void ShowHint()
        {
            if (_hint == null) return;
            bool on = _hintIndex >= 0;
            if (on) OK.SetText(_hint, Loc.T(HintKey(_hintIndex)));
            OK.SetActive(_hint.gameObject, on);
        }

        public override void Refresh()
        {
            OK.SetText(_title, Loc.T("ui.title"));
            for (int i = 0; i < 4; i++) { OK.SetText(_diff[i].Label, Loc.T("ui.diff." + Bpms[i])); _diff[i].On = !Settings.OriginalTempo && Settings.FixedBpm == Bpms[i]; }
            OK.SetText(_diff[4].Label, Loc.T("ui.diff.orig"));
            _diff[4].On = Settings.OriginalTempo;
            ShowHint();
            _songs.Refresh();
            OK.SetText(_start.Label, Loc.T("ui.start"));
            OK.SetText(_langLabel, Loc.T("set.language") + ":");
            _de.On = Settings.Language == "de"; _en.On = Settings.Language == "en";
            var rf = Ctx.Arena?.Get<AfterHour.Items.RunFlow>();
            bool has = rf != null && rf.HasSavedRun;
            OK.SetActive(_contGo, has);
            if (has)
            {
                int wave = 0;
                try { wave = JsonUtility.FromJson<RunState>(rf.Store.LoadRun()).Wave; } catch { }
                OK.SetText(_cont.Label, Loc.T("ui.continue", wave));
            }
        }
    }

    /// <summary>Between waves (#ov-inter): small centred panel with the wave-cleared text, next-wave modifier chips and Shop / Next wave.</summary>
    public sealed class IntermissionScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _modsHead;
        OrigButton _shop, _next;
        RectTransform _chips; GameObject _chipsRow;
        bool _fresh; string _chipSig = "";
        readonly List<GameObject> _chipObjs = new List<GameObject>();

        protected override void Build(Transform gameRoot)
        {
            var r = OK.Rect(gameRoot, "Intermission"); OK.Fill(r); Root = r.gameObject;
            var p = OK.MakeBox(r, "Panel", OrigColors.PanelBg, OrigColors.Red, 0.15f, true);
            OK.Place(p.Rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0, 0, 0, 0);
            OK.V(p.Rt, 0.6f, TextAnchor.UpperCenter, false, 0.15f + 1.8f, 0.15f + 1.8f, 0.15f + 1f, 0.15f + 1f);
            var fit = p.Rt.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _title = OK.Label(p.Rt, "", 2.2f, Color.white, true);
            _sub = OK.Para(p.Rt, "", 1.3f, OrigColors.Dim, 46.1f);
            var chipsWrap = OK.Row(p.Rt, "ChipsRow", 0.6f, TextAnchor.MiddleCenter, false); _chipsRow = chipsWrap.gameObject;
            _modsHead = OK.Label(chipsWrap, "", 1.2f, OrigColors.Muted);
            _chips = chipsWrap;
            var row = OK.Row(p.Rt, "Row", 1f);
            _shop = Btn(row, "", () => Ctx.Flow?.OpenShop(), true);
            _next = Btn(row, "", () => Ctx.Flow?.ContinueToNextWave(), false);
        }

        public void Hook(ArenaEvents ev)
        {
            ev.PhaseChanged += (a, b) =>
            {
                if (b != RunPhase.Intermission) return;
                if (a == RunPhase.Playing || a == RunPhase.Win) _fresh = true;         // enterIntermission(true)
                else if (a == RunPhase.Chest || a == RunPhase.Title) _fresh = false;   // after the chest / a loaded run; shop and level-up keep the text
            };
        }

        public override void Refresh()
        {
            int wave = Ctx.Run.Wave;
            OK.SetText(_title, Loc.T("inter.title", wave));
            string pre = "";
            if (_fresh) { int healed = Ctx.Shop?.LastWaveHealed ?? 0; pre = (healed > 0 ? Loc.T("inter.regen", healed) : Loc.T("inter.noregen")) + " "; }
            OK.SetText(_sub, pre + Loc.T("inter.sub"));
            OK.SetText(_shop.Label, Loc.T("inter.shop"));
            OK.SetText(_next.Label, Loc.T("inter.next"));
            OK.SetText(_modsHead, Loc.T("inter.next.mods"));
            var keys = Ctx.Waves?.ModifierKeys(wave + 1);
            string sig = Settings.Language + ":" + (keys == null ? "" : string.Join(",", keys));
            if (sig == _chipSig) return;
            _chipSig = sig;
            foreach (var g in _chipObjs) Object.Destroy(g);
            _chipObjs.Clear();
            if (keys == null || keys.Count == 0) { OK.SetActive(_chipsRow, false); return; }
            OK.SetActive(_chipsRow, true);
            foreach (var k in keys)
            {
                var b = OK.MakeBox(_chips, "Chip", OrigColors.Panel, OrigColors.Edge, 0.15f);
                OK.H(b.Rt, 0, TextAnchor.MiddleCenter, true, 0.15f + 0.8f, 0.15f + 0.8f, 0.15f + 0.3f, 0.15f + 0.3f);
                OK.Label(b.Rt, Loc.T(k), 1.2f, OrigColors.Dim);
                _chipObjs.Add(b.Rt.gameObject);
            }
        }
    }

    /// <summary>The bar shop (#ov-shop): BAR, Pfandmarken, four item cards, reroll / back / next wave, owned items strip.</summary>
    public sealed class ShopScreen : UiScreen
    {
        const int Slots = 4;
        TextMeshProUGUI _marks, _msg, _ownedHead;
        OrigButton _reroll, _close, _next;
        RectTransform _cards, _owned;
        string _lastMsg = ""; string _sig = "";
        readonly List<GameObject> _ownedObjs = new List<GameObject>();

        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "Shop", 1.2f, TextAnchor.UpperCenter, 3f);
            OK.Label(o, "", 3f, OrigColors.RedLight, true).name = "H1";
            _title = o.Find("H1").GetComponent<TextMeshProUGUI>();
            _marks = OK.Label(o, "", 1.6f, OrigColors.Dim);
            _cards = OK.Row(o, "Cards", 1.4f, TextAnchor.UpperCenter, true);
            _msg = OK.Label(o, " ", 1.4f, OrigColors.Yellow); OK.Le(_msg, -1, 1.8f);
            var row = OK.Row(o, "Row", 1f);
            _reroll = Btn(row, "", () => { _lastMsg = (Ctx.Flow?.RerollShop() ?? false) ? "" : Loc.T("shop.poor"); Refresh(); }, true, 1.5f, false);
            _close = Btn(row, "", () => Ctx.Flow?.CloseShop(), true, 1.5f, false);
            _next = Btn(row, "", () => { Ctx.Flow?.CloseShop(); Ctx.Flow?.ContinueToNextWave(); }, false, 1.5f, false);   // continueRun: closes the shop first
            _ownedHead = OK.Label(o, "", 1.6f, OrigColors.Dim);
            _owned = OK.Row(o, "Owned", 0.6f, TextAnchor.MiddleCenter, false); OK.Le(_owned, -1, 3f);
        }
        TextMeshProUGUI _title;

        protected override void OnHidden() { _lastMsg = ""; _sig = ""; }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop; var run = Ctx.Run;
            OK.SetText(_title, Loc.T("shop.title"));
            OK.SetText(_marks, Loc.T("shop.marks", "<b>" + OK.Tint(run.Marks.ToString(), OrigColors.Blue) + "</b>"));
            OK.SetText(_msg, string.IsNullOrEmpty(_lastMsg) ? " " : _lastMsg);
            OK.SetText(_reroll.Label, view != null && view.ShopRerollCost == 0 ? Loc.T("shop.reroll.free") : Loc.T("shop.reroll", view?.ShopRerollCost ?? 0));
            OK.SetText(_close.Label, Loc.T("shop.close"));
            OK.SetText(_next.Label, Loc.T("shop.next"));
            OK.SetText(_ownedHead, Loc.T("shop.owned"));
            // rebuild cards only when the offers / marks changed
            var sb = new System.Text.StringBuilder(Settings.Language).Append(run.Marks);
            if (view != null && view.ShopOffers != null) foreach (var s in view.ShopOffers) sb.Append(s.ItemId).Append(s.Sold).Append(s.Price);
            foreach (var id in run.Owned) sb.Append(id).Append(',');
            sb.Append(_lastMsg);
            if (sb.ToString() == _sig) return;
            _sig = sb.ToString();
            for (int i = _cards.childCount - 1; i >= 0; i--) Object.Destroy(_cards.GetChild(i).gameObject);
            if (view != null && view.ShopOffers != null)
                for (int i = 0; i < Slots && i < view.ShopOffers.Count; i++) BuildCard(i, view.ShopOffers[i]);
            BuildOwned();
        }

        void BuildCard(int slot, ShopSlotView offer)
        {
            var it = Ctx.Config.Economy.Item(offer.ItemId);
            int tier = it != null ? it.rarity : 0;
            var rc = OrigColors.RarityColor(tier);
            var card = CardParts.Card(_cards, rc, 19.95f, 24f + 2f * 1.2f + 2f * Cqw.Bw(0.3f));   // div.card is content-box: min-height 24cqw + padding + border
            if (offer.Sold) card.Rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;
            CardParts.Head(card.Rt, OrigIcons.ForItem(offer.ItemId), 6.4f, Ctx.ItemName(offer.ItemId), Loc.T("rarity." + tier), rc);
            CardParts.Desc(card.Rt, Ctx.ItemDesc(offer.ItemId));
            CardParts.Lines(card.Rt, it);
            OK.Label(card.Rt, Loc.T("shop.once"), 1.1f, OrigColors.Muted);
            string price = offer.Price == 0 ? Loc.T("shop.free") : offer.Price.ToString();
            int s = slot; string name = Ctx.ItemName(offer.ItemId);
            var btn = OK.Button(card.Rt, offer.Sold ? Loc.T("shop.sold") : Loc.T("shop.buy", price), () =>
            {
                bool ok = Ctx.Flow?.Buy(s) ?? false;
                _lastMsg = ok ? Loc.T("shop.bought", name) : Loc.T("shop.poor"); _sig = ""; Refresh();
            }, false, 1.3f, "Buy");
        }

        void BuildOwned()
        {
            foreach (var g in _ownedObjs) Object.Destroy(g);
            _ownedObjs.Clear();
            var counts = new Dictionary<string, int>(); var order = new List<string>();
            foreach (var id in Ctx.Run.Owned) { if (!counts.ContainsKey(id)) { counts[id] = 0; order.Add(id); } counts[id]++; }
            // ITEMS order of the config
            order.Sort((a, b) => System.Array.FindIndex(Ctx.Config.Economy.items, x => x.id == a).CompareTo(System.Array.FindIndex(Ctx.Config.Economy.items, x => x.id == b)));
            if (order.Count == 0) { _ownedObjs.Add(OK.Label(_owned, Loc.T("shop.noitems"), CardParts.Tiny, OrigColors.Muted).gameObject); return; }
            foreach (var id in order)
            {
                var w = OK.Row(_owned, "Own", 0, TextAnchor.LowerCenter, false);
                OK.Icon(w, OrigIcons.ForItem(id), 3f);
                if (counts[id] > 1) OK.Label(w, "×" + counts[id], 1f, Color.white, true);
                var it = Ctx.Config.Economy.Item(id); string i2 = id;
                var img = w.gameObject.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0); img.raycastTarget = true;
                w.gameObject.AddComponent<TipSource>().Tip = Ctx.Tip;
                w.GetComponent<TipSource>().Text = () => Ctx.ItemName(i2) + ": " + Ctx.ItemDesc(i2) + OrigFmt.StatLinesPlain(it);
                _ownedObjs.Add(w.gameObject);
            }
        }
    }

    /// <summary>Level-up (#ov-level): LEVEL n, four upgrade cards (rarity border, hover lift), message line and reroll.</summary>
    public sealed class LevelScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _msg; OrigButton _reroll; RectTransform _cards; string _sig = "", _lastMsg = "";

        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "LevelUp", 1.2f);
            _title = OK.Label(o, "", 3.4f, OrigColors.Green, true);
            _sub = OK.Label(o, "", 1.6f, OrigColors.Muted);
            _cards = OK.Row(o, "Cards", 1.4f, TextAnchor.UpperCenter, true);
            _msg = OK.Label(o, " ", 1.4f, OrigColors.Yellow); OK.Le(_msg, -1, 1.8f);
            _reroll = Btn(o, "", () => { _lastMsg = (Ctx.Flow?.RerollLevelUp() ?? false) ? "" : Loc.T("shop.poor"); _sig = ""; Refresh(); }, true, 1.5f, false);
        }

        protected override void OnHidden() { _sig = ""; _lastMsg = ""; }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop; var run = Ctx.Run;
            OK.SetText(_title, Loc.T("level.title", run.Level - run.PendingLevels + 1));
            OK.SetText(_sub, run.PendingLevels > 1 ? Loc.T("level.sub.more", run.PendingLevels) : Loc.T("level.sub"));
            OK.SetText(_msg, string.IsNullOrEmpty(_lastMsg) ? " " : _lastMsg);
            OK.SetText(_reroll.Label, view != null && view.LevelRerollCost == 0 ? Loc.T("level.reroll.free") : Loc.T("level.reroll", view?.LevelRerollCost ?? 0));
            var sb = new System.Text.StringBuilder(Settings.Language);
            if (view?.LevelOffers != null) foreach (var o in view.LevelOffers) sb.Append(o.UpgradeId).Append(o.Tier);
            if (sb.ToString() == _sig) return;
            _sig = sb.ToString();
            for (int i = _cards.childCount - 1; i >= 0; i--) Object.Destroy(_cards.GetChild(i).gameObject);
            if (view?.LevelOffers == null) return;
            for (int i = 0; i < view.LevelOffers.Count && i < 4; i++)
            {
                int idx = i; var o = view.LevelOffers[i];
                var up = cfg.Economy.Upgrade(o.UpgradeId);
                string stat = up != null ? up.stat : o.UpgradeId;
                var rc = OrigColors.RarityColor(o.Tier);
                var card = CardParts.Card(_cards, rc, 19.95f, 20f);
                CardParts.Head(card.Rt, OrigIcons.ForUpgrade(o.UpgradeId), 6.4f, Loc.T("stat." + stat), Loc.T("rarity." + o.Tier), rc);
                CardParts.Desc(card.Rt, up != null ? OrigFmt.Val(stat, EconomyConfig.UpgradeValue(up, o.Tier)) : "");
                var lift = card.Rt.gameObject.AddComponent<HoverLift>(); lift.Bg = card.Bg; lift.Normal = OrigColors.Panel; lift.Hover = OrigColors.Hover;
                card.Rt.gameObject.AddComponent<CardClick>().Click = () => Ctx.Flow?.PickLevelUp(idx);
            }
        }
    }

    /// <summary>Boss chest (#ov-chest): TRUHE, two ability cards with gold border or keep the current ones.</summary>
    public sealed class ChestScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub; OrigButton _keep; RectTransform _cards; string _sig = "";

        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "Chest");
            _title = OK.Label(o, "", 4f, Color.white, true);
            _sub = OK.Label(o, "", CardParts.Tiny, OrigColors.Muted);
            _cards = OK.Row(o, "Cards", 1.4f, TextAnchor.UpperCenter, true);
            _keep = Btn(o, "", () => Ctx.Flow?.PickChest(-1), true, 1.5f, false);
        }

        protected override void OnHidden() { _sig = ""; }

        public override void Refresh()
        {
            var view = Ctx.Shop; var run = Ctx.Run;
            OK.SetText(_title, Loc.T("chest.title"));
            OK.SetText(_sub, Loc.T("chest.sub"));
            OK.SetText(_keep.Label, Loc.T("chest.keep"));
            var sb = new System.Text.StringBuilder(Settings.Language).Append(run.AbilityQ).Append(run.AbilitySpace);
            if (view?.ChestOffers != null) foreach (var o in view.ChestOffers) sb.Append(o.AbilityId);
            if (sb.ToString() == _sig) return;
            _sig = sb.ToString();
            for (int i = _cards.childCount - 1; i >= 0; i--) Object.Destroy(_cards.GetChild(i).gameObject);
            if (view?.ChestOffers == null) return;
            for (int i = 0; i < view.ChestOffers.Count && i < 2; i++)
            {
                int idx = i; var o = view.ChestOffers[i];
                string cur = o.IsSpaceSlot ? run.AbilitySpace : run.AbilityQ;
                var card = CardParts.Card(_cards, OrigColors.Yellow, 26f, 20f);
                string slot = Loc.T(o.IsSpaceSlot ? "chest.slot.space" : "chest.slot.q");
                CardParts.Head(card.Rt, OrigIcons.ForAbility(o.AbilityId), CardParts.Tiny, Loc.T("ability." + o.AbilityId + ".name"), Loc.T("chest.replaces", slot, Ctx.AbilityName(cur)), Color.white, true);
                float cd = Ctx.AbilityCooldown(o.AbilityId);
                string desc = Loc.T("ability." + o.AbilityId + ".desc");
                if (cd > 0f && o.AbilityId != "dash" && o.AbilityId != "ult") desc += " (" + (Mathf.Round(cd * 10f) / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " s)";
                CardParts.Desc(card.Rt, desc, 1.25f);
                var lift = card.Rt.gameObject.AddComponent<HoverLift>(); lift.Bg = card.Bg; lift.Normal = OrigColors.Panel; lift.Hover = OrigColors.Hover;
                card.Rt.gameObject.AddComponent<CardClick>().Click = () => Ctx.Flow?.PickChest(idx);
            }
        }
    }

    /// <summary>Game over (#ov-over): "Du bist zu Staub zerfallen", wave reached / best, Neuer Run (+ settings, main menu).</summary>
    public sealed class GameOverScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub; OrigButton _new, _settings, _menu;
        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "GameOver");
            _title = OK.Label(o, "", 4f, Color.white, true);
            _sub = OK.Label(o, "", 1.6f, OrigColors.Dim);
            var row = OK.Row(o, "Row", 1f);
            _new = Btn(row, "", () => Ctx.StartRun?.Invoke(), false);
            _settings = Btn(row, "", () => Ctx.OpenSettings?.Invoke(), true);
            _menu = Btn(row, "", () => Ctx.ToTitle?.Invoke(), true);
        }
        public override void Refresh()
        {
            int reached = Ctx.Run.Wave, cleared = Mathf.Max(0, reached - 1);
            if (Ctx.KeepRecords && cleared > Settings.BestWave) Settings.BestWave = cleared;
            OK.SetText(_title, Loc.T("over.title"));
            OK.SetText(_sub, Loc.T("over.sub", B(reached), B(Settings.BestWave)));
            OK.SetText(_new.Label, Loc.T("over.new")); OK.SetText(_settings.Label, Loc.T("ui.settings")); OK.SetText(_menu.Label, Loc.T("ui.menu"));
        }
        internal static string B(object v) => "<b>" + OK.Tint(v.ToString(), OrigColors.Blue) + "</b>";
    }

    /// <summary>Win (#ov-win): Run geschafft, Endlos weiter / Neuer Run (+ settings, main menu).</summary>
    public sealed class WinScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub; OrigButton _endless, _new, _settings, _menu;
        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "Win");
            _title = OK.Label(o, "", 4f, Color.white, true);
            _sub = OK.Label(o, "", 1.6f, OrigColors.Dim);
            var row = OK.Row(o, "Row", 1f);
            _endless = Btn(row, "", () => Ctx.Flow?.ContinueEndless(), false);
            _new = Btn(row, "", () => Ctx.StartRun?.Invoke(), true);
            var row2 = OK.Row(o, "Row2", 1f);
            _settings = Btn(row2, "", () => Ctx.OpenSettings?.Invoke(), true);
            _menu = Btn(row2, "", () => Ctx.ToTitle?.Invoke(), true);
        }
        public override void Refresh()
        {
            OK.SetText(_title, Loc.T("win.title"));
            OK.SetText(_sub, Loc.T("win.sub", Ctx.Config.Waves.totalWaves, GameOverScreen.B(Ctx.Run.Marks)));
            OK.SetText(_endless.Label, Loc.T("win.endless")); OK.SetText(_new.Label, Loc.T("win.new"));
            OK.SetText(_settings.Label, Loc.T("ui.settings")); OK.SetText(_menu.Label, Loc.T("ui.menu"));
        }
    }
}

using System.Collections.Generic;
using System.Text;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHour.UI
{
    // The overlay screens (start, intermission, shop, level-up, chest, pause, game over, win, settings) in the
    // chunky rounded style. Each builds itself from code with UiKit and reads state through UiContext;
    // behaviour and flow calls are identical to the greybox version.

    /// <summary>Shared building blocks for the overlay screens (ribbon titles, item icons, text helpers).</summary>
    static class ScreenParts
    {
        /// <summary>Wide coloured ribbon with a big outlined title.</summary>
        public static TextMeshProUGUI Ribbon(Transform parent, Color color, float w, float h, int size)
        {
            var r = UiKit.Sprite(parent, "Ribbon", UiSprites.Button, color);
            UiKit.FixedSize(r, w, h);
            var t = UiKit.Label(r.transform, "", size, Color.white, TextAlignmentOptions.Center);
            UiKit.Stretch(t.rectTransform); t.rectTransform.offsetMin = new Vector2(24, 16); t.rectTransform.offsetMax = new Vector2(-24, -4);
            t.textWrappingMode = TextWrappingModes.NoWrap; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * 0.5f;
            return t;
        }

        public static string ItemIcon(ItemDef it) => it != null && it.stats != null && it.stats.Length > 0 ? UiSprites.StatIcon(it.stats[0].stat) : "star";

        public static string Lines(string s) => s.Replace(" · ", "\n");
    }

    /// <summary>Grid of round item medallions (rarity-coloured, stat icon) used in the shop and pause screens.</summary>
    sealed class OwnedGrid
    {
        public RectTransform Root;
        readonly List<Image> _bg = new List<Image>(); readonly List<Image> _ic = new List<Image>();
        float _cell;

        public static OwnedGrid Create(Transform parent, float w, float h, float cell, int cols)
        {
            var g = new OwnedGrid { _cell = cell };
            g.Root = UiKit.Rect(parent, "OwnedGrid"); UiKit.FixedSize(g.Root, w, h);
            g.Root.gameObject.AddComponent<RectMask2D>();
            var gl = g.Root.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(cell, cell); gl.spacing = new Vector2(8, 8);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = cols; gl.childAlignment = TextAnchor.UpperCenter;
            return g;
        }

        public void Set(UiContext ctx, IList<string> ids)
        {
            int n = ids != null ? ids.Count : 0;
            while (_bg.Count < n)
            {
                var b = UiKit.Sprite(Root, "Item", UiSprites.Badge, Color.gray);
                var i = UiKit.Sprite(b.transform, "Icon", UiSprites.Icon("star"), Color.white); i.preserveAspect = true; UiKit.Stretch(i.rectTransform, _cell * 0.17f);
                _bg.Add(b); _ic.Add(i);
            }
            for (int k = 0; k < _bg.Count; k++)
            {
                bool on = k < n;
                if (_bg[k].gameObject.activeSelf != on) _bg[k].gameObject.SetActive(on);
                if (!on) continue;
                var it = ctx.Config.Economy.Item(ids[k]);
                _bg[k].color = UiTheme.Rarity(ctx.Config, it != null ? it.rarity : 0);
                UiKit.SetIcon(_ic[k], ScreenParts.ItemIcon(it));
            }
        }
    }

    /// <summary>Title screen: neon logo, difficulty chips, start / continue, language, settings.</summary>
    public sealed class StartScreen : UiScreen
    {
        TextMeshProUGUI _title, _start, _cont, _settings, _diffLabel, _tagline;
        OptionSlider _lang;
        readonly TextMeshProUGUI[] _diff = new TextMeshProUGUI[4];
        readonly Image[] _diffImg = new Image[4];
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        GameObject _contGo;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "StartScreen", new Color(0.035f, 0.04f, 0.06f, 1f));
            Root = o.gameObject;
            // dark haze: magenta glow rising from the bottom, cyan hint top-right
            var hz1 = UiKit.Sprite(o.transform, "HazeA", UiSprites.Haze, new Color(0.85f, 0.1f, 0.35f, 0.4f)); UiKit.Place(hz1.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -120), new Vector2(2600, 700));
            var hz2 = UiKit.Sprite(o.transform, "HazeB", UiSprites.Haze, new Color(0.1f, 0.6f, 0.9f, 0.22f)); UiKit.Place(hz2.rectTransform, new Vector2(1f, 1f), new Vector2(160, 120), new Vector2(1500, 800));
            // floating party icons in the background
            string[] decor = { "note", "star", "burst", "bat", "drop", "star", "note", "flame", "moon", "star" };
            for (int i = 0; i < decor.Length; i++)
            {
                var d = UiKit.Sprite(o.transform, "Decor", UiSprites.Icon(decor[i]), new Color(0.7f, 0.8f, 1f, 0.06f));
                float fx = (i + 0.5f) / decor.Length;
                UiKit.Place(d.rectTransform, new Vector2(fx, i % 2 == 0 ? 0.82f : 0.2f), new Vector2(0, (i * 37) % 60), new Vector2(110 + (i % 3) * 30, 110 + (i % 3) * 30));
                var b = d.gameObject.AddComponent<Bob>(); b.Amp = 14 + (i % 4) * 4; b.Speed = 1.1f + i * 0.17f; b.Rot = 8f;
            }
            var v = UiKit.VBox(o.transform, "Column", 16f);
            UiKit.Stretch(v);
            UiKit.AddPop(v, 0f, 0.7f);
            var logoHolder = UiKit.Rect(v, "Logo"); UiKit.FixedSize(logoHolder, 1400, 270);
            var glow = UiKit.GlowImage(logoHolder, "Glow", new Color(1f, 0.2f, 0.45f, 0.6f), 3.5f);
            UiKit.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 330)); glow.gameObject.AddComponent<Pulse>().Speed = 2.2f;
            _title = UiKit.Label(logoHolder, "", 210, Color.white, TextAlignmentOptions.Center);
            UiKit.Stretch(_title.rectTransform); _title.textWrappingMode = TextWrappingModes.NoWrap; _title.characterSpacing = 6f;
            _title.enableVertexGradient = true;
            _title.colorGradient = new VertexGradient(new Color(1f, 0.97f, 0.9f), new Color(1f, 0.97f, 0.9f), new Color(1f, 0.22f, 0.42f), new Color(0.95f, 0.15f, 0.55f));
            var bob = logoHolder.gameObject.AddComponent<Bob>(); bob.Amp = 7; bob.Speed = 1.8f; bob.Rot = 1.2f;
            _tagline = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.Text, TextAlignmentOptions.Center);
            UiKit.FixedSize(_tagline.rectTransform, 1500, 44); _tagline.textWrappingMode = TextWrappingModes.NoWrap;
            _diffLabel = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.TextDim, TextAlignmentOptions.Center);
            UiKit.FixedSize(_diffLabel.rectTransform, 600, 40);
            var row = UiKit.HBox(v, "Diff", 16f);
            for (int i = 0; i < 4; i++)
            {
                int bpm = Bpms[i];
                var b = UiKit.MakeButton(row, "Diff" + bpm, UiTheme.ButtonGhost, () => { Settings.Bpm = bpm; Refresh(); }, out _diff[i], 300, 112, UiTheme.SizeBody);
                _diffImg[i] = b.GetComponent<Image>();
            }
            UiKit.Gap(v, 6);
            var c = UiKit.MakeButton(v, "Continue", UiTheme.ButtonGreen, () => { if (Ctx.Arena?.Get<AfterHour.Items.RunFlow>()?.ContinueSavedRun() != true) Ctx.StartRun?.Invoke(); }, out _cont, 560, 92, 40);
            _contGo = c.gameObject;
            UiKit.MakeButton(v, "Start", UiTheme.Button, () => Ctx.StartRun?.Invoke(), out _start, 680, 124, 60);
            var bottom = UiKit.HBox(v, "Bottom", 20f);
            _lang = UiKit.OptionSlider(bottom, "Language", 440, 76, Settings.LanguageNames, () => Settings.LanguageIndex, i => Settings.Language = Settings.LanguageCodes[i], 32);
            UiKit.MakeButton(bottom, "Settings", UiTheme.ButtonGhost, () => Ctx.OpenSettings?.Invoke(), out _settings, 440, 76, UiTheme.SizeBody);
        }

        public override void Refresh()
        {
            UiKit.SetText(_title, Loc.T("ui.title"));
            UiKit.SetText(_tagline, Loc.T("ui.tagline"));
            UiKit.SetText(_diffLabel, Loc.T("ui.difficulty"));
            UiKit.SetText(_start, Loc.T("ui.start"));
            UiKit.SetText(_cont, Loc.T("ui.continue"));
            _lang.SetOptions(Settings.LanguageNames); _lang.Refresh();
            UiKit.SetText(_settings, Loc.T("ui.settings"));
            for (int i = 0; i < 4; i++)
            {
                UiKit.SetText(_diff[i], ScreenParts.Lines(Loc.T("ui.diff." + Bpms[i])));
                _diffImg[i].color = Settings.Bpm == Bpms[i] ? UiTheme.Button : UiTheme.ButtonGhost;
            }
            // Continue only when the run flow has a saved run.
            UiKit.SetActive(_contGo, Ctx.Arena?.Get<AfterHour.Items.RunFlow>()?.HasSavedRun == true);
        }
    }

    /// <summary>Between waves: wave cleared banner, healed HP, modifier chips of the next wave, Shop / Next wave.</summary>
    public sealed class IntermissionScreen : UiScreen
    {
        const int MaxChips = 8;
        TextMeshProUGUI _title, _sub, _heal, _modsHead, _shop, _next, _marks;
        GameObject _healGo;
        readonly Image[] _chip = new Image[MaxChips];
        readonly Image[] _chipIcon = new Image[MaxChips];
        readonly TextMeshProUGUI[] _chipText = new TextMeshProUGUI[MaxChips];

        protected override void Build(Transform canvas)
        {
            var dim = FullOverlay(canvas, "Intermission", new Color(0.02f, 0.03f, 0.045f, 0.45f)); Root = dim.gameObject;
            var p = UiKit.Round(dim.transform, "Panel", UiTheme.Panel, true);
            UiKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1260, 840));
            UiKit.AddPop(p.rectTransform);
            var v = UiKit.VBox(p.transform, "Column", 14f, TextAnchor.UpperCenter);
            UiKit.Stretch(v, 34);
            _title = ScreenParts.Ribbon(v, UiTheme.ButtonGreen, 900, 120, 76);
            var info = UiKit.HBox(v, "Info", 18f); UiKit.FixedSize(info, 1000, 62);
            var healChip = UiKit.Chip(info, "Heal", new Color(0.95f, 0.3f, 0.4f), 270, 56, "heart", out _heal, 30); _healGo = healChip.gameObject;
            UiKit.Chip(info, "Marks", new Color(0.95f, 0.65f, 0.15f), 250, 56, "coin", out _marks, 32);
            _sub = UiKit.Label(v, "", UiTheme.SizeSmall + 2, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1100, 34);
            _modsHead = UiKit.Label(v, "", UiTheme.SizeH2 - 4, UiTheme.Gold, TextAlignmentOptions.Center); UiKit.FixedSize(_modsHead.rectTransform, 1000, 50);
            var grid = UiKit.Rect(v, "Mods"); UiKit.FixedSize(grid, 1140, 210);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(360, 96); gl.spacing = new Vector2(14, 12); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3; gl.childAlignment = TextAnchor.UpperCenter;
            for (int i = 0; i < MaxChips; i++)
            {
                _chip[i] = UiKit.Chip(grid, "Mod" + i, Color.gray, 360, 96, "star", out _chipText[i], 28);
                _chipText[i].textWrappingMode = TextWrappingModes.Normal; _chipText[i].fontSizeMin = 14;
                _chipIcon[i] = _chip[i].transform.Find("Icon").GetComponent<Image>();
                _chip[i].gameObject.AddComponent<PopIn>().Delay = 0.1f + 0.06f * i;
            }
            UiKit.Gap(v, 4);
            var row = UiKit.HBox(v, "Buttons", 24f);
            UiKit.MakeButton(row, "Shop", UiTheme.ButtonGhost, () => Ctx.Flow?.OpenShop(), out _shop, 420, 92, 36);
            UiKit.MakeButton(row, "Next", UiTheme.Button, () => Ctx.Flow?.ContinueToNextWave(), out _next, 600, 92, 36);
        }

        public override void Refresh()
        {
            int wave = Ctx.Run.Wave;
            UiKit.SetText(_title, Loc.T("inter.title", wave));
            int healed = Ctx.Shop?.LastWaveHealed ?? 0;
            UiKit.SetActive(_healGo, healed > 0);
            UiKit.SetText(_heal, healed > 0 ? Loc.T("inter.healed", healed) : "");
            UiKit.SetText(_marks, Ctx.Run.Marks.ToString());
            UiKit.SetText(_sub, Loc.T("inter.sub"));
            UiKit.SetText(_modsHead, Loc.T("inter.next.mods"));
            var keys = Ctx.Waves?.ModifierKeys(wave + 1);
            int n = keys == null || keys.Count == 0 ? 1 : Mathf.Min(keys.Count, MaxChips);
            for (int i = 0; i < MaxChips; i++)
            {
                bool on = i < n;
                if (_chip[i].gameObject.activeSelf != on) _chip[i].gameObject.SetActive(on);
                if (!on) continue;
                string key = keys == null || keys.Count == 0 ? "mod.none" : keys[i];
                var st = key == "mod.none" ? ("check", UiTheme.ButtonGreen) : UiSprites.ModifierStyle(key);
                _chip[i].color = Color.Lerp(st.Item2, Color.black, 0.18f);
                UiKit.SetIcon(_chipIcon[i], st.Item1);
                string txt = Loc.T(key);
                if (key.StartsWith("event.") && Loc.Has(key + ".desc")) txt += "\n<size=62%><color=#E6DEFF>" + Loc.T(key + ".desc") + "</color></size>";
                UiKit.SetText(_chipText[i], txt);
            }
            UiKit.SetText(_shop, Loc.T("inter.shop"));
            UiKit.SetText(_next, Loc.T("inter.next"));
        }
    }

    /// <summary>The bar shop: four item cards with rarity frames, reroll, back, next wave, owned items.</summary>
    public sealed class ShopScreen : UiScreen
    {
        const int Slots = 4;
        TextMeshProUGUI _title, _marks, _msg, _ownedHead, _reroll, _close, _next;
        readonly Card[] _cards = new Card[Slots];
        OwnedGrid _owned;
        string _lastMsg;
        NumberPop _marksPop; int _lastMarks = -1;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Shop", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 10f, TextAnchor.MiddleCenter); UiKit.Stretch(v, 16);
            var top = UiKit.HBox(v, "Top", 40f); UiKit.FixedSize(top, 1300, 100);
            _title = ScreenParts.Ribbon(top, UiTheme.Ribbon, 520, 100, 64);
            var mc = UiKit.Chip(top, "Marks", new Color(0.95f, 0.65f, 0.15f), 460, 84, "coin", out _marks, 44);
            _marksPop = mc.gameObject.AddComponent<NumberPop>();
            var row = UiKit.HBox(v, "Cards", 22f);
            for (int i = 0; i < Slots; i++) _cards[i] = Card.Create(row, 400, 500, 0.06f * i);
            _msg = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.Gold, TextAlignmentOptions.Center); UiKit.FixedSize(_msg.rectTransform, 1000, 36);
            var btns = UiKit.HBox(v, "Buttons", 22f);
            UiKit.MakeButton(btns, "Reroll", UiTheme.ButtonGhost, () => { if (!(Ctx.Flow?.RerollShop() ?? false)) _lastMsg = Loc.T("shop.poor"); else _lastMsg = ""; Refresh(); }, out _reroll, 440, 78, 32);
            UiKit.MakeButton(btns, "Close", UiTheme.ButtonGhost, () => Ctx.Flow?.CloseShop(), out _close, 340, 78, 32);
            UiKit.MakeButton(btns, "Next", UiTheme.Button, () => Ctx.Flow?.ContinueToNextWave(), out _next, 420, 78, 32);
            _ownedHead = UiKit.Label(v, "", UiTheme.SizeSmall, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_ownedHead.rectTransform, 1700, 28);
            _owned = OwnedGrid.Create(v, 1700, 76, 64, 24);
        }

        protected override void OnHidden() { _lastMsg = ""; }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop;
            UiKit.SetText(_title, Loc.T("shop.title"));
            UiKit.SetText(_marks, Ctx.Run.Marks.ToString());
            if (_lastMarks >= 0 && _lastMarks != Ctx.Run.Marks) _marksPop.Pop(0.2f);
            _lastMarks = Ctx.Run.Marks;
            for (int i = 0; i < Slots; i++)
            {
                int slot = i;
                if (view == null || view.ShopOffers == null || i >= view.ShopOffers.Count)
                {
                    _cards[i].Set(Color.gray, Loc.T("ui.none"), "", "", "", "", false, null); continue;
                }
                var offer = view.ShopOffers[i];
                var it = cfg.Economy.Item(offer.ItemId);
                int tier = it != null ? it.rarity : 0;
                var col = UiTheme.Rarity(cfg, tier);
                string icon = ScreenParts.ItemIcon(it);
                if (offer.Sold) { _cards[i].Set(col * 0.45f, Ctx.ItemName(offer.ItemId), Loc.T("rarity." + tier), "", "", "", false, null, icon, tier, true, Loc.T("shop.sold")); continue; }
                bool afford = Ctx.Run.Marks >= offer.Price;
                _cards[i].Set(afford ? col : col * 0.7f, Ctx.ItemName(offer.ItemId), Loc.T("rarity." + tier), Ctx.ItemDesc(offer.ItemId),
                    Ctx.StatLines(it), offer.Price.ToString(), true,
                    afford ? (UnityEngine.Events.UnityAction)(() => { _lastMsg = (Ctx.Flow?.Buy(slot) ?? false) ? "" : Loc.T("shop.poor"); Refresh(); })
                           : () => { _lastMsg = Loc.T("shop.poor"); Refresh(); },
                    icon, tier, afford);
            }
            UiKit.SetText(_msg, _lastMsg ?? "");
            UiKit.SetText(_reroll, Loc.T("shop.reroll", view?.ShopRerollCost ?? 0));
            UiKit.SetText(_close, Loc.T("shop.close"));
            UiKit.SetText(_next, Loc.T("shop.next"));
            UiKit.SetText(_ownedHead, Loc.T("shop.owned") + "   -   " + Loc.T("hint.shop"));
            _owned.Set(Ctx, Ctx.Run.Owned);
        }
    }

    /// <summary>Level-up: four upgrade cards tinted by tier and a reroll.</summary>
    public sealed class LevelScreen : UiScreen
    {
        const int Slots = 4;
        TextMeshProUGUI _title, _sub, _reroll, _hint;
        readonly Card[] _cards = new Card[Slots];

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "LevelUp", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 16f); UiKit.Stretch(v, 20);
            _title = ScreenParts.Ribbon(v, UiTheme.ButtonGreen, 760, 120, 80);
            _title.transform.parent.gameObject.AddComponent<Bob>().Amp = 6;
            _sub = UiKit.Label(v, "", UiTheme.SizeBody + 4, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 900, 44);
            var row = UiKit.HBox(v, "Cards", 22f);
            for (int i = 0; i < Slots; i++) _cards[i] = Card.Create(row, 400, 400, 0.07f * i);
            _hint = UiKit.Label(v, "", UiTheme.SizeSmall + 2, UiTheme.Gold, TextAlignmentOptions.Center); UiKit.FixedSize(_hint.rectTransform, 1400, 34);
            UiKit.MakeButton(v, "Reroll", UiTheme.ButtonGhost, () => { Ctx.Flow?.RerollLevelUp(); Refresh(); }, out _reroll, 520, 84, 34);
        }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop;
            UiKit.SetText(_title, Loc.T("level.title", Ctx.Run.Level));
            UiKit.SetText(_sub, Loc.T("level.sub"));
            UiKit.SetText(_hint, Loc.T("hint.levelup"));
            for (int i = 0; i < Slots; i++)
            {
                int idx = i;
                if (view == null || view.LevelOffers == null || i >= view.LevelOffers.Count) { _cards[i].Set(Color.gray, Loc.T("ui.none"), "", "", "", "", false, null); continue; }
                var o = view.LevelOffers[i];
                var up = cfg.Economy.Upgrade(o.UpgradeId);
                string stat = up != null ? up.stat : o.UpgradeId;
                string line = up != null ? UiContext.ColoredStat(stat, EconomyConfig.UpgradeValue(up, o.Tier)) : "";
                _cards[i].Set(UiTheme.Rarity(cfg, o.Tier), Loc.T("upgrade." + stat), Loc.T("rarity." + o.Tier), "", line, "", true, () => Ctx.Flow?.PickLevelUp(idx),
                    UiSprites.StatIcon(stat), o.Tier);
            }
            UiKit.SetText(_reroll, Loc.T("level.reroll", view?.LevelRerollCost ?? 0));
        }
    }

    /// <summary>Boss chest: two ability cards or keep the current ones.</summary>
    public sealed class ChestScreen : UiScreen
    {
        const int Slots = 2;
        TextMeshProUGUI _title, _sub, _keep, _hint;
        readonly Card[] _cards = new Card[Slots];

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Chest", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 20f); UiKit.Stretch(v, 20);
            _title = ScreenParts.Ribbon(v, new Color(1f, 0.6f, 0.15f), 860, 120, 76);
            _sub = UiKit.Label(v, "", UiTheme.SizeBody + 4, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1100, 46);
            var row = UiKit.HBox(v, "Cards", 40f);
            for (int i = 0; i < Slots; i++) _cards[i] = Card.Create(row, 460, 400, 0.1f * i);
            _hint = UiKit.Label(v, "", UiTheme.SizeSmall + 2, UiTheme.Gold, TextAlignmentOptions.Center); UiKit.FixedSize(_hint.rectTransform, 1400, 34);
            UiKit.MakeButton(v, "Keep", UiTheme.ButtonGhost, () => Ctx.Flow?.PickChest(-1), out _keep, 460, 84, 34);
        }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop;
            UiKit.SetText(_title, Loc.T("chest.title"));
            UiKit.SetText(_sub, Loc.T("chest.sub"));
            UiKit.SetText(_keep, Loc.T("chest.keep"));
            UiKit.SetText(_hint, Loc.T("hint.chest"));
            for (int i = 0; i < Slots; i++)
            {
                int idx = i;
                if (view == null || view.ChestOffers == null || i >= view.ChestOffers.Count) { _cards[i].Set(Color.gray, Loc.T("ui.none"), "", "", "", "", false, null); continue; }
                var o = view.ChestOffers[i];
                _cards[i].Set(UiTheme.Rarity(cfg, 3), Loc.T("ability." + o.AbilityId + ".name"), Loc.T(o.IsSpaceSlot ? "chest.slot.space" : "chest.slot.q"), Loc.T("ability." + o.AbilityId + ".desc"), "", "", true, () => Ctx.Flow?.PickChest(idx),
                    UiSprites.AbilityIcon(o.AbilityId), 3);
            }
        }
    }

    /// <summary>Pause: stats sheet, owned items grid, resume / settings / abort.</summary>
    public sealed class PauseScreen : UiScreen
    {
        TextMeshProUGUI _title, _itemsHead, _items, _statsHead, _stats, _resume, _settings, _abort, _ask, _yes, _no;
        TextMeshProUGUI _quit;
        GameObject _confirm, _abortGo;
        OwnedGrid _grid;

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Pause", UiTheme.Overlay); Root = o.gameObject;
            var p = UiKit.Round(o.transform, "Panel", UiTheme.Panel, true);
            UiKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640, 960));
            UiKit.AddPop(p.rectTransform);
            var v = UiKit.VBox(p.transform, "Column", 12f, TextAnchor.UpperCenter); UiKit.Stretch(v, 30);
            _title = ScreenParts.Ribbon(v, UiTheme.Ribbon, 640, 100, 66);
            var cols = UiKit.HBox(v, "Cols", 30f, TextAnchor.UpperCenter);
            UiKit.FixedSize(cols, 1540, 610);
            // left: owned items (grid + names)
            var left = UiKit.Round(cols, "ItemsPanel", UiTheme.PanelDark); UiKit.FixedSize(left, 740, 610);
            var lv = UiKit.VBox(left.transform, "Items", 8f, TextAnchor.UpperCenter); UiKit.Stretch(lv, 22);
            _itemsHead = UiKit.Label(lv, "", UiTheme.SizeH2 - 6, UiTheme.Gold, TextAlignmentOptions.Center); UiKit.FixedSize(_itemsHead.rectTransform, 680, 48);
            _grid = OwnedGrid.Create(lv, 690, 190, 70, 9);
            _items = UiKit.Label(lv, "", UiTheme.SizeSmall - 3, UiTheme.Text, TextAlignmentOptions.TopLeft); UiKit.FixedSize(_items.rectTransform, 690, 320);
            _items.enableAutoSizing = true; _items.fontSizeMax = 28; _items.fontSizeMin = 12;
            // right: stats sheet
            var right = UiKit.Round(cols, "StatsPanel", UiTheme.PanelDark); UiKit.FixedSize(right, 740, 610);
            var rv = UiKit.VBox(right.transform, "Stats", 8f, TextAnchor.UpperCenter); UiKit.Stretch(rv, 22);
            _statsHead = UiKit.Label(rv, "", UiTheme.SizeH2 - 6, UiTheme.Gold, TextAlignmentOptions.Center); UiKit.FixedSize(_statsHead.rectTransform, 680, 48);
            _stats = UiKit.Label(rv, "", UiTheme.SizeSmall - 2, UiTheme.Text, TextAlignmentOptions.TopLeft); UiKit.FixedSize(_stats.rectTransform, 690, 520);
            _stats.enableAutoSizing = true; _stats.fontSizeMax = 32; _stats.fontSizeMin = 12; _stats.lineSpacing = -8f;
            var row = UiKit.HBox(v, "Buttons", 20f);
            UiKit.MakeButton(row, "Resume", UiTheme.Button, () => Ctx.Flow?.TogglePause(), out _resume, 370, 82, 32);
            UiKit.MakeButton(row, "Settings", UiTheme.ButtonGhost, () => Ctx.OpenSettings?.Invoke(), out _settings, 370, 82, 32);
            var ab = UiKit.MakeButton(row, "Abort", UiTheme.ButtonGhost, () => { _confirm.SetActive(true); _abortGo.SetActive(false); }, out _abort, 370, 82, 32);
            _abortGo = ab.gameObject;
            UiKit.MakeButton(row, "Quit", UiTheme.ButtonDisabled, QuitGame, out _quit, 300, 82, 34);
            var cf = UiKit.HBox(v, "Confirm", 20f); _confirm = cf.gameObject; UiKit.FixedSize(cf, 1400, 82);
            _ask = UiKit.Label(cf, "", UiTheme.SizeBody, UiTheme.Text, TextAlignmentOptions.Center); UiKit.FixedSize(_ask.rectTransform, 700, 60);
            UiKit.MakeButton(cf, "Yes", UiTheme.Button, () => Ctx.QuitRun?.Invoke(), out _yes, 300, 72, 30);
            UiKit.MakeButton(cf, "No", UiTheme.ButtonGhost, () => { _confirm.SetActive(false); _abortGo.SetActive(true); }, out _no, 240, 72, 30);
            _confirm.SetActive(false);
        }

        protected override void OnHidden() { _confirm.SetActive(false); _abortGo.SetActive(true); }

        public static string OwnedList(UiContext ctx)
        {
            var owned = ctx.Run.Owned;
            if (owned == null || owned.Count == 0) return Loc.T("ui.none");
            var sb = new StringBuilder();
            for (int i = 0; i < owned.Count; i++)
            {
                if (i > 0) sb.Append(sb.Length > 0 && i % 6 == 0 ? "\n" : "  ·  ");
                sb.Append(ctx.ItemName(owned[i]));
            }
            return sb.ToString();
        }

        public override void Refresh()
        {
            UiKit.SetText(_title, Loc.T("pause.title"));
            UiKit.SetText(_itemsHead, Loc.T("pause.items"));
            UiKit.SetText(_statsHead, Loc.T("pause.stats"));
            UiKit.SetText(_resume, Loc.T("pause.resume"));
            UiKit.SetText(_settings, Loc.T("ui.settings"));
            UiKit.SetText(_abort, Loc.T("pause.abort"));
            UiKit.SetText(_quit, Loc.T("ui.quit"));
            UiKit.SetText(_ask, Loc.T("pause.abort.ask"));
            UiKit.SetText(_yes, Loc.T("pause.abort.yes"));
            UiKit.SetText(_no, Loc.T("pause.abort.no"));
            var run = Ctx.Run;
            _grid.Set(Ctx, run.Owned);
            var sb = new StringBuilder();
            if (run.Owned.Count == 0) sb.Append(Loc.T("ui.none"));
            for (int i = 0; i < run.Owned.Count; i++) { if (i > 0) sb.Append(i % 3 == 0 ? "\n" : "   "); sb.Append(Ctx.ItemName(run.Owned[i])); }
            UiKit.SetText(_items, sb.ToString());
            // stats sheet from raw sums: label dim, value coloured by sign
            sb.Clear();
            var eco = Ctx.Config.Economy; var raw = run.Stats?.Raw;
            if (raw != null)
                for (int i = 0; i < eco.statKeys.Length && i < raw.Length; i++)
                {
                    if (Mathf.Abs(raw[i]) < 0.001f) continue;
                    bool good = eco.statKeys[i] == "dashCdPct" ? raw[i] <= 0 : raw[i] >= 0;
                    sb.Append("<color=#C9BDF5>").Append(Loc.T("stat." + eco.statKeys[i])).Append("</color>  <color=#").Append(good ? "6BFF7A" : "FF6B6B").Append('>').Append(UiContext.Signed(raw[i])).Append("</color>\n");
                }
            sb.Append('\n').Append("<color=#FFD93D>").Append(Loc.T("pause.stat.kills")).Append(": ").Append(run.Kills)
              .Append("   ").Append(Loc.T("pause.stat.damage")).Append(": ").Append(Mathf.RoundToInt(run.DamageDealt))
              .Append('\n').Append(Loc.T("pause.stat.taken")).Append(": ").Append(run.DamageTaken)
              .Append("   ").Append(Loc.T("pause.stat.marks")).Append(": ").Append(run.MarksEarned).Append("</color>");
            UiKit.SetText(_stats, sb.ToString());
        }
    }

    /// <summary>Game over: wave reached, best; new run, settings (difficulty / style / track) or back to the title.</summary>
    public sealed class GameOverScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _new, _settings, _menu;
        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "GameOver", UiTheme.OverlayLose); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 22f); UiKit.Stretch(v);
            UiKit.AddPop(v, 0f, 0.5f);
            var skull = UiKit.Icon(v, "skull", 200); skull.gameObject.AddComponent<Bob>().Amp = 8;
            _title = ScreenParts.Ribbon(v, new Color(0.9f, 0.15f, 0.3f), 960, 150, 100);
            _sub = UiKit.Label(v, "", UiTheme.SizeH2, UiTheme.Text, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1500, 64);
            UiKit.Gap(v, 14);
            // after a run: start again, or first change difficulty / club style / track, or go back to the title
            var row = UiKit.HBox(v, "Row", 22f);
            UiKit.MakeButton(row, "New", UiTheme.Button, () => Ctx.StartRun?.Invoke(), out _new, 560, 110, 46);
            UiKit.MakeButton(row, "Settings", UiTheme.ButtonGhost, () => Ctx.OpenSettings?.Invoke(), out _settings, 420, 110, 40);
            UiKit.MakeButton(row, "Menu", UiTheme.ButtonGhost, () => Ctx.ToTitle?.Invoke(), out _menu, 420, 110, 40);
        }
        public override void Refresh()
        {
            int reached = Ctx.Run.Wave;
            int cleared = Mathf.Max(0, reached - 1);
            if (cleared > Settings.BestWave) Settings.BestWave = cleared;
            UiKit.SetText(_title, Loc.T("over.title"));
            UiKit.SetText(_sub, Loc.T("over.sub", reached, Settings.BestWave));
            UiKit.SetText(_new, Loc.T("over.new"));
            UiKit.SetText(_settings, Loc.T("ui.settings"));
            UiKit.SetText(_menu, Loc.T("ui.menu"));
        }
    }

    /// <summary>Win: all waves survived; continue endless, new run, settings or back to the title.</summary>
    public sealed class WinScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _endless, _new, _settings, _menu;
        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Win", UiTheme.OverlayWin); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 22f); UiKit.Stretch(v);
            UiKit.AddPop(v, 0f, 0.5f);
            var star = UiKit.Icon(v, "star", 210); var sb = star.gameObject.AddComponent<Bob>(); sb.Amp = 10; sb.Rot = 6f;
            _title = ScreenParts.Ribbon(v, new Color(0.2f, 0.8f, 0.4f), 1000, 150, 100);
            _sub = UiKit.Label(v, "", UiTheme.SizeH2, UiTheme.Text, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1500, 64);
            UiKit.Gap(v, 14);
            var row = UiKit.HBox(v, "Row", 24f);
            UiKit.MakeButton(row, "Endless", UiTheme.Button, () => Ctx.Flow?.ContinueEndless(), out _endless, 520, 104, 42);
            UiKit.MakeButton(row, "New", UiTheme.ButtonGhost, () => Ctx.StartRun?.Invoke(), out _new, 520, 104, 42);
            var row2 = UiKit.HBox(v, "Row2", 24f);
            UiKit.MakeButton(row2, "Settings", UiTheme.ButtonGhost, () => Ctx.OpenSettings?.Invoke(), out _settings, 420, 90, 36);
            UiKit.MakeButton(row2, "Menu", UiTheme.ButtonGhost, () => Ctx.ToTitle?.Invoke(), out _menu, 420, 90, 36);
        }
        public override void Refresh()
        {
            UiKit.SetText(_title, Loc.T("win.title"));
            UiKit.SetText(_sub, Loc.T("win.sub", Ctx.Config.Waves.totalWaves, Ctx.Run.Marks));
            UiKit.SetText(_endless, Loc.T("win.endless"));
            UiKit.SetText(_new, Loc.T("win.new"));
            UiKit.SetText(_settings, Loc.T("ui.settings"));
            UiKit.SetText(_menu, Loc.T("ui.menu"));
        }
    }

    /// <summary>Settings overlay (from the title screen or pause): volumes, toggles, language, difficulty, solo, club style.</summary>
    public sealed class SettingsScreen : UiScreen
    {
        TextMeshProUGUI _title, _musicL, _sfxL, _shake, _lights, _solo, _langL, _styleL, _trackL, _back;
        OptionSlider _lang, _style, _track;
        readonly TextMeshProUGUI[] _diff = new TextMeshProUGUI[4];
        readonly Image[] _diffImg = new Image[4];
        Image _shakeImg, _lightsImg, _soloImg;
        Slider _music, _sfx;
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        public System.Action Closed;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Settings", UiTheme.Overlay); Root = o.gameObject;
            var p = UiKit.Round(o.transform, "Panel", UiTheme.Panel, true);
            UiKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1460, 1040));
            UiKit.AddPop(p.rectTransform);
            var v = UiKit.VBox(p.transform, "Column", 14f, TextAnchor.UpperCenter); UiKit.Stretch(v, 30);
            _title = ScreenParts.Ribbon(v, UiTheme.ButtonGhost, 620, 100, 66);
            _musicL = SliderRow(v, out _music, v2 => Settings.MusicVolume = v2);
            _sfxL = SliderRow(v, out _sfx, v2 => Settings.SfxVolume = v2);
            _shakeImg = UiKit.MakeButton(v, "Shake", UiTheme.ButtonGhost, () => { Settings.ScreenShake = !Settings.ScreenShake; Refresh(); }, out _shake, 760, 72, 32).GetComponent<Image>();
            _lightsImg = UiKit.MakeButton(v, "Lights", UiTheme.ButtonGhost, () => { Settings.Lights = !Settings.Lights; Refresh(); }, out _lights, 760, 72, 32).GetComponent<Image>();
            _soloImg = UiKit.MakeButton(v, "Solo", UiTheme.ButtonGhost, () => { Settings.PlaySolo = !Settings.PlaySolo; Refresh(); }, out _solo, 760, 72, 32).GetComponent<Image>();
            // language, club style (switches live, also mid-run) and one of that style's three tracks: segmented sliders
            _langL = OptionRow(v, "LangRow", Settings.LanguageNames, () => Settings.LanguageIndex, i => Settings.Language = Settings.LanguageCodes[i], out _lang);
            _styleL = OptionRow(v, "StyleRow", StyleLabels(), () => (int)Settings.Style, i => Settings.Style = (AfterHour.Core.ClubTheme)i, out _style);
            _trackL = OptionRow(v, "TrackRow", TrackLabels(), () => System.Array.IndexOf(Settings.StyleTracks, Settings.Track), i => Settings.SetTrack(Settings.StyleTracks[i]), out _track);
            var row = UiKit.HBox(v, "Diff", 12f);
            for (int i = 0; i < 4; i++)
            {
                int bpm = Bpms[i];
                var b = UiKit.MakeButton(row, "Diff" + bpm, UiTheme.ButtonGhost, () => { Settings.Bpm = bpm; Refresh(); }, out _diff[i], 320, 84, 26);
                _diffImg[i] = b.GetComponent<Image>();
            }
            UiKit.Gap(v, 4);
            UiKit.MakeButton(v, "Back", UiTheme.Button, () => Closed?.Invoke(), out _back, 480, 88, 38);
        }

        static string[] StyleLabels() => new[] { Loc.T("set.opt.neon"), Loc.T("set.opt.bunker") };
        static string[] TrackLabels() { var t = Settings.StyleTracks; var r = new string[t.Length]; for (int i = 0; i < r.Length; i++) r[i] = Loc.T("music." + t[i]); return r; }

        /// <summary>Row label on the left (like the volume rows) + a segmented slider on the right.</summary>
        TextMeshProUGUI OptionRow(Transform parent, string name, string[] labels, System.Func<int> get, System.Action<int> set, out OptionSlider slider)
        {
            var row = UiKit.HBox(parent, name, 24f);
            var label = UiKit.Label(row, "", UiTheme.SizeBody + 2, UiTheme.Text, TextAlignmentOptions.Right);
            UiKit.FixedSize(label.rectTransform, 360, 56); label.textWrappingMode = TextWrappingModes.NoWrap;
            slider = UiKit.OptionSlider(row, "Options", 640, 60, labels, get, set, UiTheme.SizeBody);
            return label;
        }

        TextMeshProUGUI SliderRow(Transform parent, out Slider slider, UnityEngine.Events.UnityAction<float> onChange)
        {
            var row = UiKit.HBox(parent, "SliderRow", 24f);
            var label = UiKit.Label(row, "", UiTheme.SizeBody + 2, UiTheme.Text, TextAlignmentOptions.Right);
            UiKit.FixedSize(label.rectTransform, 360, 56); label.textWrappingMode = TextWrappingModes.NoWrap;
            var bg = UiKit.Sprite(row, "Slider", UiSprites.Pill, UiTheme.BarBack, true);
            UiKit.FixedSize(bg, 640, 46);
            var inner = UiKit.Sprite(bg.transform, "Inner", UiSprites.PlainPill, Color.white); UiKit.Stretch(inner.rectTransform, 4f);
            var m = inner.gameObject.AddComponent<Mask>(); m.showMaskGraphic = false;
            var fill = UiKit.Sprite(inner.transform, "Fill", UiSprites.BarFill, UiTheme.Accent);
            UiKit.Stretch(fill.rectTransform);
            var area = UiKit.Rect(bg.transform, "HandleArea"); UiKit.Stretch(area, 0f); area.offsetMin = new Vector2(22, 0); area.offsetMax = new Vector2(-22, 0);
            var handle = UiKit.Sprite(area, "Handle", UiSprites.Badge, Color.white, true);
            handle.rectTransform.anchorMin = new Vector2(0, 0); handle.rectTransform.anchorMax = new Vector2(0, 1); handle.rectTransform.pivot = new Vector2(0.5f, 0.5f); handle.rectTransform.anchoredPosition = Vector2.zero; handle.rectTransform.sizeDelta = new Vector2(56, 16);
            slider = bg.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle; slider.fillRect = fill.rectTransform; slider.handleRect = handle.rectTransform; slider.direction = Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.minValue = 0; slider.maxValue = 1; slider.wholeNumbers = false;
            slider.onValueChanged.AddListener(onChange);
            return label;
        }

        public override void Refresh()
        {
            UiKit.SetText(_title, Loc.T("set.title"));
            UiKit.SetText(_musicL, Loc.T("set.music") + " " + Mathf.RoundToInt(Settings.MusicVolume * 100) + " %");
            UiKit.SetText(_sfxL, Loc.T("set.sfx") + " " + Mathf.RoundToInt(Settings.SfxVolume * 100) + " %");
            _music.SetValueWithoutNotify(Settings.MusicVolume); _sfx.SetValueWithoutNotify(Settings.SfxVolume);
            string on = Settings.Language == "de" ? "An" : "On", off = Settings.Language == "de" ? "Aus" : "Off";
            UiKit.SetText(_shake, Loc.T("set.shake") + ": " + (Settings.ScreenShake ? on : off)); _shakeImg.color = Settings.ScreenShake ? UiTheme.ButtonGreen : UiTheme.ButtonDisabled;
            UiKit.SetText(_lights, Loc.T("set.lights") + ": " + (Settings.Lights ? on : off)); _lightsImg.color = Settings.Lights ? UiTheme.ButtonGreen : UiTheme.ButtonDisabled;
            UiKit.SetText(_solo, Loc.T("set.solo") + ": " + (Settings.PlaySolo ? on : off)); _soloImg.color = Settings.PlaySolo ? UiTheme.ButtonGreen : UiTheme.ButtonDisabled;
            UiKit.SetText(_langL, Loc.T("set.language")); _lang.SetOptions(Settings.LanguageNames); _lang.Refresh();
            UiKit.SetText(_styleL, Loc.T("set.style")); _style.SetOptions(StyleLabels()); _style.Refresh();
            UiKit.SetText(_trackL, Loc.T("set.track")); _track.SetOptions(TrackLabels()); _track.Refresh();
            UiKit.SetText(_back, Loc.T("ui.back"));
            for (int i = 0; i < 4; i++)
            {
                UiKit.SetText(_diff[i], ScreenParts.Lines(Loc.T("ui.diff." + Bpms[i])));
                _diffImg[i].color = Settings.Bpm == Bpms[i] ? UiTheme.Button : UiTheme.ButtonGhost;
            }
        }
    }
}

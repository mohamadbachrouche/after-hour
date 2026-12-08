using System.Text;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHour.UI
{
    // The greybox overlay screens (start, intermission, shop, level-up, chest, pause, game over, win,
    // settings). Each builds itself from code with UiKit and reads state through UiContext.

    /// <summary>Title screen: start, difficulty (BPM preset), language, settings.</summary>
    public sealed class StartScreen : UiScreen
    {
        TextMeshProUGUI _title, _start, _cont, _lang, _settings, _diffLabel;
        readonly TextMeshProUGUI[] _diff = new TextMeshProUGUI[4];
        readonly Image[] _diffImg = new Image[4];
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        GameObject _contGo;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "StartScreen", new Color(0.03f, 0.02f, 0.05f, 1f));
            Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 18f);
            UiKit.Stretch(v);
            _title = UiKit.Label(v, "", UiTheme.SizeTitle, UiTheme.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UiKit.FixedSize(_title.rectTransform, 1200, 150);
            _diffLabel = UiKit.Label(v, "", UiTheme.SizeSmall, UiTheme.TextDim, TextAlignmentOptions.Center);
            UiKit.FixedSize(_diffLabel.rectTransform, 600, 34);
            var row = UiKit.HBox(v, "Diff", 14f);
            for (int i = 0; i < 4; i++)
            {
                int bpm = Bpms[i];
                var b = UiKit.MakeButton(row, "Diff" + bpm, UiTheme.ButtonGhost, () => { Settings.Bpm = bpm; Refresh(); }, out _diff[i], 380, 76, UiTheme.SizeSmall + 2);
                _diffImg[i] = b.GetComponent<Image>();
            }
            UiKit.Gap(v, 16);
            var c = UiKit.MakeButton(v, "Continue", UiTheme.ButtonGhost, () => { if (Ctx.Arena?.Get<AfterHour.Items.RunFlow>()?.ContinueSavedRun() != true) Ctx.StartRun?.Invoke(); }, out _cont);
            _contGo = c.gameObject;
            UiKit.MakeButton(v, "Start", UiTheme.Button, () => Ctx.StartRun?.Invoke(), out _start);
            UiKit.MakeButton(v, "Language", UiTheme.ButtonGhost, () => { Settings.Language = Settings.Language == "de" ? "en" : "de"; }, out _lang);
            UiKit.MakeButton(v, "Settings", UiTheme.ButtonGhost, () => Ctx.OpenSettings?.Invoke(), out _settings);
        }

        public override void Refresh()
        {
            UiKit.SetText(_title, Loc.T("ui.title"));
            UiKit.SetText(_diffLabel, Loc.T("ui.difficulty"));
            UiKit.SetText(_start, Loc.T("ui.start"));
            UiKit.SetText(_cont, Loc.T("ui.continue"));
            UiKit.SetText(_lang, Loc.T("ui.language"));
            UiKit.SetText(_settings, Loc.T("ui.settings"));
            for (int i = 0; i < 4; i++)
            {
                UiKit.SetText(_diff[i], Loc.T("ui.diff." + Bpms[i]));
                _diffImg[i].color = Settings.Bpm == Bpms[i] ? UiTheme.Button : UiTheme.ButtonGhost;
            }
            // Continue only when the run flow has a saved run.
            UiKit.SetActive(_contGo, Ctx.Arena?.Get<AfterHour.Items.RunFlow>()?.HasSavedRun == true);
        }
    }

    /// <summary>Between waves: wave cleared, healed HP, modifiers of the next wave, Shop / Next wave.</summary>
    public sealed class IntermissionScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _heal, _modsHead, _mods, _shop, _next;

        protected override void Build(Transform canvas)
        {
            var p = UiKit.Panel(canvas, "Intermission", UiTheme.Panel);
            Root = p.gameObject;
            UiKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1100, 640));
            var v = UiKit.VBox(p.transform, "Column", 14f);
            UiKit.Stretch(v, 30);
            _title = UiKit.Label(v, "", UiTheme.SizeH1, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 1000, 80);
            _heal = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.Good, TextAlignmentOptions.Center); UiKit.FixedSize(_heal.rectTransform, 1000, 36);
            _sub = UiKit.Label(v, "", UiTheme.SizeSmall, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1000, 34);
            _modsHead = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.Accent, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_modsHead.rectTransform, 1000, 40);
            _mods = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.Text, TextAlignmentOptions.Top); UiKit.FixedSize(_mods.rectTransform, 700, 200);
            var row = UiKit.HBox(v, "Buttons", 24f);
            UiKit.MakeButton(row, "Shop", UiTheme.ButtonGhost, () => Ctx.Flow?.OpenShop(), out _shop, 420, 76);
            UiKit.MakeButton(row, "Next", UiTheme.Button, () => Ctx.Flow?.ContinueToNextWave(), out _next, 520, 76);
        }

        public override void Refresh()
        {
            int wave = Ctx.Run.Wave;
            UiKit.SetText(_title, Loc.T("inter.title", wave));
            int healed = Ctx.Shop?.LastWaveHealed ?? 0;
            UiKit.SetText(_heal, healed > 0 ? Loc.T("inter.healed", healed) : "");
            UiKit.SetText(_sub, Loc.T("inter.sub"));
            UiKit.SetText(_modsHead, Loc.T("inter.next.mods"));
            var sb = new StringBuilder();
            var keys = Ctx.Waves?.ModifierKeys(wave + 1);
            if (keys == null || keys.Count == 0) sb.Append(Loc.T("mod.none"));
            else for (int i = 0; i < keys.Count; i++) { if (i > 0) sb.Append('\n'); sb.Append("• ").Append(Loc.T(keys[i])); }
            UiKit.SetText(_mods, sb.ToString());
            UiKit.SetText(_shop, Loc.T("inter.shop"));
            UiKit.SetText(_next, Loc.T("inter.next"));
        }
    }

    /// <summary>The bar shop: four item cards, reroll, back, next wave, owned items.</summary>
    public sealed class ShopScreen : UiScreen
    {
        const int Slots = 4;
        TextMeshProUGUI _title, _marks, _msg, _owned, _ownedHead, _reroll, _close, _next;
        readonly Card[] _cards = new Card[Slots];
        string _lastMsg;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Shop", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 14f); UiKit.Stretch(v, 20);
            _title = UiKit.Label(v, "", UiTheme.SizeH1, UiTheme.Accent, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 800, 76);
            _marks = UiKit.Label(v, "", UiTheme.SizeH2 - 6, UiTheme.Marks, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_marks.rectTransform, 800, 50);
            var row = UiKit.HBox(v, "Cards", 20f);
            for (int i = 0; i < Slots; i++) _cards[i] = Card.Create(row, 400, 470);
            _msg = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.Accent, TextAlignmentOptions.Center); UiKit.FixedSize(_msg.rectTransform, 1000, 36);
            var btns = UiKit.HBox(v, "Buttons", 20f);
            UiKit.MakeButton(btns, "Reroll", UiTheme.ButtonGhost, () => { if (!(Ctx.Flow?.RerollShop() ?? false)) _lastMsg = Loc.T("shop.poor"); else _lastMsg = ""; Refresh(); }, out _reroll, 420, 70);
            UiKit.MakeButton(btns, "Close", UiTheme.ButtonGhost, () => Ctx.Flow?.CloseShop(), out _close, 340, 70);
            UiKit.MakeButton(btns, "Next", UiTheme.Button, () => Ctx.Flow?.ContinueToNextWave(), out _next, 400, 70);
            _ownedHead = UiKit.Label(v, "", UiTheme.SizeSmall, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_ownedHead.rectTransform, 800, 30);
            _owned = UiKit.Label(v, "", UiTheme.SizeSmall, UiTheme.Text, TextAlignmentOptions.Top); UiKit.FixedSize(_owned.rectTransform, 1700, 70);
        }

        protected override void OnHidden() { _lastMsg = ""; }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop;
            UiKit.SetText(_title, Loc.T("shop.title"));
            UiKit.SetText(_marks, Loc.T("shop.marks", Ctx.Run.Marks));
            for (int i = 0; i < Slots; i++)
            {
                int slot = i;
                if (view == null || view.ShopOffers == null || i >= view.ShopOffers.Count)
                {
                    _cards[i].Set(Color.gray, Loc.T("ui.none"), "", "", "", "", false, null); continue;
                }
                var offer = view.ShopOffers[i];
                var it = cfg.Economy.Item(offer.ItemId);
                var col = UiTheme.Rarity(cfg, it != null ? it.rarity : 0);
                if (offer.Sold) { _cards[i].Set(UiTheme.ButtonDisabled, Loc.T("shop.sold"), "", "", "", "", false, null); continue; }
                bool afford = Ctx.Run.Marks >= offer.Price;
                _cards[i].Set(col, Ctx.ItemName(offer.ItemId), Loc.T("rarity." + (it != null ? it.rarity : 0)), Ctx.ItemDesc(offer.ItemId),
                    Ctx.StatLines(it), offer.Price + " ●", true,
                    () => { _lastMsg = (Ctx.Flow?.Buy(slot) ?? false) ? "" : Loc.T("shop.poor"); Refresh(); });
                if (!afford) _cards[i].Set(col * 0.6f, Ctx.ItemName(offer.ItemId), Loc.T("rarity." + (it != null ? it.rarity : 0)), Ctx.ItemDesc(offer.ItemId),
                    Ctx.StatLines(it), offer.Price + " ●", true, () => { _lastMsg = Loc.T("shop.poor"); Refresh(); });
            }
            UiKit.SetText(_msg, _lastMsg ?? "");
            UiKit.SetText(_reroll, Loc.T("shop.reroll", view?.ShopRerollCost ?? 0));
            UiKit.SetText(_close, Loc.T("shop.close"));
            UiKit.SetText(_next, Loc.T("shop.next"));
            UiKit.SetText(_ownedHead, Loc.T("shop.owned"));
            UiKit.SetText(_owned, PauseScreen.OwnedList(Ctx));
        }
    }

    /// <summary>Level-up: four upgrade cards and a reroll.</summary>
    public sealed class LevelScreen : UiScreen
    {
        const int Slots = 4;
        TextMeshProUGUI _title, _sub, _reroll;
        readonly Card[] _cards = new Card[Slots];

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "LevelUp", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 18f); UiKit.Stretch(v, 20);
            _title = UiKit.Label(v, "", UiTheme.SizeH1, UiTheme.Xp, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 800, 80);
            _sub = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 800, 40);
            var row = UiKit.HBox(v, "Cards", 20f);
            for (int i = 0; i < Slots; i++) _cards[i] = Card.Create(row, 400, 380);
            UiKit.MakeButton(v, "Reroll", UiTheme.ButtonGhost, () => { Ctx.Flow?.RerollLevelUp(); Refresh(); }, out _reroll, 460, 70);
        }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop;
            UiKit.SetText(_title, Loc.T("level.title", Ctx.Run.Level));
            UiKit.SetText(_sub, Loc.T("level.sub"));
            for (int i = 0; i < Slots; i++)
            {
                int idx = i;
                if (view == null || view.LevelOffers == null || i >= view.LevelOffers.Count) { _cards[i].Set(Color.gray, Loc.T("ui.none"), "", "", "", "", false, null); continue; }
                var o = view.LevelOffers[i];
                var up = cfg.Economy.Upgrade(o.UpgradeId);
                string stat = up != null ? up.stat : o.UpgradeId;
                string line = up != null ? UiContext.Signed(EconomyConfig.UpgradeValue(up, o.Tier)) + " " + Loc.T("stat." + stat) : "";
                _cards[i].Set(UiTheme.Rarity(cfg, o.Tier), Loc.T("upgrade." + stat), Loc.T("rarity." + o.Tier), "", line, "", true, () => Ctx.Flow?.PickLevelUp(idx));
            }
            UiKit.SetText(_reroll, Loc.T("level.reroll", view?.LevelRerollCost ?? 0));
        }
    }

    /// <summary>Boss chest: two ability offers or keep the current ones.</summary>
    public sealed class ChestScreen : UiScreen
    {
        const int Slots = 2;
        TextMeshProUGUI _title, _sub, _keep;
        readonly Card[] _cards = new Card[Slots];

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Chest", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 18f); UiKit.Stretch(v, 20);
            _title = UiKit.Label(v, "", UiTheme.SizeH1, UiTheme.Accent, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 800, 80);
            _sub = UiKit.Label(v, "", UiTheme.SizeBody, UiTheme.TextDim, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1000, 40);
            var row = UiKit.HBox(v, "Cards", 30f);
            for (int i = 0; i < Slots; i++) _cards[i] = Card.Create(row, 420, 300);
            UiKit.MakeButton(v, "Keep", UiTheme.ButtonGhost, () => Ctx.Flow?.PickChest(-1), out _keep, 420, 70);
        }

        public override void Refresh()
        {
            var cfg = Ctx.Config; var view = Ctx.Shop;
            UiKit.SetText(_title, Loc.T("chest.title"));
            UiKit.SetText(_sub, Loc.T("chest.sub"));
            UiKit.SetText(_keep, Loc.T("chest.keep"));
            for (int i = 0; i < Slots; i++)
            {
                int idx = i;
                if (view == null || view.ChestOffers == null || i >= view.ChestOffers.Count) { _cards[i].Set(Color.gray, Loc.T("ui.none"), "", "", "", "", false, null); continue; }
                var o = view.ChestOffers[i];
                _cards[i].Set(UiTheme.Rarity(cfg, 3), Ctx.AbilityName(o.AbilityId), Loc.T(o.IsSpaceSlot ? "chest.slot.space" : "chest.slot.q"), "", "", "", true, () => Ctx.Flow?.PickChest(idx));
            }
        }
    }

    /// <summary>Pause: owned items, stats sheet, resume / settings / abort.</summary>
    public sealed class PauseScreen : UiScreen
    {
        TextMeshProUGUI _title, _itemsHead, _items, _statsHead, _stats, _resume, _settings, _abort, _ask, _yes, _no;
        GameObject _confirm, _abortGo;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Pause", UiTheme.Overlay); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 14f); UiKit.Stretch(v, 20);
            _title = UiKit.Label(v, "", UiTheme.SizeH1, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 800, 76);
            var cols = UiKit.HBox(v, "Cols", 60f, TextAnchor.UpperCenter);
            UiKit.FixedSize(cols, 1500, 560);
            var left = UiKit.VBox(cols, "Items", 8f, TextAnchor.UpperLeft); UiKit.FixedSize(left, 700, 560);
            _itemsHead = UiKit.Label(left, "", UiTheme.SizeH2 - 8, UiTheme.Accent, TextAlignmentOptions.Left, FontStyles.Bold); UiKit.FixedSize(_itemsHead.rectTransform, 700, 50);
            _items = UiKit.Label(left, "", UiTheme.SizeSmall, UiTheme.Text, TextAlignmentOptions.TopLeft); UiKit.FixedSize(_items.rectTransform, 700, 480);
            var right = UiKit.VBox(cols, "Stats", 8f, TextAnchor.UpperLeft); UiKit.FixedSize(right, 700, 560);
            _statsHead = UiKit.Label(right, "", UiTheme.SizeH2 - 8, UiTheme.Accent, TextAlignmentOptions.Left, FontStyles.Bold); UiKit.FixedSize(_statsHead.rectTransform, 700, 50);
            _stats = UiKit.Label(right, "", UiTheme.SizeSmall - 2, UiTheme.Text, TextAlignmentOptions.TopLeft); UiKit.FixedSize(_stats.rectTransform, 700, 500);
            var row = UiKit.HBox(v, "Buttons", 20f);
            UiKit.MakeButton(row, "Resume", UiTheme.Button, () => Ctx.Flow?.TogglePause(), out _resume, 360, 70);
            UiKit.MakeButton(row, "Settings", UiTheme.ButtonGhost, () => Ctx.OpenSettings?.Invoke(), out _settings, 360, 70);
            var ab = UiKit.MakeButton(row, "Abort", UiTheme.ButtonGhost, () => { _confirm.SetActive(true); _abortGo.SetActive(false); }, out _abort, 360, 70);
            _abortGo = ab.gameObject;
            var cf = UiKit.HBox(v, "Confirm", 20f); _confirm = cf.gameObject; UiKit.FixedSize(cf, 1400, 70);
            _ask = UiKit.Label(cf, "", UiTheme.SizeSmall + 2, UiTheme.Text, TextAlignmentOptions.Center); UiKit.FixedSize(_ask.rectTransform, 700, 60);
            UiKit.MakeButton(cf, "Yes", UiTheme.Button, () => Ctx.QuitRun?.Invoke(), out _yes, 280, 60, UiTheme.SizeSmall);
            UiKit.MakeButton(cf, "No", UiTheme.ButtonGhost, () => { _confirm.SetActive(false); _abortGo.SetActive(true); }, out _no, 200, 60, UiTheme.SizeSmall);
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
            UiKit.SetText(_ask, Loc.T("pause.abort.ask"));
            UiKit.SetText(_yes, Loc.T("pause.abort.yes"));
            UiKit.SetText(_no, Loc.T("pause.abort.no"));
            var run = Ctx.Run;
            // owned items, one per line
            var sb = new StringBuilder();
            if (run.Owned.Count == 0) sb.Append(Loc.T("ui.none"));
            for (int i = 0; i < run.Owned.Count; i++) { if (i > 0) sb.Append('\n'); sb.Append(Ctx.ItemName(run.Owned[i])); }
            UiKit.SetText(_items, sb.ToString());
            // stats sheet from raw sums
            sb.Clear();
            var eco = Ctx.Config.Economy; var raw = run.Stats?.Raw;
            if (raw != null)
                for (int i = 0; i < eco.statKeys.Length && i < raw.Length; i++)
                    sb.Append(Loc.T("stat." + eco.statKeys[i])).Append(": ").Append(UiContext.Signed(raw[i])).Append('\n');
            sb.Append('\n').Append(Loc.T("pause.stat.kills")).Append(": ").Append(run.Kills)
              .Append("   ").Append(Loc.T("pause.stat.damage")).Append(": ").Append(Mathf.RoundToInt(run.DamageDealt))
              .Append('\n').Append(Loc.T("pause.stat.taken")).Append(": ").Append(run.DamageTaken)
              .Append("   ").Append(Loc.T("pause.stat.marks")).Append(": ").Append(run.MarksEarned);
            UiKit.SetText(_stats, sb.ToString());
        }
    }

    /// <summary>Game over: wave reached, best, new run.</summary>
    public sealed class GameOverScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _new;
        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "GameOver", new Color(0.05f, 0f, 0.02f, 0.9f)); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 24f); UiKit.Stretch(v);
            _title = UiKit.Label(v, "", UiTheme.SizeH1 + 8, UiTheme.Accent, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 1500, 100);
            _sub = UiKit.Label(v, "", UiTheme.SizeH2 - 8, UiTheme.Text, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1500, 60);
            UiKit.MakeButton(v, "New", UiTheme.Button, () => Ctx.StartRun?.Invoke(), out _new);
        }
        public override void Refresh()
        {
            int reached = Ctx.Run.Wave;
            int cleared = Mathf.Max(0, reached - 1);
            if (cleared > Settings.BestWave) Settings.BestWave = cleared;
            UiKit.SetText(_title, Loc.T("over.title"));
            UiKit.SetText(_sub, Loc.T("over.sub", reached, Settings.BestWave));
            UiKit.SetText(_new, Loc.T("over.new"));
        }
    }

    /// <summary>Win: all waves survived; continue endless or new run.</summary>
    public sealed class WinScreen : UiScreen
    {
        TextMeshProUGUI _title, _sub, _endless, _new;
        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Win", new Color(0.02f, 0.04f, 0.02f, 0.9f)); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 24f); UiKit.Stretch(v);
            _title = UiKit.Label(v, "", UiTheme.SizeH1 + 8, UiTheme.Good, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 1500, 100);
            _sub = UiKit.Label(v, "", UiTheme.SizeH2 - 8, UiTheme.Text, TextAlignmentOptions.Center); UiKit.FixedSize(_sub.rectTransform, 1500, 60);
            var row = UiKit.HBox(v, "Row", 24f);
            UiKit.MakeButton(row, "Endless", UiTheme.Button, () => Ctx.Flow?.ContinueEndless(), out _endless);
            UiKit.MakeButton(row, "New", UiTheme.ButtonGhost, () => Ctx.StartRun?.Invoke(), out _new);
        }
        public override void Refresh()
        {
            UiKit.SetText(_title, Loc.T("win.title"));
            UiKit.SetText(_sub, Loc.T("win.sub", Ctx.Config.Waves.totalWaves, Ctx.Run.Marks));
            UiKit.SetText(_endless, Loc.T("win.endless"));
            UiKit.SetText(_new, Loc.T("win.new"));
        }
    }

    /// <summary>Settings overlay (from the title screen or pause): volumes, toggles, language, difficulty, solo.</summary>
    public sealed class SettingsScreen : UiScreen
    {
        TextMeshProUGUI _title, _musicL, _sfxL, _shake, _lights, _lang, _solo, _back;
        readonly TextMeshProUGUI[] _diff = new TextMeshProUGUI[4];
        readonly Image[] _diffImg = new Image[4];
        Slider _music, _sfx;
        static readonly int[] Bpms = { 130, 140, 150, 160 };
        public System.Action Closed;

        protected override void Build(Transform canvas)
        {
            var o = FullOverlay(canvas, "Settings", new Color(0f, 0f, 0f, 0.93f)); Root = o.gameObject;
            var v = UiKit.VBox(o.transform, "Column", 14f); UiKit.Stretch(v, 20);
            _title = UiKit.Label(v, "", UiTheme.SizeH1, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_title.rectTransform, 800, 80);
            _musicL = SliderRow(v, out _music, v2 => Settings.MusicVolume = v2);
            _sfxL = SliderRow(v, out _sfx, v2 => Settings.SfxVolume = v2);
            UiKit.MakeButton(v, "Shake", UiTheme.ButtonGhost, () => { Settings.ScreenShake = !Settings.ScreenShake; Refresh(); }, out _shake, 700, 64);
            UiKit.MakeButton(v, "Lights", UiTheme.ButtonGhost, () => { Settings.Lights = !Settings.Lights; Refresh(); }, out _lights, 700, 64);
            UiKit.MakeButton(v, "Solo", UiTheme.ButtonGhost, () => { Settings.PlaySolo = !Settings.PlaySolo; Refresh(); }, out _solo, 700, 64);
            UiKit.MakeButton(v, "Lang", UiTheme.ButtonGhost, () => { Settings.Language = Settings.Language == "de" ? "en" : "de"; }, out _lang, 700, 64);
            var row = UiKit.HBox(v, "Diff", 10f);
            for (int i = 0; i < 4; i++)
            {
                int bpm = Bpms[i];
                var b = UiKit.MakeButton(row, "Diff" + bpm, UiTheme.ButtonGhost, () => { Settings.Bpm = bpm; Refresh(); }, out _diff[i], 340, 64, UiTheme.SizeSmall);
                _diffImg[i] = b.GetComponent<Image>();
            }
            UiKit.MakeButton(v, "Back", UiTheme.Button, () => Closed?.Invoke(), out _back, 420, 70);
        }

        TextMeshProUGUI SliderRow(Transform parent, out Slider slider, UnityEngine.Events.UnityAction<float> onChange)
        {
            var row = UiKit.HBox(parent, "SliderRow", 20f);
            var label = UiKit.Label(row, "", UiTheme.SizeBody, UiTheme.Text, TextAlignmentOptions.Right);
            UiKit.FixedSize(label.rectTransform, 300, 50);
            var bg = UiKit.Panel(row, "Slider", UiTheme.BarBack);
            UiKit.FixedSize(bg, 500, 36);
            var fill = UiKit.Panel(bg.transform, "Fill", UiTheme.Accent);
            fill.raycastTarget = false; UiKit.Stretch(fill.rectTransform);
            slider = bg.gameObject.AddComponent<Slider>();
            slider.targetGraphic = bg; slider.fillRect = fill.rectTransform; slider.direction = Slider.Direction.LeftToRight;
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
            UiKit.SetText(_shake, Loc.T("set.shake") + ": " + (Settings.ScreenShake ? on : off));
            UiKit.SetText(_lights, Loc.T("set.lights") + ": " + (Settings.Lights ? on : off));
            UiKit.SetText(_solo, Loc.T("set.solo") + ": " + (Settings.PlaySolo ? on : off));
            UiKit.SetText(_lang, Loc.T("ui.language"));
            UiKit.SetText(_back, Loc.T("ui.back"));
            for (int i = 0; i < 4; i++)
            {
                UiKit.SetText(_diff[i], Loc.T("ui.diff." + Bpms[i]));
                _diffImg[i].color = Settings.Bpm == Bpms[i] ? UiTheme.Button : UiTheme.ButtonGhost;
            }
        }
    }
}

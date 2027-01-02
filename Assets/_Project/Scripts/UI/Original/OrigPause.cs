using System.Collections.Generic;
using System.Globalization;
using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>Shows its target while the pointer is over this element (#pause-list li:hover .tip).</summary>
    sealed class HoverShow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public GameObject Target;
        public void OnPointerEnter(PointerEventData e) { if (Target != null) Target.SetActive(true); }
        public void OnPointerExit(PointerEventData e) { if (Target != null) Target.SetActive(false); }
        void OnDisable() { if (Target != null) Target.SetActive(false); }
    }

    /// <summary>
    /// Pause / settings overlay (#ov-pause): item grid with tooltips (left), stats sheet (right), "Einstellungen" with
    /// volume sliders, checkboxes, language, test mode (password 1234, jump to wave, test shop), Weiter / Run abbrechen
    /// with confirmation and Frau Muschel. Outside a run (start, game over, win) it opens as a plain settings page
    /// (no items/stats, "Zurück" instead of Weiter). Own songs: see <see cref="SongsPanel"/>.
    /// </summary>
    public sealed class PauseScreen : UiScreen
    {
        public System.Action OpenTestShop;
        GameObject _itemsPanel, _statsPanel, _actions, _confirm, _abortBtn, _testJump, _testPass, _muschelPass, _soloRow;
        RectTransform _itemList, _statList;
        TextMeshProUGUI _title, _itemsHead, _statsHead, _musicL, _sfxL, _musicOut, _sfxOut, _passL, _passMsg, _muschelMsg, _confirmAsk, _jumpL, _langL;
        OrigRange _music, _sfx;
        OrigCheck _shake, _lights, _solo, _aiVamp, _aiPartner, _record;
        GameObject _aiRow, _profileRow; TextMeshProUGUI _profileL, _aiNote; OrigButton[] _profiles;
        SongsPanel _songsPanel;
        OrigButton _test, _resume, _abort, _yes, _no, _passOk, _jump, _testShop, _muschel, _muschelOk, _de, _en;
        TMP_InputField _pass, _wave, _muschelInput;
        string _itemSig = "", _statSig = "";
        public bool SettingsOnly => Ctx.SettingsOnly != null && Ctx.SettingsOnly();

        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "Pause");
            BuildItemsPanel(o); BuildStatsPanel(o);
            _title = OK.Label(o, "", 4f, Color.white, true);
            // .vol
            var vol = OK.Col(o, "Vol", 0.8f, TextAnchor.UpperCenter, false);
            _musicL = VolRow(vol, out _music, out _musicOut, v => Settings.MusicVolume = v / 100f);
            _sfxL = VolRow(vol, out _sfx, out _sfxOut, v => Settings.SfxVolume = v / 100f);
            _songsPanel = new SongsPanel(); _songsPanel.Build(Ctx, o);   // music row, BPM row, song map (own songs)
            _shake = OK.Check(o, "", Settings.ScreenShake, v => Settings.ScreenShake = v);
            _lights = OK.Check(o, "", Settings.Lights, v => Settings.Lights = v);
            _solo = OK.Check(o, "", Settings.PlaySolo, v => Settings.PlaySolo = v); _soloRow = _solo.gameObject;
            BuildAi(o);
            var lrow = OK.Row(o, "Lang", 1.2f); _langL = OK.Label(lrow, "", 1.7f, OrigColors.Text);
            _de = Btn(lrow, "Deutsch", () => { Settings.Language = "de"; Refresh(); }, true, 1.3f);
            _en = Btn(lrow, "English", () => { Settings.Language = "en"; Refresh(); }, true, 1.3f);
            var trow = OK.Row(o, "Test", 1f); _test = Btn(trow, "", OnTestClicked, true);
            var prow = OK.Row(o, "TestPass", 1f); _testPass = prow.gameObject;
            _passL = OK.Label(prow, "", 1.4f, OrigColors.Text);
            _pass = OK.Input(prow, 10f, 1.5f, true);
            _pass.onSubmit.AddListener(_ => CheckPassword());
            _passOk = Btn(prow, "OK", CheckPassword, false);
            _passMsg = OK.Label(prow, "", 1.4f, OrigColors.RedLight);
            var jrow = OK.Row(o, "Jump", 1f); _testJump = jrow.gameObject;
            _jumpL = OK.Label(jrow, "", 1.7f, OrigColors.Text);
            _wave = OK.Input(jrow, 7f, 1.6f, false, "", "10", true);
            _jump = Btn(jrow, "", Jump, true);
            _testShop = Btn(jrow, "", () => OpenTestShop?.Invoke(), true);
            var arow = OK.Row(o, "Actions", 1f); _actions = arow.gameObject;
            _resume = Btn(arow, "", () => Ctx.CloseSettings?.Invoke(), false);
            _abort = Btn(arow, "", () => { _confirm.SetActive(true); _actions.SetActive(false); }, true); _abortBtn = _abort.gameObject;
            var crow = OK.Row(o, "Confirm", 1f); _confirm = crow.gameObject;
            _confirmAsk = OK.Label(crow, "", 1.4f, OrigColors.Text);
            _yes = Btn(crow, "", () => Ctx.QuitRun?.Invoke(), false);
            _no = Btn(crow, "", () => { _confirm.SetActive(false); _actions.SetActive(true); }, true);
            _confirm.SetActive(false);
            BuildMuschel(o);
        }

        /// <summary>Neural vampires / partner switches; play recording only in builds with the ML define (Settings.MLAvailable).</summary>
        void BuildAi(RectTransform o)
        {
            var box = OK.Col(o, "Ai", 0.4f, TextAnchor.UpperCenter, false); _aiRow = box.gameObject;
            _aiVamp = OK.Check(box, "", Settings.AiVampires, v => Settings.AiVampires = v);
            _aiPartner = OK.Check(box, "", Settings.AiPartner, v => Settings.AiPartner = v);
            _record = OK.Check(box, "", Settings.RecordPlay, v => { Settings.RecordPlay = v; Refresh(); });
            var prow = OK.Row(box, "Profile", 1f); _profileRow = prow.gameObject;
            _profileL = OK.Label(prow, "", 1.5f, OrigColors.Text);
            _profiles = new OrigButton[Ctx.Config.Tuning.playProfiles.Length];
            for (int i = 0; i < _profiles.Length; i++)
            {
                string person = Ctx.Config.Tuning.playProfiles[i], id = Settings.ProfileId(person);
                _profiles[i] = Btn(prow, person, () => { Settings.PlayProfile = id; Refresh(); }, true, 1.3f);
            }
            _aiNote = OK.Label(box, "", 1.3f, OrigColors.Text);
        }

        void BuildItemsPanel(RectTransform parent)
        {
            var b = OK.MakeBox(parent, "PauseItems", OrigColors.BoxBg, OrigColors.Edge, 0.15f, true);
            OK.Ignore(b.Rt); OK.Place(b.Rt, new Vector2(0, 1), new Vector2(0, 1), 2f, -2f, 22f, 0);
            OK.V(b.Rt, 0.8f, TextAnchor.UpperLeft, true, 1.15f, 1.15f, 1.15f, 1.15f);
            var f = b.Rt.gameObject.AddComponent<ContentSizeFitter>(); f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _itemsHead = OK.Label(b.Rt, "", 1.6f, Color.white, true, TextAlignmentOptions.Left);
            _itemList = OK.Col(b.Rt, "List", 0.6f, TextAnchor.UpperLeft, false);
            _itemsPanel = b.Rt.gameObject;
        }

        void BuildStatsPanel(RectTransform parent)
        {
            var b = OK.MakeBox(parent, "PauseStats", OrigColors.BoxBg, OrigColors.Edge, 0.15f, true);
            OK.Ignore(b.Rt); OK.Place(b.Rt, new Vector2(1, 1), new Vector2(1, 1), -2f, -2f, 20f, 0);
            OK.V(b.Rt, 0.6f, TextAnchor.UpperLeft, true, 1.15f, 1.15f, 1.15f, 1.15f);
            var f = b.Rt.gameObject.AddComponent<ContentSizeFitter>(); f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _statsHead = OK.Label(b.Rt, "", 1.6f, Color.white, true, TextAlignmentOptions.Left);
            // scroll area: height follows the list up to 100% - 10cqw (minus the panel chrome)
            var sv = OK.Rect(b.Rt, "Scroll"); var sr = sv.gameObject.AddComponent<ScrollRect>();
            var view = OK.Rect(sv, "Viewport"); OK.Fill(view); view.gameObject.AddComponent<RectMask2D>();
            var content = OK.Rect(view, "Content"); content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            OK.V(content, 0, TextAnchor.UpperLeft, true);
            var cf = content.gameObject.AddComponent<ContentSizeFitter>(); cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = view; sr.content = content; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
            var ah = sv.gameObject.AddComponent<AutoHeightScroll>(); ah.Content = content; ah.MaxHeight = Cqw.DesignHeight - Cqw.U(10f) - Cqw.U(5.4f); ah.PrefWidth = Cqw.U(17.4f);
            _statList = content; _statsPanel = b.Rt.gameObject;
        }

        TextMeshProUGUI VolRow(Transform parent, out OrigRange range, out TextMeshProUGUI outLabel, System.Action<int> changed)
        {
            var row = OK.Row(parent, "VolRow", 1.2f, TextAnchor.MiddleCenter, false);
            var l = OK.Label(row, "", 1.7f, OrigColors.Text, false, TextAlignmentOptions.Right); OK.Le(l, 9f, -1, 0, 0);
            range = OK.Range(row, 26f, 100, changed);
            outLabel = OK.Label(row, "", 1.7f, OrigColors.Text, false, TextAlignmentOptions.Left); OK.Le(outLabel, 7f, -1, 0, 0);
            return l;
        }

        void BuildMuschel(RectTransform parent)
        {
            var m = OK.Rect(parent, "Muschel"); OK.Ignore(m); OK.Place(m, new Vector2(1, 0), new Vector2(1, 0), -2f, 2f, 0, 0);
            OK.V(m, 0.5f, TextAnchor.LowerRight, false);
            var f = m.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var prow = OK.Row(m, "Pass", 0.6f); _muschelPass = prow.gameObject;
            _muschelInput = OK.Input(prow, 14f, 1.4f, true);
            _muschelInput.onSubmit.AddListener(_ => MuschelOk());
            _muschelOk = Btn(prow, "OK", MuschelOk, false);
            _muschelMsg = OK.Label(prow, "", 1.3f, OrigColors.RedLight);
            _muschelPass.SetActive(false);
            _muschel = Btn(m, "", () => { if (Settings.Muschel) { Settings.Muschel = false; } else _muschelPass.SetActive(!_muschelPass.activeSelf); Refresh(); }, true, 1.4f);
        }

        /// <summary>Parity/tour hook: shows the "Run abbrechen?" confirmation row.</summary>
        public void TourShowConfirm() { _confirm.SetActive(true); _actions.SetActive(false); }
        /// <summary>Parity/tour hook: shows the Frau-Muschel password field (as after a click on her button).</summary>
        public void TourShowMuschelPassword() { _muschelPass.SetActive(true); }

        void OnTestClicked()
        {
            if (Settings.TestMode) { Settings.TestMode = false; _testPass.SetActive(false); Refresh(); }
            else { _testPass.SetActive(!_testPass.activeSelf); _passMsg.text = ""; }
        }

        void CheckPassword()
        {
            string password = Ctx.Config.Tuning.testPassword;
            if (password.Length > 0 && _pass.text == password) { Settings.TestMode = true; _testPass.SetActive(false); _pass.text = ""; _passMsg.text = ""; Refresh(); }
            else _passMsg.text = Loc.T("set.pass.wrong");
        }

        void MuschelOk()
        {
            string password = Ctx.Config.Tuning.muschelPassword;
            if (password.Length > 0 && _muschelInput.text.Trim().ToLowerInvariant() == password) { Settings.Muschel = true; _muschelInput.text = ""; _muschelPass.SetActive(false); _muschelMsg.text = ""; Refresh(); }
            else _muschelMsg.text = Loc.T("set.muschel.wrong");
        }

        void Jump()
        {
            if (!int.TryParse(_wave.text, out int w)) w = 1;
            w = Mathf.Clamp(w, 1, 999);
            Ctx.Arena.Get<AfterHour.Items.RunFlow>()?.RestartAtWave(w);
        }

        protected override void OnHidden() { _confirm.SetActive(false); _actions.SetActive(true); _itemSig = _statSig = ""; _testPass.SetActive(false); _muschelPass.SetActive(false); }

        public override void Refresh()
        {
            bool only = SettingsOnly; var run = Ctx.Run;
            OK.SetActive(_itemsPanel, !only); OK.SetActive(_statsPanel, !only);
            OK.SetText(_title, Loc.T("set.title"));
            OK.SetText(_musicL, Loc.T("set.music")); OK.SetText(_sfxL, Loc.T("set.sfx"));
            _music.SetValue(Mathf.RoundToInt(Settings.MusicVolume * 100f), false); _sfx.SetValue(Mathf.RoundToInt(Settings.SfxVolume * 100f), false);
            OK.SetText(_musicOut, _music.Value + " %"); OK.SetText(_sfxOut, _sfx.Value + " %");
            _songsPanel.Refresh();
            OK.SetText(_shake.Label, Loc.T("set.shake")); _shake.Set(Settings.ScreenShake, false);
            OK.SetText(_lights.Label, Loc.T("set.lights")); _lights.Set(Settings.Lights, false);
            OK.SetText(_solo.Label, Loc.T("set.solo")); _solo.Set(Settings.PlaySolo, false);
            OK.SetText(_aiVamp.Label, Loc.T("set.ai.vampires")); _aiVamp.Set(Settings.AiVampires, false);
            OK.SetText(_aiPartner.Label, Loc.T("set.ai.partner")); _aiPartner.Set(Settings.AiPartner, false);
            OK.SetText(_record.Label, Loc.T("set.record")); _record.Set(Settings.RecordPlay, false);
            OK.SetActive(_record.gameObject, Settings.MLAvailable);
            OK.SetActive(_profileRow, Settings.MLAvailable && Settings.RecordPlay);
            OK.SetText(_profileL, Loc.T("set.profile") + ":");
            var people = Ctx.Config.Tuning.playProfiles; string chosen = Settings.PlayProfileIn(people);
            for (int i = 0; i < _profiles.Length; i++) _profiles[i].On = chosen == Settings.ProfileId(people[i]);
            OK.SetText(_aiNote, Loc.T("set.ai.note"));
            OK.SetText(_langL, Loc.T("set.language") + ":"); _de.On = Settings.Language == "de"; _en.On = Settings.Language == "en";
            OK.SetText(_test.Label, Loc.T(Settings.TestMode ? "set.test.off" : "set.test"));
            OK.SetText(_passL, Loc.T("set.pass")); OK.SetText((TextMeshProUGUI)_muschelInput.placeholder, Loc.T("set.pass"));
            OK.SetActive(_testJump, Settings.TestMode && !only);
            OK.SetText(_jumpL, Loc.T("set.jump")); OK.SetText(_jump.Label, Loc.T("set.jump.go")); OK.SetText(_testShop.Label, Loc.T("set.testshop"));
            OK.SetText(_resume.Label, Loc.T(only ? "ui.back" : "pause.resume"));
            OK.SetText(_abort.Label, Loc.T("pause.abort")); OK.SetActive(_abortBtn, !only);
            OK.SetText(_confirmAsk, Loc.T("pause.abort.ask")); OK.SetText(_yes.Label, Loc.T("pause.abort.yes")); OK.SetText(_no.Label, Loc.T("pause.abort.no"));
            OK.SetText(_muschel.Label, Loc.T(Settings.Muschel ? "set.muschel.off" : "set.muschel")); _muschel.SetOn(OrigColors.Muschel); _muschel.On = Settings.Muschel;
            if (only) return;
            OK.SetText(_itemsHead, Loc.T("pause.items")); OK.SetText(_statsHead, Loc.T("pause.stats"));
            RefreshItems(run); RefreshStats(run);
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)_statsPanel.transform); LayoutRebuilder.MarkLayoutForRebuild((RectTransform)_itemsPanel.transform);
        }

        // ---------------------------------------------------------------- items grid
        void RefreshItems(RunState run)
        {
            var sb = new System.Text.StringBuilder(Settings.Language);
            foreach (var p in run.Picks) sb.Append(p.id).Append(p.tier).Append(';');
            foreach (var id in run.Owned) sb.Append(id).Append(',');
            if (sb.ToString() == _itemSig) return;
            _itemSig = sb.ToString();
            for (int i = _itemList.childCount - 1; i >= 0; i--) Object.Destroy(_itemList.GetChild(i).gameObject);
            var eco = Ctx.Config.Economy;
            var tiles = new List<System.Action<Transform>>();
            // level-upgrades summed per id (dashed tiles), colour of the highest tier
            var sums = new Dictionary<string, (float v, int n, int tier)>(); var upOrder = new List<string>();
            foreach (var p in run.Picks)
            {
                var up = eco.Upgrade(p.id); if (up == null) continue;
                if (!sums.TryGetValue(p.id, out var s)) { s = (0, 0, 0); upOrder.Add(p.id); }
                sums[p.id] = (s.v + EconomyConfig.UpgradeValue(up, p.tier), s.n + 1, Mathf.Max(s.tier, p.tier));
            }
            int count = 0;
            foreach (var id in upOrder)
            {
                var s = sums[id]; var up = eco.Upgrade(id); string st = up.stat;
                tiles.Add(t => Tile(t, OrigIcons.ForUpgrade(id), s.n, OrigColors.RarityColor(s.tier), Loc.T("stat." + st), Loc.T("set.levelupgrade"), OrigColors.Green, OrigFmt.Val(st, s.v), null, true));
                count++;
            }
            var counts = new Dictionary<string, int>();
            foreach (var id in run.Owned) counts[id] = counts.TryGetValue(id, out var c) ? c + 1 : 1;
            var owned = new List<ItemDef>();
            foreach (var kv in counts) { var it = eco.Item(kv.Key); if (it != null) owned.Add(it); }
            owned.Sort((a, b) => b.rarity.CompareTo(a.rarity));
            foreach (var it in owned)
            {
                var i2 = it; int n = counts[it.id];
                tiles.Add(t => Tile(t, OrigIcons.ForItem(i2.id), n, OrigColors.RarityColor(i2.rarity), Ctx.ItemName(i2.id) + (n > 1 ? " ×" + n : ""), Loc.T("rarity." + i2.rarity), OrigColors.RarityColor(i2.rarity), Ctx.ItemDesc(i2.id), i2, false));
            }
            if (tiles.Count == 0) { OK.Label(_itemList, Loc.T("pause.empty"), 1.2f, OrigColors.Muted, false, TextAlignmentOptions.Left); return; }
            RectTransform row = null;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (i % 5 == 0) row = OK.Row(_itemList, "Row", 0.6f, TextAnchor.UpperLeft, true);
                tiles[i](row);
            }
        }

        void Tile(Transform parent, string icon, int n, Color border, string name, string rarity, Color rarityColor, string desc, ItemDef it, bool dashed)
        {
            var b = OK.MakeBox(parent, "Tile", OrigColors.Page, border, 0.2f, true);
            b.SetDashed(dashed);
            OK.Le(b.Rt, 3.46f, 3.46f, 0, 0);
            var ic = OK.Rect(b.Rt, "Icon"); ic.anchorMin = new Vector2(0.1f, 0.1f); ic.anchorMax = new Vector2(0.9f, 0.9f); ic.offsetMin = ic.offsetMax = Vector2.zero;
            var img = ic.gameObject.AddComponent<Image>(); img.sprite = OrigIcons.Sprite(icon); img.preserveAspect = true; img.raycastTarget = false;
            if (n > 1)
            {
                var c = OK.Label(b.Rt, "×" + n, 1f, Color.white, false, TextAlignmentOptions.BottomRight, TextShadow.Hud); OK.Fill(c.rectTransform); c.rectTransform.offsetMax = new Vector2(-Cqw.U(0.1f), 0); OK.Ignore(c);
            }
            // tooltip (.tip: 22cqw wide at left:110%, top:0)
            var tip = OK.MakeBox(b.Rt, "Tip", OrigColors.Panel, border, 0.2f);
            OK.Ignore(tip.Rt);
            tip.Rt.anchorMin = tip.Rt.anchorMax = new Vector2(0, 1); tip.Rt.pivot = new Vector2(0, 1);
            tip.Rt.anchoredPosition = new Vector2(Cqw.U(3.46f * 1.1f), 0); tip.Rt.sizeDelta = new Vector2(Cqw.U(22f), 0);
            OK.V(tip.Rt, 0, TextAnchor.UpperLeft, true, 0.2f + 0.9f, 0.2f + 0.9f, 0.2f + 0.7f, 0.2f + 0.7f);
            var fit = tip.Rt.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            OK.Para(tip.Rt, name, 1.4f, Color.white, 0f, true, TextAlignmentOptions.Left);
            OK.Label(tip.Rt, rarity.ToUpperInvariant(), 1f, rarityColor, false, TextAlignmentOptions.Left, TextShadow.None, false, 0.1f);
            if (!string.IsNullOrEmpty(desc)) { var d = OK.Para(tip.Rt, "<line-height=116%>" + desc, 1.2f, OrigColors.Dim, 0f, false, TextAlignmentOptions.Left); }
            if (it != null) { string sl = OrigFmt.StatLines(it); if (sl.Length > 0) OK.Para(tip.Rt, sl, 1.15f, Color.white, 0f, false, TextAlignmentOptions.Left); }
            var cv = tip.Rt.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 20;
            tip.Rt.gameObject.SetActive(false);
            b.Rt.gameObject.AddComponent<HoverShow>().Target = tip.Rt.gameObject;
        }

        // ---------------------------------------------------------------- stats sheet
        static string R1(float x) => (Mathf.Floor(x * 10f + 0.5f) / 10f).ToString("0.#", Settings.Language == "de" ? CultureInfo.GetCultureInfo("de-DE") : CultureInfo.InvariantCulture);
        static string Pct(float x) => Mathf.RoundToInt(x * 100f) + " %";

        void RefreshStats(RunState run)
        {
            var st = run.Stats; var cfg = Ctx.Config; var eco = cfg.Economy; var t = cfg.Tuning;
            if (st == null || st.Raw == null) return;
            bool pistol = !(Ctx.Player != null && Ctx.Player.UsingKatana);
            var sb = new System.Text.StringBuilder(Settings.Language).Append(pistol);
            foreach (var r in st.Raw) sb.Append(r).Append(';');
            if (sb.ToString() == _statSig) return;
            _statSig = sb.ToString();
            for (int i = _statList.childCount - 1; i >= 0; i--) Object.Destroy(_statList.GetChild(i).gameObject);
            string[] main = { "maxHp", "regen", "lifesteal", "dmgPct", "meleeDmg", "rangedDmg", "atkSpeed", "crit", "range", "armor", "speed", "luck", "interest" };
            float Raw(string k) => st.RawOf(eco, k);
            string Actual(string k)
            {
                switch (k)
                {
                    case "maxHp": return st.maxHp.ToString();
                    case "regen": return Mathf.RoundToInt(st.regen) + " " + Loc.T("stat.perwave");
                    case "lifesteal": return Pct(st.lifesteal);
                    case "dmgPct": return Pct(st.dmgMul);
                    case "meleeDmg": return (t.katanaDamage + st.katanaDmg).ToString("0.#", CultureInfo.InvariantCulture);
                    case "rangedDmg": return (t.pistolDamage + st.pistolDmg).ToString("0.#", CultureInfo.InvariantCulture);
                    case "atkSpeed": return pistol ? R1(st.fireRate / t.pistolCooldown) + " " + Loc.T("stat.shots") : R1(st.katanaRate / t.katanaCooldown) + " " + Loc.T("stat.slashes");
                    case "crit": return Pct(st.crit);
                    case "range": return pistol ? Mathf.RoundToInt(t.pistolRange * st.pistolRange).ToString() : Mathf.RoundToInt(t.katanaRadius * st.katanaRange).ToString();
                    case "armor": return R1(st.armor);
                    case "speed": return Pct(st.speed);
                    case "luck": return R1(Raw("luck"));
                    case "interest": return Pct(st.interest);
                }
                return "";
            }
            string Tip(string k)
            {
                float f = StatsCalculator.ArmorFactor(Raw("armor"));
                switch (k)
                {
                    case "regen": return Raw("regen") > 0 ? Loc.T("tip.regen", Mathf.RoundToInt(Raw("regen"))) : Loc.T("tip.regen.none");
                    case "armor": return f <= 1 ? Loc.T("tip.armor.less", Mathf.RoundToInt((1 - f) * 100)) : Loc.T("tip.armor.more", Mathf.RoundToInt((f - 1) * 100));
                    default: return Loc.T("tip." + k);
                }
            }
            foreach (var k in main) Row(k, Actual(k), Raw(k), Tip(k), k == "maxHp");
            var extras = new List<string>();
            foreach (var k in eco.statKeys) if (System.Array.IndexOf(main, k) < 0 && Mathf.Abs(Raw(k)) > 0.001f) extras.Add(k);
            if (extras.Count > 0)
            {
                var sep = OK.Label(_statList, Loc.T("pause.more").ToUpperInvariant(), 1f, OrigColors.Muted, false, TextAlignmentOptions.Left, TextShadow.None, false, 0.1f);
                var wrap = sep.gameObject.AddComponent<LayoutElement>(); wrap.minHeight = Cqw.U(1.6f);
                foreach (var k in extras) Row(k, (Raw(k) > 0 ? "+" : "") + R1(Raw(k)).Replace(',', '.') + OrigFmt.Unit(k), Raw(k), null, false);
            }
        }

        void Row(string key, string value, float raw, string tip, bool plain)
        {
            var li = OK.Rect(_statList, "Li");
            float bwl = Cqw.Bw(0.1f);
            OK.H(li, 1f, TextAnchor.UpperLeft, false, 0, 0, 0, bwl);
            var hit = li.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0); hit.raycastTarget = true;
            var under = OK.Panel(li, "Border", OrigColors.Track); OK.Ignore(under.rectTransform);
            under.rectTransform.anchorMin = Vector2.zero; under.rectTransform.anchorMax = new Vector2(1, 0);
            under.rectTransform.pivot = new Vector2(0.5f, 0); under.rectTransform.offsetMin = under.rectTransform.offsetMax = Vector2.zero;
            under.rectTransform.sizeDelta = new Vector2(0, Cqw.U(bwl));
            var name = OK.Label(li, Loc.T("stat." + key), 1.25f, OrigColors.Text, false, TextAlignmentOptions.TopLeft);
            name.margin = Vector4.zero;
            bool up = !plain && ((raw > 0 && !OrigFmt.Low(key)) || (raw < 0 && OrigFmt.Low(key)));
            bool down = !plain && !up && raw != 0;
            var val = OK.Para(li, value, 1.25f, up ? OrigColors.Green : down ? OrigColors.Bad : OrigColors.Text, 0f, false, TextAlignmentOptions.TopRight);
            var tb = val.GetComponent<TextBox>(); tb.Fill = false; tb.MaxWidth = Mathf.Max(Cqw.U(4f), Cqw.U(17.4f) - name.GetPreferredValues(name.text).x - Cqw.U(1f));
            OK.Le(name, -1, -1, 1, 0); OK.Le(li, -1, -1, 1, 0, 1.6f * 1.25f + bwl);   // line-height 1.6 x 1.25cqw + the 1 px bottom border
            if (!string.IsNullOrEmpty(tip)) { var ts = li.gameObject.AddComponent<TipSource>(); ts.Tip = Ctx.Tip; string tt = tip; ts.Text = () => tt; }
        }
    }

    /// <summary>Test shop (#ov-testshop, only in test mode): level upgrades per rarity and all items, everything free.</summary>
    public sealed class TestShopScreen : UiScreen
    {
        public System.Action Back;
        RectTransform _ups, _items; TextMeshProUGUI _h1, _sub, _h2a, _h2b; OrigButton _all, _back; string _sig = "";

        protected override void Build(Transform gameRoot)
        {
            var o = Overlay(gameRoot, "TestShop", 0.8f, TextAnchor.UpperCenter, 2f);
            _h1 = OK.Label(o, "", 2.6f, OrigColors.RedLight, true);
            _sub = OK.Label(o, "", 1.2f, OrigColors.Muted);
            var sv = OK.Rect(o, "Scroll"); var sr = sv.gameObject.AddComponent<ScrollRect>(); OK.Le(sv, 92.6f, 42f, 0, 0);
            var view = OK.Rect(sv, "Viewport"); OK.Fill(view); view.gameObject.AddComponent<RectMask2D>();
            var content = OK.Rect(view, "Content"); content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            OK.V(content, 0.5f, TextAnchor.UpperLeft, true, 0.3f, 1.1f, 0.3f + 0.6f, 0.3f);   // + h2 margin-top 0.6cqw
            var cf = content.gameObject.AddComponent<ContentSizeFitter>(); cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = view; sr.content = content; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
            _h2a = OK.Label(content, "", 1.5f, Color.white, true, TextAlignmentOptions.Left);
            _ups = OK.Col(content, "Ups", 0.7f, TextAnchor.UpperLeft, false);
            _h2b = OK.Label(content, "", 1.5f, Color.white, true, TextAlignmentOptions.Left);
            _items = OK.Col(content, "Items", 0.7f, TextAnchor.UpperLeft, false);
            var row = OK.Row(o, "Row", 1f);
            _all = Btn(row, "", RemoveAll, true, 1.5f, false);
            _back = Btn(row, "", () => Back?.Invoke(), false, 1.5f, false);
        }

        protected override void OnHidden() { _sig = ""; }

        void RemoveAll() => Edit(run => { run.Picks.Clear(); run.Owned.Clear(); });

        /// <summary>Changes the build through the run flow, which also adjusts the hero's HP, then redraws the cards.</summary>
        void Edit(System.Action<RunState> change) { Ctx.Arena.Get<AfterHour.Items.RunFlow>()?.EditBuild(change); _sig = ""; Refresh(); }

        public override void Refresh()
        {
            var run = Ctx.Run; var eco = Ctx.Config.Economy;
            OK.SetText(_h1, Loc.T("testshop.title")); OK.SetText(_sub, Loc.T("testshop.sub"));
            OK.SetText(_h2a, Loc.T("testshop.ups")); OK.SetText(_h2b, Loc.T("testshop.items"));
            OK.SetText(_all.Label, Loc.T("testshop.all")); OK.SetText(_back.Label, Loc.T("ui.back"));
            var sb = new System.Text.StringBuilder(Settings.Language);
            foreach (var p in run.Picks) sb.Append(p.id).Append(p.tier).Append(';');
            foreach (var id in run.Owned) sb.Append(id).Append(',');
            if (sb.ToString() == _sig) return;
            _sig = sb.ToString();
            for (int i = _ups.childCount - 1; i >= 0; i--) Object.Destroy(_ups.GetChild(i).gameObject);
            for (int i = _items.childCount - 1; i >= 0; i--) Object.Destroy(_items.GetChild(i).gameObject);
            const float W = 92f;
            RectTransform row = null; int n = 0;
            foreach (var up in eco.upgrades)
            {
                if (n++ % 5 == 0) row = OK.Row(_ups, "Row", 0.7f, TextAnchor.UpperLeft, true);
                var u = up; bool mine = run.Picks.Exists(p => p.id == u.id);
                var c = OK.MakeBox(row, "UCard", mine ? OrigColors.Hex("1d2620") : OrigColors.Panel, mine ? OrigColors.Green : OrigColors.Edge, 0.2f);
                c.SetDashed(true); float bwu = Cqw.Bw(0.2f);
                OK.V(c.Rt, 0.3f, TextAnchor.UpperLeft, true, bwu + 0.6f, bwu + 0.6f, bwu + 0.5f, bwu + 0.5f); OK.Le(c.Rt, (W - 4 * 0.7f) / 5f, -1, 0, 0);
                if (!mine) c.Rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.65f;
                var head = OK.Row(c.Rt, "Head", 0.5f, TextAnchor.MiddleLeft, false);
                OK.Icon(head, OrigIcons.ForUpgrade(u.id), 2.6f);
                OK.Label(head, Loc.T("stat." + u.stat), 1.15f, Color.white, true);
                var btns = OK.Row(c.Rt, "Btns", 0.3f, TextAnchor.MiddleCenter, true);
                var minus = UB(btns, "−", OrigColors.Hex("a3a3ab"), () => Edit(r => { int i = r.Picks.FindLastIndex(p => p.id == u.id); if (i >= 0) r.Picks.RemoveAt(i); }));
                if (!mine) minus.Interactable = false;
                if (!mine) minus.GetComponent<CanvasGroup>().alpha = 0.3f;
                for (int tier = 0; tier < 5; tier++)
                {
                    int tr = tier;
                    UB(btns, "+" + OrigFmt.Num(EconomyConfig.UpgradeValue(u, tier)), OrigColors.RarityColor(tier), () => Edit(r => r.Picks.Add(new UpgradePick(u.id, tr))));
                }
            }
            var list = new List<ItemDef>(System.Linq.Enumerable.OrderBy(eco.items, it0 => it0.rarity));   // stable like Array.sort in the original
            n = 0;
            foreach (var it in list)
            {
                if (n++ % 7 == 0) row = OK.Row(_items, "Row", 0.7f, TextAnchor.UpperLeft, true);
                var i2 = it; bool on = run.Owned.Contains(it.id); var rc = OrigColors.RarityColor(it.rarity);
                var c = OK.MakeBox(row, "TCard", on ? OrigColors.Hex("26222e") : OrigColors.Panel, rc, 0.25f, true);
                float bwt = Cqw.Bw(0.25f);
                OK.V(c.Rt, 0.2f, TextAnchor.UpperCenter, true, bwt + 0.6f, bwt + 0.6f, bwt + 0.6f, bwt + 0.6f); OK.Le(c.Rt, (W - 6 * 0.7f) / 7f, -1, 0, 0);
                if (!on) c.Rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
                OK.Icon(c.Rt, OrigIcons.ForItem(it.id), 3.6f);
                OK.Label(c.Rt, Ctx.ItemName(it.id), 1.15f, rc, true);
                string d = Ctx.ItemDesc(it.id);
                if (d.Length > 0) { var t = OK.Para(c.Rt, "<line-height=112%>" + d, 0.95f, OrigColors.Dim, 0f); }
                var sl = OrigFmt.StatLines(it); if (sl.Length > 0) OK.Para(c.Rt, sl, 0.95f, Color.white, 0f);
                if (on) OK.Label(c.Rt, Loc.T("shop.sold").ToUpperInvariant(), 0.9f, OrigColors.Green, false, TextAlignmentOptions.Center, TextShadow.None, false, 0.1f);
                c.Rt.gameObject.AddComponent<CardClick>().Click = () => Edit(r => { if (r.Owned.RemoveAll(x => x == i2.id) == 0) r.Owned.Add(i2.id); });
            }
        }

        OrigButton UB(Transform parent, string text, Color c, System.Action click)
        {
            var b = OK.Button(parent, text, click, true, 1f, "Ub", 0.2f, 0f, false, 0.15f);
            b.NormalBorder = c; b.Label.color = c; b.Apply();
            OK.Le(b, -1, -1, 1, 0); b.gameObject.AddComponent<CanvasGroup>();
            return b;
        }
    }
}

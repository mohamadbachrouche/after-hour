using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// In-run HUD in the chunky mobile-game style: heart + HP bar, level badge + XP bar, weapon chip,
    /// partner portrait with order chips, wave badge / timer / token counter, Space + Q ability buttons with
    /// radial cooldown, boss bar with name plate, slam-in banner and toast. Reads the arena null-safely and
    /// listens to events for banners/toasts; values are polled ~10x/s; nothing here changes the simulation.
    /// </summary>
    public sealed class HudScreen : UiScreen
    {
        /// <summary>Round ability button: icon, dark radial overlay for "not available yet", key chip, caption.</summary>
        sealed class Slot
        {
            public GameObject Go; public Image Icon, Overlay, Glow; public TextMeshProUGUI Center, Key, Caption;
        }

        Image _hpFill, _xpFill, _bossFill, _partnerFill, _weaponIcon, _marksIcon;
        TextMeshProUGUI _hpLabel, _weapon, _levelNum, _pending, _partnerLabel, _bossLabel, _bossName;
        TextMeshProUGUI _wave, _timer, _marks, _music, _banner, _toast, _help;
        readonly TextMeshProUGUI[] _orderLabel = new TextMeshProUGUI[3];
        readonly Image[] _orderChip = new Image[3];
        Slot _space, _q;
        GameObject _bossGo, _partnerGo, _bannerGo, _toastGo, _helpGo;
        Image _bannerRibbon;
        BannerSlam _slam; PopIn _toastPop;
        NumberPop _marksPop, _levelPop, _hpPop;
        float _bannerUntil, _toastUntil, _playTime;
        string _bannerKey, _toastKey; object[] _bannerArgs;
        int _lastMarks = -1, _lastLevel = -1, _lastHp = -1;
        bool _bannerShown, _toastShown, _ultReady, _wave1;
        TextMeshProUGUI _ultHint, _pausedLabel; GameObject _ultHintGo, _pausedGo; float _ultHintShown;

        protected override void Build(Transform canvas)
        {
            var root = UiKit.Rect(canvas, "Hud"); UiKit.Stretch(root); Root = root.gameObject;
            BuildTopLeft(root);
            BuildTopRight(root);
            BuildBoss(root);
            BuildAbilities(root);
            BuildBannerAndToast(root);
            var hc = UiKit.Sprite(root, "Help", UiSprites.Pill, new Color(0.17f, 0.12f, 0.36f, 0.9f));
            UiKit.Place(hc.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(1600, 48)); _helpGo = hc.gameObject;
            _help = UiKit.Label(hc.transform, "", UiTheme.SizeSmall, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(_help.rectTransform);
            _help.rectTransform.offsetMin = new Vector2(20, 5); _help.textWrappingMode = TextWrappingModes.NoWrap; _help.enableAutoSizing = true; _help.fontSizeMax = UiTheme.SizeSmall; _help.fontSizeMin = 12;
            var uh = UiKit.Sprite(root, "UltHint", UiSprites.Pill, new Color(1f, 0.4f, 0.55f, 0.95f));
            UiKit.Place(uh.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 260), new Vector2(520, 56)); _ultHintGo = uh.gameObject;
            _ultHint = UiKit.Label(uh.transform, "", 28, Color.white, TextAlignmentOptions.Center); UiKit.Stretch(_ultHint.rectTransform); _ultHint.rectTransform.offsetMin = new Vector2(12, 4);
            _ultHint.textWrappingMode = TextWrappingModes.NoWrap; _ultHint.enableAutoSizing = true; _ultHint.fontSizeMax = 28; _ultHint.fontSizeMin = 14;
            uh.gameObject.AddComponent<PopIn>(); _ultHintGo.SetActive(false);
            var pc = UiKit.Sprite(root, "Paused", UiSprites.Button, new Color(0.62f, 0.3f, 1f));
            UiKit.Place(pc.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(360, 84)); _pausedGo = pc.gameObject;
            _pausedLabel = UiKit.Label(pc.transform, "", 44, Color.white, TextAlignmentOptions.Center); UiKit.Stretch(_pausedLabel.rectTransform); _pausedLabel.rectTransform.offsetMin = new Vector2(8, 14);
            _pausedGo.SetActive(false);
        }

        void BuildTopLeft(RectTransform root)
        {
            var left = UiKit.VBox(root, "Left", 8f, TextAnchor.UpperLeft);
            UiKit.Place(left, new Vector2(0, 1), new Vector2(UiTheme.Margin, -UiTheme.Margin), new Vector2(560, 400));
            // HP row: heart medallion overlapping a fat bar with the numbers inside
            var hpRow = UiKit.Rect(left, "HpRow"); UiKit.FixedSize(hpRow, 540, 64);
            _hpFill = UiKit.Bar(hpRow, "HpBar", UiTheme.Hp, 440, 42);
            var hpBack = _hpFill.transform.parent.parent as RectTransform;
            UiKit.Place(hpBack, new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(440, 42));
            _hpLabel = UiKit.Label(hpBack, "", 26, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(_hpLabel.rectTransform);
            _hpLabel.rectTransform.offsetMin = new Vector2(46, 2); _hpLabel.rectTransform.offsetMax = new Vector2(-8, 0); _hpLabel.textWrappingMode = TextWrappingModes.NoWrap;
            var heart = UiKit.Sprite(hpRow, "Heart", UiSprites.Icon("heart"), Color.white); heart.preserveAspect = true;
            UiKit.Place(heart.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 2), new Vector2(76, 76));
            _hpPop = heart.gameObject.AddComponent<NumberPop>();
            // level row
            var lvRow = UiKit.Rect(left, "LevelRow"); UiKit.FixedSize(lvRow, 540, 56);
            _xpFill = UiKit.Bar(lvRow, "XpBar", UiTheme.Xp, 410, 26);
            UiKit.Place(_xpFill.transform.parent.parent as RectTransform, new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(410, 26));
            var lvl = UiKit.BadgeCircle(lvRow, "LevelBadge", new Color(0.35f, 0.9f, 0.5f), 60, out _levelNum, 32);
            UiKit.Place(lvl.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(60, 60));
            var le = lvl.GetComponent<LayoutElement>(); if (le != null) Object.Destroy(le);
            _levelPop = lvl.gameObject.AddComponent<NumberPop>();
            _pending = UiKit.Label(lvRow, "", 26, UiTheme.Gold, TextAlignmentOptions.Left);
            UiKit.Place(_pending.rectTransform, new Vector2(0, 0.5f), new Vector2(472, 2), new Vector2(120, 40)); _pending.textWrappingMode = TextWrappingModes.NoWrap;
            _pending.gameObject.AddComponent<Pulse>().ScaleAmp = 0.1f;
            // weapon chip
            var wchip = UiKit.Chip(left, "Weapon", UiTheme.Panel, 330, 50, "pistol", out _weapon, 24, TextAlignmentOptions.Left);
            _weaponIcon = wchip.transform.Find("Icon").GetComponent<Image>();
            // partner block
            var pr = UiKit.Rect(left, "Partner"); UiKit.FixedSize(pr, 540, 110); _partnerGo = pr.gameObject;
            var portrait = UiKit.BadgeCircle(pr, "Portrait", new Color(0.4f, 0.75f, 1f), 76, out var pl, 30);
            pl.gameObject.SetActive(false);
            UiKit.Place(portrait.rectTransform, new Vector2(0, 1), new Vector2(0, -2), new Vector2(76, 76));
            var pic = UiKit.Sprite(portrait.transform, "Icon", UiSprites.Icon("shield"), Color.white); pic.preserveAspect = true; UiKit.Stretch(pic.rectTransform, 12);
            _partnerFill = UiKit.Bar(pr, "PartnerBar", new Color(0.4f, 0.78f, 1f), 300, 28);
            var pback = _partnerFill.transform.parent.parent as RectTransform;
            UiKit.Place(pback, new Vector2(0, 1), new Vector2(86, -8), new Vector2(300, 28));
            _partnerLabel = UiKit.Label(pback, "", 20, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(_partnerLabel.rectTransform); _partnerLabel.rectTransform.offsetMin = new Vector2(0, 2);
            _partnerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            string[] keys = { "F", "G", "H" };
            for (int i = 0; i < 3; i++)
            {
                var chip = UiKit.Sprite(pr, "Order" + keys[i], UiSprites.Chip, UiTheme.PanelDark);
                UiKit.Place(chip.rectTransform, new Vector2(0, 1), new Vector2(86 + i * 70, -46), new Vector2(62, 40));
                var lab = UiKit.Label(chip.transform, keys[i], 26, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(lab.rectTransform); lab.rectTransform.offsetMin = new Vector2(0, 3);
                _orderChip[i] = chip; _orderLabel[i] = lab;
            }
        }

        void BuildTopRight(RectTransform root)
        {
            var right = UiKit.VBox(root, "Right", 8f, TextAnchor.UpperRight);
            UiKit.Place(right, new Vector2(1, 1), new Vector2(-UiTheme.Margin, -UiTheme.Margin), new Vector2(420, 330));
            UiKit.Chip(right, "WaveBadge", new Color(0.62f, 0.35f, 1f), 400, 60, "flame", out _wave, 32);
            _timer = UiKit.Label(right, "", 78, Color.white, TextAlignmentOptions.Right); UiKit.FixedSize(_timer.rectTransform, 400, 92);
            _timer.textWrappingMode = TextWrappingModes.NoWrap; _timer.enableAutoSizing = true; _timer.fontSizeMax = 78; _timer.fontSizeMin = 36;
            var mc = UiKit.Chip(right, "Marks", new Color(0.95f, 0.65f, 0.15f), 260, 58, "coin", out _marks, 34, TextAlignmentOptions.Right);
            _marksIcon = mc.transform.Find("Icon").GetComponent<Image>();
            _marksPop = mc.gameObject.AddComponent<NumberPop>();
            _music = UiKit.Label(right, "", UiTheme.SizeSmall - 2, UiTheme.TextDim, TextAlignmentOptions.Right); UiKit.FixedSize(_music.rectTransform, 400, 28);
        }

        void BuildBoss(RectTransform root)
        {
            var boss = UiKit.VBox(root, "Boss", 2f, TextAnchor.UpperCenter); _bossGo = boss.gameObject;
            UiKit.Place(boss, new Vector2(0.5f, 1), new Vector2(0, -UiTheme.Margin + 6), new Vector2(900, 130));
            UiKit.Chip(boss, "NamePlate", new Color(0.62f, 0.12f, 0.35f), 440, 58, "skull", out _bossName, 34);
            _bossFill = UiKit.Bar(boss, "BossBar", UiTheme.Accent, 760, 40);
            var back = _bossFill.transform.parent.parent as RectTransform;
            _bossLabel = UiKit.Label(back, "", 24, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(_bossLabel.rectTransform); _bossLabel.rectTransform.offsetMin = new Vector2(0, 2);
            _bossGo.SetActive(false);
        }

        Slot MakeSlot(Transform parent, string name, float x, string key, Color tint, float size)
        {
            var s = new Slot();
            var holder = UiKit.Rect(parent, name);
            // bottom-right corner (bottom centre covered the play area in front of the low near wall)
            UiKit.Place(holder, new Vector2(1f, 0), new Vector2(x, 66), new Vector2(size, size + 90)); s.Go = holder.gameObject;
            s.Glow = UiKit.Sprite(holder, "Glow", UiSprites.Circle, new Color(1f, 0.9f, 0.4f, 0.55f));
            UiKit.Place(s.Glow.rectTransform, new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(size + 36, size + 36));
            s.Glow.rectTransform.anchoredPosition = new Vector2(0, 18); s.Glow.gameObject.AddComponent<Pulse>().ScaleAmp = 0.1f;
            var badge = UiKit.Sprite(holder, "Badge", UiSprites.Badge, tint);
            UiKit.Place(badge.rectTransform, new Vector2(0.5f, 1), Vector2.zero, new Vector2(size, size));
            s.Icon = UiKit.Sprite(badge.transform, "Icon", UiSprites.Icon("star"), Color.white); s.Icon.preserveAspect = true; UiKit.Stretch(s.Icon.rectTransform, size * 0.17f);
            s.Overlay = UiKit.Sprite(badge.transform, "Cooldown", UiSprites.Circle, new Color(0.05f, 0.03f, 0.12f, 0.78f));
            UiKit.Stretch(s.Overlay.rectTransform, 5f);
            s.Overlay.type = Image.Type.Filled; s.Overlay.fillMethod = Image.FillMethod.Radial360; s.Overlay.fillOrigin = (int)Image.Origin360.Top; s.Overlay.fillClockwise = false; s.Overlay.fillAmount = 0f;
            s.Center = UiKit.Label(badge.transform, "", size > 100 ? 40 : 34, Color.white, TextAlignmentOptions.Center); UiKit.Stretch(s.Center.rectTransform);
            var chip = UiKit.Sprite(holder, "Key", UiSprites.Chip, new Color(0.25f, 0.18f, 0.5f));
            UiKit.Place(chip.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -size + 22), new Vector2(key.Length > 2 ? 110 : 56, 38));
            s.Key = UiKit.Label(chip.transform, key, 24, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(s.Key.rectTransform); s.Key.rectTransform.offsetMin = new Vector2(0, 2);
            s.Caption = UiKit.Label(holder, "", 22, UiTheme.Text, TextAlignmentOptions.Top);
            UiKit.Place(s.Caption.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -size - 30), new Vector2(240, 30)); s.Caption.textWrappingMode = TextWrappingModes.NoWrap;
            return s;
        }

        void BuildAbilities(RectTransform root)
        {
            _space = MakeSlot(root, "SpaceSlot", -230, "SPACE", new Color(0.35f, 0.62f, 1f), 108);
            _q = MakeSlot(root, "QSlot", -60, "Q", new Color(1f, 0.4f, 0.55f), 108);
        }

        void BuildBannerAndToast(RectTransform root)
        {
            var bc = UiKit.Rect(root, "BannerHolder"); UiKit.Place(bc, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1400, 160)); _bannerGo = bc.gameObject;
            _slam = bc.gameObject.AddComponent<BannerSlam>();
            _bannerRibbon = UiKit.Sprite(bc, "Ribbon", UiSprites.Button, new Color(0.62f, 0.3f, 1f)); UiKit.Stretch(_bannerRibbon.rectTransform);
            var glow = UiKit.GlowImage(bc, "Glow", new Color(1, 1, 1, 0.3f), 2f); UiKit.Stretch(glow.rectTransform, -50); glow.transform.SetAsFirstSibling();
            _banner = UiKit.Label(bc, "", UiTheme.SizeBanner, Color.white, TextAlignmentOptions.Center); UiKit.Stretch(_banner.rectTransform, 14);
            _banner.rectTransform.offsetMin = new Vector2(30, 24); _banner.rectTransform.offsetMax = new Vector2(-30, -8);
            _banner.textWrappingMode = TextWrappingModes.NoWrap; _banner.enableAutoSizing = true; _banner.fontSizeMax = UiTheme.SizeBanner; _banner.fontSizeMin = 36;
            _bannerGo.SetActive(false);
            var tc = UiKit.Sprite(root, "Toast", UiSprites.Pill, UiTheme.PanelDark); UiKit.Place(tc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(1000, 74)); _toastGo = tc.gameObject;
            _toast = UiKit.Label(tc.transform, "", UiTheme.SizeH2 - 4, UiTheme.Text, TextAlignmentOptions.Center); UiKit.Stretch(_toast.rectTransform, 8); _toast.rectTransform.offsetMin = new Vector2(20, 12);
            _toast.textWrappingMode = TextWrappingModes.NoWrap; _toast.enableAutoSizing = true; _toast.fontSizeMax = UiTheme.SizeH2 - 4; _toast.fontSizeMin = 20;
            _toastPop = tc.gameObject.AddComponent<PopIn>(); _toastPop.Duration = 0.3f;
            _toastGo.SetActive(false);
        }

        public void Hook(ArenaEvents ev)
        {
            ev.WaveStarted += w =>
            {
                var wi = Ctx.Waves;
                bool boss = wi != null ? wi.IsBossWave : Ctx.Config.Waves.IsBossWave(w);
                ShowBanner(boss ? "banner.wave.boss" : "banner.wave", boss ? new Color(0.95f, 0.15f, 0.35f) : new Color(0.62f, 0.3f, 1f), w, Loc.T("boss.name"));
            };
            ev.WaveCleared += w => ShowBanner("banner.cleared", new Color(0.2f, 0.8f, 0.4f), w);
            ev.Message += key => { _toastKey = key; _toastUntil = Time.unscaledTime + 2.5f; };
            ev.PhaseChanged += (a, b) => { if (b == RunPhase.Title) { _playTime = 0; _lastMarks = _lastLevel = _lastHp = -1; } };
        }

        void ShowBanner(string key, Color color, params object[] args)
        {
            _bannerKey = key; _bannerArgs = args; _bannerUntil = Time.unscaledTime + 2.2f; _bannerShown = false;
            _bannerRibbon.color = color;
        }

        /// <summary>Called ~10x per second by <see cref="UIRoot"/> while visible.</summary>
        public override void Refresh()
        {
            var a = Ctx.Arena; var run = Ctx.Run; var stats = run.Stats;
            var info = Ctx.Player; var wave = Ctx.Waves;
            // HP
            var body = info?.Body;
            float hp = body != null ? Mathf.Max(0, body.Hp) : 0, max = body != null ? body.MaxHp : (stats != null ? stats.maxHp : 100);
            UiKit.SetBar(_hpFill, max > 0 ? hp / max : 0);
            int hpInt = Mathf.CeilToInt(hp);
            UiKit.SetText(_hpLabel, Loc.T("hud.life", hpInt, Mathf.RoundToInt(max)));
            if (_lastHp >= 0 && hpInt < _lastHp) _hpPop.Pop(0.3f);
            _lastHp = hpInt;
            _hpFill.color = max > 0 && hp / max < 0.3f ? new Color(1f, 0.55f, 0.2f) : UiTheme.Hp;
            // weapon
            bool kat = info != null && info.UsingKatana;
            UiKit.SetText(_weapon, Loc.T(kat ? "hud.weapon.katana" : "hud.weapon.pistol") + " [R]");
            UiKit.SetIcon(_weaponIcon, kat ? "sword" : "pistol");
            // abilities
            RefreshSpace(info, run);
            RefreshQ(info, run, stats, a);
            // XP / level
            int need = Mathf.Max(1, run.XpNeeded);
            UiKit.SetBar(_xpFill, (float)run.Xp / need);
            UiKit.SetText(_levelNum, run.Level.ToString());
            if (_lastLevel >= 0 && run.Level > _lastLevel) _levelPop.Pop(0.5f);
            _lastLevel = run.Level;
            UiKit.SetText(_pending, run.PendingLevels > 0 ? "+" + run.PendingLevels : "");
            // partner
            HeroBody partner = a.Roster.Of(EntityKind.Partner).Count > 0 ? a.Roster.Of(EntityKind.Partner)[0] as HeroBody : null;
            UiKit.SetActive(_partnerGo, partner != null);
            if (partner != null)
            {
                UiKit.SetBar(_partnerFill, partner.MaxHp > 0 ? Mathf.Max(0, partner.Hp) / partner.MaxHp : 0);
                UiKit.SetText(_partnerLabel, Mathf.CeilToInt(Mathf.Max(0, partner.Hp)) + " / " + Mathf.RoundToInt(partner.MaxHp));
                var order = info != null ? info.PartnerOrder : PartnerOrder.None;
                for (int i = 0; i < 3; i++)
                {
                    bool on = (i == 0 && order == PartnerOrder.Follow) || (i == 1 && order == PartnerOrder.Hold) || (i == 2 && order == PartnerOrder.Focus);
                    _orderChip[i].color = on ? new Color(1f, 0.8f, 0.2f) : UiTheme.PanelDark;
                }
            }
            // wave / timer / marks
            int w = wave != null && wave.Wave > 0 ? wave.Wave : run.Wave;
            bool endless = wave != null ? wave.Endless : run.Endless;
            UiKit.SetText(_wave, endless ? Loc.T("hud.wave.endless", w) : Loc.T("hud.wave", w, a.Config.Waves.totalWaves));
            string timer = "";
            if (a.Phase == RunPhase.Playing && wave != null)
            {
                if (wave.IsBossWave) timer = Loc.T("hud.boss");
                else if (wave.TimeLeft > 0.01f) { int s = Mathf.CeilToInt(wave.TimeLeft); timer = (s / 60) + ":" + (s % 60).ToString("00"); }
                else timer = Loc.T("hud.remaining", a.Get<IVampireFactory>()?.AliveCount ?? 0);
            }
            UiKit.SetText(_timer, timer);
            bool urgent = a.Phase == RunPhase.Playing && wave != null && !wave.IsBossWave && wave.TimeLeft > 0.01f && wave.TimeLeft <= 10f;
            _timer.color = urgent ? new Color(1f, 0.45f, 0.45f) : Color.white;
            UiKit.SetText(_marks, run.Marks.ToString());
            if (_lastMarks >= 0 && run.Marks != _lastMarks) _marksPop.Pop(run.Marks > _lastMarks ? 0.28f : 0.15f);
            _lastMarks = run.Marks;
            UiKit.SetText(_music, Loc.T(Settings.MusicMuted ? "hud.music.off" : "hud.music.on"));
            // boss bar
            HostileBody boss = a.Roster.Of(EntityKind.Boss).Count > 0 ? a.Roster.Of(EntityKind.Boss)[0] as HostileBody : null;
            bool showBoss = boss != null && boss.IsAlive && boss.Hp > 0;
            UiKit.SetActive(_bossGo, showBoss);
            if (showBoss)
            {
                UiKit.SetBar(_bossFill, boss.MaxHp > 0 ? boss.Hp / boss.MaxHp : 0);
                UiKit.SetText(_bossName, Loc.T("boss.name"));
                UiKit.SetText(_bossLabel, Mathf.CeilToInt(boss.Hp) + " / " + Mathf.CeilToInt(boss.MaxHp));
            }
            UiKit.SetText(_help, Loc.T("hint.controls"));
            UiKit.SetText(_ultHint, Loc.T("hint.ult"));
            UiKit.SetText(_pausedLabel, Loc.T("hud.paused"));
            _ultReady = run.AbilityQ == "ult" && (stats != null ? stats.ultCost : a.Config.Tuning.ultCost) <= (info != null ? info.UltPoints : run.UltPoints);
            _wave1 = run.Wave <= 1;
        }

        void RefreshSpace(IPlayerInfo info, RunState run)
        {
            float sc = info != null ? info.SpaceCooldown01 : 0f;
            UiKit.SetIcon(_space.Icon, UiSprites.AbilityIcon(run.AbilitySpace));
            _space.Overlay.fillAmount = Mathf.Clamp01(sc);
            UiKit.SetText(_space.Center, sc <= 0.001f ? "" : (sc * Ctx.AbilityCooldown(run.AbilitySpace)).ToString("0.0"));
            UiKit.SetText(_space.Caption, Ctx.AbilityName(run.AbilitySpace));
            _space.Glow.gameObject.SetActive(false);
        }

        void RefreshQ(IPlayerInfo info, RunState run, PlayerStats stats, Arena a)
        {
            if (run.AbilityQ == "ult")
            {
                float cost = stats != null ? stats.ultCost : a.Config.Tuning.ultCost;
                float pts = info != null ? info.UltPoints : run.UltPoints;
                float charge = cost > 0 ? Mathf.Clamp01(pts / cost) : 0f;
                bool ready = pts >= cost;
                _q.Overlay.fillAmount = 1f - charge;
                UiKit.SetText(_q.Center, ready ? "" : Mathf.FloorToInt(charge * 100f) + "%");
                UiKit.SetText(_q.Caption, ready ? Loc.T("hud.ult.ready") : Ctx.AbilityName("ult"));
                UiKit.SetIcon(_q.Icon, "burst");
                UiKit.SetActive(_q.Glow.gameObject, ready);
            }
            else
            {
                float qc = info != null ? info.QCooldown01 : 0f;
                UiKit.SetIcon(_q.Icon, UiSprites.AbilityIcon(run.AbilityQ));
                _q.Overlay.fillAmount = Mathf.Clamp01(qc);
                UiKit.SetText(_q.Center, qc <= 0.001f ? "" : (qc * Ctx.AbilityCooldown(run.AbilityQ)).ToString("0.0"));
                UiKit.SetText(_q.Caption, Ctx.AbilityName(run.AbilityQ));
                UiKit.SetActive(_q.Glow.gameObject, false);
            }
        }

        /// <summary>Per-frame cheap work: banner/toast timing and help-line fade.</summary>
        public void Tick(float dt, RunPhase phase)
        {
            float now = Time.unscaledTime;
            if (phase == RunPhase.Playing) _playTime += dt;
            UiKit.SetActive(_helpGo, _wave1 && phase == RunPhase.Playing);
            UiKit.SetActive(_ultHintGo, _ultReady && phase == RunPhase.Playing && _playTime < 600f && _ultHintShown < 3f);
            if (_ultReady && phase == RunPhase.Playing) _ultHintShown += dt; else if (!_ultReady) _ultHintShown = 0f;
            UiKit.SetActive(_pausedGo, phase == RunPhase.Paused);
            bool b = now < _bannerUntil && _bannerKey != null && phase == RunPhase.Playing;
            UiKit.SetActive(_bannerGo, b);
            if (b)
            {
                if (!_bannerShown) { _bannerShown = true; _slam.Play(2.2f); }
                UiKit.SetText(_banner, Loc.T(_bannerKey, _bannerArgs));
            }
            bool tt = now < _toastUntil && _toastKey != null;
            UiKit.SetActive(_toastGo, tt);
            if (tt) UiKit.SetText(_toast, Loc.T(_toastKey));
        }
    }
}

using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// The in-run HUD of the original (#hud-left, #hud-right, #gear, #boss-bar, #banner, #hud-help) rebuilt 1:1:
    /// thin bars with Cascadia Mono labels and the black text glow, wave/timer/Pfandmarken/music at the top right,
    /// gear button, boss bar, the 2.2 s banner animation and the help line that fades after 12 s. New elements in the
    /// same style: partner HP bar + current order (F/G/H). Reads the arena null-safely, values polled ~10x/s; the
    /// banner listens to events. Nothing here changes the simulation.
    /// Deliberate difference to the original: the left block is drawn at 80 % and fades while a character is behind it,
    /// because it covers the top left of the playfield (see <see cref="HudCover"/>).
    /// </summary>
    public sealed class HudScreen : UiScreen
    {
        sealed class BarRef { public Box Box; public RectTransform Fill; public Image FillImg, Glow; }

        BarRef _hp, _dash, _ult, _xp, _partner, _boss;
        TextMeshProUGUI _hpLabel, _weapon, _dashLabel, _ultLabel, _xpLabel, _partnerLabel, _partnerOrder;
        TextMeshProUGUI _wave, _timer, _marks, _music, _bossName, _bossNum, _banner, _help;
        GameObject _partnerGo, _bossGo, _bannerGo, _helpGo;
        CanvasGroup _bannerCg, _helpCg;
        Box _gear; Image _gearIcon;
        string _lastTimer, _bannerText; float _bannerStart = -10f;
        float _playTime, _helpAlpha = 1f; bool _helpHidden;
        const float BannerSeconds = 2.2f, HelpHideAfter = 12f;
        const float LeftScale = 0.8f, LeftFadeSeconds = 0.25f;
        RectTransform _left; CanvasGroup _leftCg; float _leftAlpha = HudCover.Clear;

        protected override void Build(Transform gameRoot)
        {
            var root = OK.Rect(gameRoot, "Hud"); OK.Fill(root); Root = root.gameObject;
            BuildLeft(root); BuildRight(root); BuildGear(root); BuildBoss(root); BuildBanner(root); BuildHelp(root);
        }

        static void AutoSize(RectTransform r)
        {
            var f = r.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        BarRef MakeBar(Transform parent, Color fill, string name, float widthCqw = 14f, float heightCqw = 0.9f, float border = 0.15f)
        {
            var b = new BarRef(); border = Cqw.Bw(border);
            b.Box = OK.MakeBox(parent, name, OrigColors.Track, OrigColors.Black, border);
            OK.Le(b.Box.Rt, widthCqw + 2 * border, heightCqw + 2 * border, 0, 0);
            b.Glow = null;
            var f = OK.Rect(b.Box.Inner, "Fill"); f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = f.offsetMax = Vector2.zero;
            b.Fill = f; b.FillImg = f.gameObject.AddComponent<Image>(); b.FillImg.color = fill; b.FillImg.raycastTarget = false;
            return b;
        }

        static void SetBar(BarRef b, float frac) { b.Fill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f); }

        TextMeshProUGUI Lbl(Transform p, string text, float size, Color c, bool bold = false, TextAlignmentOptions a = TextAlignmentOptions.Left)
            => OK.Label(p, text, size, c, bold, a, TextShadow.Hud);

        void BuildLeft(RectTransform root)
        {
            var left = OK.Rect(root, "HudLeft"); OK.Place(left, new Vector2(0, 1), new Vector2(0, 1), 2.2f, -1.4f, 0, 0);
            OK.V(left, 0.45f, TextAnchor.UpperLeft, false); AutoSize(left);
            _left = left; left.localScale = new Vector3(LeftScale, LeftScale, 1f);   // the pivot is the top left corner
            _leftCg = left.gameObject.AddComponent<CanvasGroup>(); _leftCg.blocksRaycasts = false; _leftCg.interactable = false;
            _hp = MakeBar(left, OrigColors.HpFill, "HpBar");
            _hpLabel = Lbl(left, "", 1.3f, OrigColors.Dim);
            _weapon = Lbl(left, "", 1.5f, OrigColors.Text);
            _dash = MakeBar(left, OrigColors.RedDark, "DashBar");
            _dashLabel = Lbl(left, "", 1.3f, OrigColors.Dim);
            _ult = MakeBar(left, OrigColors.RedDark, "UltBar");
            var glow = OK.Rect(_ult.Box.Rt, "Glow"); OK.Fill(glow, -1f); OK.Ignore(glow); glow.SetAsFirstSibling();
            _ult.Glow = glow.gameObject.AddComponent<Image>(); _ult.Glow.sprite = OrigSprites.RoundBox; _ult.Glow.type = Image.Type.Sliced; _ult.Glow.raycastTarget = false;
            _ult.Glow.color = new Color(1f, 0.133f, 0.204f, 0.28f); _ult.Glow.enabled = false;
            _ultLabel = Lbl(left, "", 1.3f, OrigColors.Dim);
            _xp = MakeBar(left, OrigColors.Green, "XpBar");
            _xpLabel = Lbl(left, "", 1.3f, OrigColors.Dim);
            // partner (new element in the same style)
            var pr = OK.Rect(left, "Partner"); OK.V(pr, 0.45f, TextAnchor.UpperLeft, false); _partnerGo = pr.gameObject;
            _partner = MakeBar(pr, OrigColors.Hex("3c8cff"), "PartnerBar");
            _partnerLabel = Lbl(pr, "", 1.3f, OrigColors.Dim);
            _partnerOrder = Lbl(pr, "", 1.3f, OrigColors.Muted);
        }

        void BuildRight(RectTransform root)
        {
            var right = OK.Rect(root, "HudRight"); OK.Place(right, new Vector2(1, 1), new Vector2(1, 1), -6.4f, -1.4f, 0, 0);
            OK.V(right, 0.3f, TextAnchor.UpperRight, false); AutoSize(right);
            _wave = Lbl(right, "", 1.5f, OrigColors.Red, true, TextAlignmentOptions.Right);
            _timer = Lbl(right, "", 2.2f, Color.white, true, TextAlignmentOptions.Right);
            _marks = Lbl(right, "", 1.5f, OrigColors.Blue, false, TextAlignmentOptions.Right);
            _music = Lbl(right, "", 1.2f, OrigColors.Muted, false, TextAlignmentOptions.Right);
        }

        void BuildGear(RectTransform root)
        {
            _gear = OK.MakeBox(root, "Gear", OrigColors.Hex("0d0d10") * new Color(1, 1, 1, 0.7f), OrigColors.Edge, 0.15f, true);
            OK.Place(_gear.Rt, new Vector2(1, 1), new Vector2(1, 1), -1.6f, -1.2f, 3.6f, 3.6f);
            var ic = OK.Rect(_gear.Rt, "Icon"); OK.Fill(ic, 0.65f);
            _gearIcon = ic.gameObject.AddComponent<Image>(); _gearIcon.sprite = OrigSprites.Gear; _gearIcon.color = OrigColors.Text; _gearIcon.raycastTarget = false;
            var g = _gear.Rt.gameObject.AddComponent<GearButton>(); g.Owner = this;
        }

        sealed class GearButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public HudScreen Owner;
            public void OnPointerEnter(PointerEventData e) { Owner._gear.SetBorder(OrigColors.Red); }
            public void OnPointerExit(PointerEventData e) { Owner._gear.SetBorder(OrigColors.Edge); }
            public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Owner.Ctx.ToggleMenu?.Invoke(); }
        }

        void BuildBoss(RectTransform root)
        {
            var b = OK.Rect(root, "BossBar"); OK.Place(b, new Vector2(0.5f, 1), new Vector2(0.5f, 1), 0, -1.4f, 34f, 0);
            OK.V(b, 0.3f, TextAnchor.UpperCenter, true); AutoSize(b); _bossGo = b.gameObject;
            var head = OK.Row(b, "Head", 0.94f, TextAnchor.MiddleCenter, false);
            _bossName = OK.Label(head, "COUNT 909", 1.6f, OrigColors.Boss, true, TextAlignmentOptions.Center, TextShadow.Hud, false, 0.2f);
            _bossNum = OK.Label(head, "", 1.2f, OrigColors.Dim, false, TextAlignmentOptions.Center, TextShadow.Hud);
            _boss = MakeBar(b, Color.white, "Track", 33.6f, 1.2f, 0.2f);
            _boss.FillImg.sprite = OrigSprites.BossGradient;
            OK.Le(_boss.Box.Rt, 34f, 1.6f, 1, 0);
            _bossGo.SetActive(false);
        }

        void BuildBanner(RectTransform root)
        {
            var r = OK.Rect(root, "Banner"); r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1);
            r.anchoredPosition = new Vector2(0, -Cqw.DesignHeight * 0.34f); r.sizeDelta = new Vector2(0, Cqw.U(4f) * 1.2f);
            _bannerCg = r.gameObject.AddComponent<CanvasGroup>(); _bannerCg.alpha = 0f; _bannerCg.blocksRaycasts = false; _bannerCg.interactable = false;
            _banner = OK.Label(r, "", 4f, Color.white, true, TextAlignmentOptions.Top, TextShadow.Glow); OK.Fill(_banner.rectTransform);
            _bannerGo = r.gameObject;
        }

        void BuildHelp(RectTransform root)
        {
            var r = OK.Rect(root, "Help"); r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(0.5f, 0);
            r.anchoredPosition = new Vector2(0, Cqw.U(1.4f)); r.sizeDelta = new Vector2(0, 0);
            _helpCg = r.gameObject.AddComponent<CanvasGroup>(); _helpCg.blocksRaycasts = false; _helpCg.interactable = false;
            _help = OK.Para(r, "", 1.3f, OrigColors.Text, 0f, false, TextAlignmentOptions.Bottom, TextShadow.Hud);
            _help.rectTransform.anchorMin = Vector2.zero; _help.rectTransform.anchorMax = Vector2.one; _help.rectTransform.offsetMin = _help.rectTransform.offsetMax = Vector2.zero;
            Object.Destroy(_help.GetComponent<TextBox>());
            _help.alignment = TextAlignmentOptions.Bottom;
            _helpGo = r.gameObject;
            r.sizeDelta = new Vector2(0, Cqw.U(1.3f) * 3f);
        }

        public void Hook(ArenaEvents ev)
        {
            ev.WaveStarted += w =>
            {
                var wi = Ctx.Waves;
                bool boss = wi != null ? wi.IsBossWave : Ctx.Config.Waves.IsBossWave(w);
                Banner(Loc.T(boss ? "banner.wave.boss" : "banner.wave", w, Loc.T("boss.name")));
            };
            ev.WaveCleared += w => Banner(Loc.T("banner.cleared", w));
            // the banner texts of the original that arrive as messages; floating texts (float.*) are drawn by the world art
            ev.Message += key =>
            {
                if (key == "endless" || key == "boss.petrified" || key == "boss.flees" || key == "boss.phase2") Banner(Loc.T(key));
            };
            ev.PhaseChanged += (a, b) => { if (b == RunPhase.Title) { _playTime = 0; _helpHidden = false; } };
        }

        /// <summary>HUD.banner(text): restarts the 2.2 s CSS animation.</summary>
        /// <summary>Parity tour: the help line fades 12 s after a page load in the original, so every scenario starts with it visible.</summary>
        public void ResetHelpForTour() { _playTime = 0f; _helpHidden = false; _helpAlpha = 1f; }

        public void Banner(string text) { _bannerText = text; _bannerStart = Time.unscaledTime; OK.SetText(_banner, text); }

        /// <summary>Called ~10x per second by <see cref="UIRoot"/> while visible.</summary>
        public override void Refresh()
        {
            var a = Ctx.Arena; var run = Ctx.Run; var stats = run.Stats;
            var info = Ctx.Player; var wave = Ctx.Waves;
            // HP
            var body = info?.Body;
            float max = body != null ? body.MaxHp : (stats != null ? stats.maxHp : 100);
            float hp = body != null ? Mathf.Max(0, body.Hp) : max;
            SetBar(_hp, max > 0 ? hp / max : 0);
            OK.SetText(_hpLabel, Loc.T("hud.life", Mathf.CeilToInt(hp), Mathf.RoundToInt(max)));
            // weapon
            bool kat = info != null && info.UsingKatana;
            OK.SetText(_weapon, OK.Tint(Loc.T("hud.weapon"), OrigColors.Muted) + " <b>" + OK.Tint(Loc.T(kat ? "hud.weapon.katana" : "hud.weapon.pistol"), Color.white) + "</b> " + OK.Tint("[R]", OrigColors.Muted));
            // Space slot (dash)
            float sc = info != null ? Mathf.Clamp01(info.SpaceCooldown01) : 0f;
            string sname = Ctx.AbilityName(run.AbilitySpace);
            SetBar(_dash, 1f - sc);
            _dash.FillImg.color = sc <= 0f ? OrigColors.Red : OrigColors.RedDark;
            OK.SetText(_dashLabel, sc <= 0f ? Loc.T("hud.ability.ready", sname) : Loc.T("hud.ability.cd", sname, (info?.SpaceCooldownLeft ?? 0f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
            // Q slot (Druckwelle / Subwoofer / Hypnose)
            string qname = Ctx.AbilityName(run.AbilityQ); bool ready; float frac;
            if (run.AbilityQ == "ult")
            {
                float cost = stats != null ? stats.ultCost : a.Config.Tuning.ultCost;
                float pts = info != null ? info.UltPoints : run.UltPoints;
                frac = cost > 0 ? pts / cost : 0f; ready = pts >= cost;
                OK.SetText(_ultLabel, ready ? Loc.T("hud.ult.ready", qname) : Loc.T("hud.ult", qname, Mathf.FloorToInt(pts), Mathf.RoundToInt(cost)));
            }
            else
            {
                float qc = info != null ? Mathf.Clamp01(info.QCooldown01) : 0f;
                frac = 1f - qc; ready = qc <= 0f;
                OK.SetText(_ultLabel, ready ? Loc.T("hud.ult.ready", qname) : Loc.T("hud.ability.cd", qname, (info?.QCooldownLeft ?? 0f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
            }
            SetBar(_ult, frac);
            _ult.FillImg.color = ready ? OrigColors.Hex("ff2234") : OrigColors.RedDark;
            _ult.Glow.enabled = ready;
            _ultLabel.color = ready ? OrigColors.RedLight : OrigColors.Dim;
            _ultLabel.fontStyle = ready ? FontStyles.Bold : FontStyles.Normal;
            // XP / level
            int need = Mathf.Max(1, run.XpNeeded);
            SetBar(_xp, (float)run.Xp / need);
            string lv = Loc.T("hud.level", run.Level);
            if (run.PendingLevels > 0) lv = Loc.T("hud.level.pending", run.Level, run.PendingLevels) + (run.PendingLevels > 1 ? "s" : "");
            OK.SetText(_xpLabel, lv);
            // partner
            HeroBody partner = a.Roster.Of(EntityKind.Partner).Count > 0 ? a.Roster.Of(EntityKind.Partner)[0] as HeroBody : null;
            OK.SetActive(_partnerGo, partner != null);
            if (partner != null)
            {
                SetBar(_partner, partner.MaxHp > 0 ? Mathf.Max(0, partner.Hp) / partner.MaxHp : 0);
                OK.SetText(_partnerLabel, Loc.T("hud.partner", Mathf.CeilToInt(Mathf.Max(0, partner.Hp)), Mathf.RoundToInt(partner.MaxHp)));
                var order = info != null ? info.PartnerOrder : PartnerOrder.None;
                string oname = order == PartnerOrder.Follow ? "follow" : order == PartnerOrder.Hold ? "hold" : order == PartnerOrder.Focus ? "focus" : "none";
                OK.SetText(_partnerOrder, OK.Tint(Loc.T("hud.order"), OrigColors.Muted) + " <b>" + OK.Tint(Loc.T("hud.order." + oname), Color.white) + "</b> " + OK.Tint("[F] [G] [H]", OrigColors.Muted));
            }
            // wave / timer / marks / music
            int w = Mathf.Max(1, wave != null && wave.Wave > 0 ? wave.Wave : run.Wave);
            bool endless = wave != null ? wave.Endless : run.Endless;
            int bpm = Settings.Bpm;
            OK.SetText(_wave, (endless ? Loc.T("hud.wave.endless", w) : Loc.T("hud.wave", w, a.Config.Waves.totalWaves)) + " · " + bpm + " BPM");
            string timer = "0:30";
            if (a.Phase == RunPhase.Title) { timer = "0:30"; _lastTimer = null; }
            else if (wave != null)
            {
                if (wave.IsBossWave) timer = Loc.T("hud.boss");           // the original leaves 'BOSS' in the timer until the next wave starts
                else if (wave.TimeLeft > 0.01f) { int s = Mathf.CeilToInt(wave.TimeLeft); timer = (s / 60) + ":" + (s % 60).ToString("00"); }
                else timer = Loc.T("hud.remaining", a.Get<IVampireFactory>()?.AliveCount ?? 0);
            }
            // game over / win keep the last value of the wave (the original never resets the timer text there)
            if (a.Phase == RunPhase.GameOver || a.Phase == RunPhase.Win) timer = _lastTimer ?? timer; else _lastTimer = timer;
            OK.SetText(_timer, timer);
            OK.SetText(_marks, Loc.T("hud.marks", run.Marks));
            OK.SetText(_music, Loc.T(Settings.MusicMuted ? "hud.music.off" : "hud.music.on"));
            // boss bar
            HostileBody boss = a.Roster.Of(EntityKind.Boss).Count > 0 ? a.Roster.Of(EntityKind.Boss)[0] as HostileBody : null;
            // the original hides the boss bar when the wave ends / the run is over (endWave, gameOver, win call showBoss(false))
            bool showBoss = boss != null && boss.IsAlive && boss.Hp > 0 && (a.Phase == RunPhase.Playing || a.Phase == RunPhase.Paused);
            OK.SetActive(_bossGo, showBoss);
            if (showBoss)
            {
                SetBar(_boss, boss.MaxHp > 0 ? boss.Hp / boss.MaxHp : 0);
                OK.SetText(_bossName, Loc.T("boss.name"));
                OK.SetText(_bossNum, Mathf.CeilToInt(boss.Hp) + " / " + Mathf.CeilToInt(boss.MaxHp));
            }
            var help = Loc.T("hud.help");
            if (partner == null) help = help.Replace(" · F G H Partner", "").Replace(" · F G H partner", "");   // solo: no partner keys
            OK.SetText(_help, help);
            _leftAlpha = LeftAlpha(a, body, partner);
        }

        /// <summary>How opaque the left block should be, depending on who stands behind it.</summary>
        float LeftAlpha(Arena a, HeroBody player, HeroBody partner)
        {
            // top left anchor and pivot: the position is the offset of the corner, y upwards
            var corner = _left.anchoredPosition;
            var size = _left.rect.size;
            var block = HudCover.SimRect(corner.x, -corner.y, size.x * LeftScale, size.y * LeftScale, Cqw.DesignWidth, a.Config.Arena.width);
            bool behindPlayer = player != null && HudCover.Covers(block, player.Position);
            bool behindOther = partner != null && partner.IsAlive && HudCover.Covers(block, partner.Position);
            behindOther = behindOther || AnyBehind(block, a.Roster.Of(EntityKind.Vampire)) || AnyBehind(block, a.Roster.Of(EntityKind.Boss));
            return HudCover.Alpha(behindPlayer, behindOther);
        }

        static bool AnyBehind(Rect block, System.Collections.Generic.IReadOnlyList<SimEntity> hostiles)
        {
            for (int i = 0; i < hostiles.Count; i++)
                if (hostiles[i] is HostileBody h && h.IsAlive && HudCover.Covers(block, h.Position)) return true;
            return false;
        }

        static float EaseOut(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 2.2f);

        /// <summary>Per frame: the banner keyframes (bannerIn 2.2 s ease-out) and the help line fade (12 s after the run starts, 1 s opacity), and the fade of the left block.</summary>
        public void Tick(float dt, RunPhase phase)
        {
            float t = (Time.unscaledTime - _bannerStart) / BannerSeconds;
            if (t >= 1f || t < 0f) { _bannerCg.alpha = 0f; }
            else
            {
                float alpha, scale = 1f;
                if (t < 0.12f) { float k = EaseOut(t / 0.12f); alpha = k; scale = Mathf.Lerp(1.3f, 1f, k); }
                else if (t < 0.75f) alpha = 1f;
                else alpha = 1f - EaseOut((t - 0.75f) / 0.25f);
                _bannerCg.alpha = alpha; _banner.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
            if (phase == RunPhase.Playing) _playTime += dt;
            if (_playTime > HelpHideAfter) _helpHidden = true;
            _helpAlpha = Mathf.MoveTowards(_helpAlpha, _helpHidden ? 0f : 1f, dt / 1f);
            _helpCg.alpha = _helpAlpha;
            float cover = phase == RunPhase.Playing || phase == RunPhase.Intermission ? _leftAlpha : HudCover.Clear;
            _leftCg.alpha = Mathf.MoveTowards(_leftCg.alpha, cover, dt / LeftFadeSeconds);
        }
    }
}

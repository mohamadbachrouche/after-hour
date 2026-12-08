using AfterHour.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>
    /// In-run HUD: HP, weapon, Space/Q ability, XP, wave/timer/marks, boss bar, partner HP, banner and toast.
    /// Reads the arena (player info, wave info, run state, roster) null-safely and listens to events for
    /// banners/toasts. Values are polled ~10x/s; nothing here changes the simulation.
    /// </summary>
    public sealed class HudScreen : UiScreen
    {
        Image _hpFill, _spaceFill, _ultFill, _xpFill, _bossFill, _partnerFill;
        TextMeshProUGUI _hpLabel, _weapon, _spaceLabel, _ultLabel, _xpLabel, _partnerLabel;
        TextMeshProUGUI _wave, _timer, _marks, _music, _bossName, _banner, _toast, _help;
        GameObject _bossGo, _partnerGo, _partnerLabelGo;
        float _bannerUntil, _toastUntil, _playTime;
        string _bannerKey, _toastKey; object[] _bannerArgs;

        protected override void Build(Transform canvas)
        {
            var root = UiKit.Rect(canvas, "Hud"); UiKit.Stretch(root); Root = root.gameObject;
            // top-left stack
            var left = UiKit.VBox(root, "Left", 6f, TextAnchor.UpperLeft);
            UiKit.Place(left, new Vector2(0, 1), new Vector2(UiTheme.Margin, -UiTheme.Margin), new Vector2(520, 360));
            _hpFill = UiKit.Bar(left, "HpBar", UiTheme.Hp, 440, 26);
            _hpLabel = Line(left);
            _weapon = Line(left);
            _spaceFill = UiKit.Bar(left, "SpaceBar", UiTheme.Ability, 440, 18);
            _spaceLabel = Line(left);
            _ultFill = UiKit.Bar(left, "UltBar", UiTheme.Accent, 440, 18);
            _ultLabel = Line(left);
            _xpFill = UiKit.Bar(left, "XpBar", UiTheme.Xp, 440, 18);
            _xpLabel = Line(left);
            var pb = UiKit.Bar(left, "PartnerBar", new Color(0.4f, 0.75f, 1f), 440, 14); _partnerFill = pb; _partnerGo = pb.transform.parent.gameObject;
            _partnerLabel = Line(left); _partnerLabelGo = _partnerLabel.gameObject;
            // top-right stack
            var right = UiKit.VBox(root, "Right", 4f, TextAnchor.UpperRight);
            UiKit.Place(right, new Vector2(1, 1), new Vector2(-UiTheme.Margin, -UiTheme.Margin), new Vector2(520, 200));
            _wave = UiKit.Label(right, "", UiTheme.SizeH2 - 6, UiTheme.Accent, TextAlignmentOptions.Right, FontStyles.Bold); UiKit.FixedSize(_wave.rectTransform, 520, 48);
            _timer = UiKit.Label(right, "", UiTheme.SizeH1 - 6, Color.white, TextAlignmentOptions.Right, FontStyles.Bold); UiKit.FixedSize(_timer.rectTransform, 520, 68);
            _marks = UiKit.Label(right, "", UiTheme.SizeHud, UiTheme.Marks, TextAlignmentOptions.Right, FontStyles.Bold); UiKit.FixedSize(_marks.rectTransform, 520, 34);
            _music = UiKit.Label(right, "", UiTheme.SizeSmall, UiTheme.TextDim, TextAlignmentOptions.Right); UiKit.FixedSize(_music.rectTransform, 520, 30);
            // boss bar, top centre
            var boss = UiKit.VBox(root, "Boss", 4f, TextAnchor.UpperCenter); _bossGo = boss.gameObject;
            UiKit.Place(boss, new Vector2(0.5f, 1), new Vector2(0, -UiTheme.Margin), new Vector2(900, 90));
            _bossName = UiKit.Label(boss, "", UiTheme.SizeBody, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Bold); UiKit.FixedSize(_bossName.rectTransform, 800, 38);
            _bossFill = UiKit.Bar(boss, "BossBar", UiTheme.Accent, 720, 26);
            // banner + toast
            _banner = UiKit.Label(root, "", UiTheme.SizeBanner, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            UiKit.Place(_banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1600, 130));
            _toast = UiKit.Label(root, "", UiTheme.SizeH2, UiTheme.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            UiKit.Place(_toast.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 130), new Vector2(1600, 60));
            _help = UiKit.Label(root, "", UiTheme.SizeSmall, UiTheme.TextDim, TextAlignmentOptions.Center);
            UiKit.Place(_help.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1800, 36));
            _banner.gameObject.SetActive(false); _toast.gameObject.SetActive(false); _bossGo.SetActive(false);
        }

        static TextMeshProUGUI Line(Transform p)
        {
            var t = UiKit.Label(p, "", UiTheme.SizeHud, UiTheme.Text, TextAlignmentOptions.Left);
            UiKit.FixedSize(t.rectTransform, 520, 32);
            return t;
        }

        public void Hook(ArenaEvents ev)
        {
            ev.WaveStarted += w =>
            {
                var wi = Ctx.Waves;
                bool boss = wi != null ? wi.IsBossWave : Ctx.Config.Waves.IsBossWave(w);
                ShowBanner(boss ? "banner.wave.boss" : "banner.wave", w, Loc.T("boss.name"));
            };
            ev.WaveCleared += w => ShowBanner("banner.cleared", w);
            ev.Message += key => { _toastKey = key; _toastUntil = Time.unscaledTime + 2.5f; };
            ev.PhaseChanged += (a, b) => { if (b == RunPhase.Title) _playTime = 0; };
        }

        void ShowBanner(string key, params object[] args) { _bannerKey = key; _bannerArgs = args; _bannerUntil = Time.unscaledTime + 2.2f; }

        /// <summary>Called ~10x per second by <see cref="UIRoot"/> while visible.</summary>
        public override void Refresh()
        {
            var a = Ctx.Arena; var run = Ctx.Run; var stats = run.Stats;
            var info = Ctx.Player; var wave = Ctx.Waves;
            // HP
            var body = info?.Body;
            float hp = body != null ? Mathf.Max(0, body.Hp) : 0, max = body != null ? body.MaxHp : (stats != null ? stats.maxHp : 100);
            UiKit.SetBar(_hpFill, max > 0 ? hp / max : 0);
            UiKit.SetText(_hpLabel, Loc.T("hud.life", Mathf.CeilToInt(hp), Mathf.RoundToInt(max)));
            UiKit.SetText(_weapon, Loc.T("hud.weapon") + " " + Loc.T(info != null && info.UsingKatana ? "hud.weapon.katana" : "hud.weapon.pistol") + " [F]");
            // Space ability
            float sc = info != null ? info.SpaceCooldown01 : 0f;
            string sName = Ctx.AbilityName(run.AbilitySpace);
            UiKit.SetBar(_spaceFill, 1f - sc);
            UiKit.SetText(_spaceLabel, sc <= 0.001f ? Loc.T("hud.ability.ready", sName) : Loc.T("hud.ability.cd", sName, (sc * Ctx.AbilityCooldown(run.AbilitySpace)).ToString("0.0")));
            // Q ability / ult
            if (run.AbilityQ == "ult")
            {
                float cost = stats != null ? stats.ultCost : a.Config.Tuning.ultCost;
                float pts = info != null ? info.UltPoints : run.UltPoints;
                UiKit.SetBar(_ultFill, cost > 0 ? pts / cost : 0);
                UiKit.SetText(_ultLabel, pts >= cost ? Loc.T("hud.ult.ready") : Loc.T("hud.ult", Mathf.FloorToInt(pts), Mathf.RoundToInt(cost)));
            }
            else
            {
                float qc = info != null ? info.QCooldown01 : 0f; string qn = Ctx.AbilityName(run.AbilityQ);
                UiKit.SetBar(_ultFill, 1f - qc);
                UiKit.SetText(_ultLabel, qc <= 0.001f ? Loc.T("hud.ability.ready", qn) + " [Q]" : Loc.T("hud.ability.cd", qn, (qc * Ctx.AbilityCooldown(run.AbilityQ)).ToString("0.0")));
            }
            // XP
            int need = Mathf.Max(1, run.XpNeeded);
            UiKit.SetBar(_xpFill, (float)run.Xp / need);
            UiKit.SetText(_xpLabel, run.PendingLevels > 0 ? Loc.T("hud.level.pending", run.Level, run.PendingLevels) : Loc.T("hud.level", run.Level));
            // partner
            HeroBody partner = a.Roster.Of(EntityKind.Partner).Count > 0 ? a.Roster.Of(EntityKind.Partner)[0] as HeroBody : null;
            UiKit.SetActive(_partnerGo, partner != null); UiKit.SetActive(_partnerLabelGo, partner != null);
            if (partner != null)
            {
                UiKit.SetBar(_partnerFill, partner.MaxHp > 0 ? Mathf.Max(0, partner.Hp) / partner.MaxHp : 0);
                UiKit.SetText(_partnerLabel, Loc.T("hud.partner", Mathf.CeilToInt(Mathf.Max(0, partner.Hp)), Mathf.RoundToInt(partner.MaxHp)));
            }
            // wave / timer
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
            UiKit.SetText(_marks, Loc.T("hud.marks", run.Marks));
            UiKit.SetText(_music, Loc.T(Settings.MusicMuted ? "hud.music.off" : "hud.music.on"));
            // boss bar
            HostileBody boss = a.Roster.Of(EntityKind.Boss).Count > 0 ? a.Roster.Of(EntityKind.Boss)[0] as HostileBody : null;
            bool showBoss = boss != null && boss.IsAlive && boss.Hp > 0;
            UiKit.SetActive(_bossGo, showBoss);
            if (showBoss)
            {
                UiKit.SetBar(_bossFill, boss.MaxHp > 0 ? boss.Hp / boss.MaxHp : 0);
                UiKit.SetText(_bossName, Loc.T("boss.name") + "  " + Mathf.CeilToInt(boss.Hp) + " / " + Mathf.CeilToInt(boss.MaxHp));
            }
            UiKit.SetText(_help, Loc.T("hud.help"));
        }

        /// <summary>Per-frame cheap work: banner/toast timing and help-line fade.</summary>
        public void Tick(float dt, RunPhase phase)
        {
            float now = Time.unscaledTime;
            if (phase == RunPhase.Playing) _playTime += dt;
            UiKit.SetActive(_help.gameObject, _playTime < 12f && phase == RunPhase.Playing);
            bool b = now < _bannerUntil && _bannerKey != null;
            UiKit.SetActive(_banner.gameObject, b);
            if (b)
            {
                float t = 1f - (_bannerUntil - now) / 2.2f;       // 0..1
                float a = t < 0.12f ? t / 0.12f : t > 0.75f ? (1f - t) / 0.25f : 1f;
                float s = t < 0.12f ? Mathf.Lerp(1.3f, 1f, t / 0.12f) : 1f;
                _banner.alpha = Mathf.Clamp01(a); _banner.rectTransform.localScale = new Vector3(s, s, 1);
                UiKit.SetText(_banner, Loc.T(_bannerKey, _bannerArgs));
            }
            bool tt = now < _toastUntil && _toastKey != null;
            UiKit.SetActive(_toast.gameObject, tt);
            if (tt) UiKit.SetText(_toast, Loc.T(_toastKey));
        }
    }
}

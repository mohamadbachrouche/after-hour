using System;
using System.Globalization;
using AfterHour.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHour.UI
{
    /// <summary>A button that fires on pointer-down (the original's Tap button uses <c>pointerdown</c> so the tap lands on the beat).</summary>
    public sealed class TapDown : MonoBehaviour, IPointerDownHandler
    {
        public Action Down;
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Down?.Invoke(); }
    }

    /// <summary>
    /// UI of the own-songs feature in the original's look (renderMusic / drawMusicMap of After_Hour.html, L4998-5062): the settings rows
    /// "Songs wählen / Andere Songs", "Nächster Song", "Eigene Musik aus", the BPM row (field, ÷2, ×2, Tap) shown while songs are chosen,
    /// and the song map strip (normal / Breakdown / Build-up / Drop, test mode only). Text comes from the status of <see cref="OwnSongs"/>.
    /// </summary>
    public sealed class SongsPanel
    {
        static readonly Color32[] MapColors = { new Color32(0x5a, 0x5a, 0x64, 255), new Color32(0x3c, 0x8c, 0xff, 255), new Color32(0xff, 0xd6, 0x28, 255), new Color32(0xe6, 0x1e, 0x30, 255) };
        const int MapW = 400, MapH = 12;

        UiContext _ctx;
        OrigButton _pick, _next, _off, _half, _double, _tap;
        TextMeshProUGUI _note, _now, _bpmL, _legend;
        TMP_InputField _bpm;
        GameObject _infoRow, _mapRow;
        Texture2D _tex; Color32[] _px;

        OwnSongs Songs => _ctx.Songs;

        OrigButton B(Transform parent, Action click, float font = 1.5f)
        {
            return OK.Button(parent, "", () => { _ctx.Click(); click?.Invoke(); }, true, font);
        }

        public void Build(UiContext ctx, RectTransform overlay)
        {
            _ctx = ctx;
            var mrow = OK.Row(overlay, "MusicRow", 1f);
            _pick = B(mrow, () => PickFolder());
            _next = B(mrow, () => Songs?.Next());
            _off = B(mrow, () => { Songs?.Stop(); });
            _note = OK.Label(mrow, "", 1.2f, OrigColors.Muted);
            bool ok = OwnSongs.Supported && ctx.Songs != null;
            if (!ok) _pick.SetDisabled(true);

            var irow = OK.Row(overlay, "MusicInfo", 1f); _infoRow = irow.gameObject;
            _now = OK.Label(irow, "", 1.4f, OrigColors.Text, false, TextAlignmentOptions.Left);
            _now.overflowMode = TextOverflowModes.Ellipsis;
            _now.gameObject.AddComponent<TextBox>().MaxWidth = Cqw.U(30f);
            _bpmL = OK.Label(irow, "BPM", 1.4f, OrigColors.Text);
            _bpm = OK.Input(irow, 8f, 1.5f, false, "", "", true);
            _bpm.onEndEdit.AddListener(OnBpmEdited);
            _half = B(irow, () => { if (Songs != null) Songs.SetBpm(Math.Floor(Songs.Bpm / 2 * 100 + 0.5) / 100); });
            _double = B(irow, () => { if (Songs != null) Songs.SetBpm(Math.Floor(Songs.Bpm * 2 * 100 + 0.5) / 100); });
            _tap = OK.Button(irow, "", null, true, 1.5f);
            _tap.gameObject.AddComponent<TapDown>().Down = () => { _ctx.Click(); Songs?.Tap(); };
            _infoRow.SetActive(false);

            var map = OK.Col(overlay, "MusicMapRow", 0.4f, TextAnchor.UpperCenter, false); _mapRow = map.gameObject;
            var imgRt = OK.Rect(map, "Map");
            OK.Le(imgRt, 40f, 1.2f, 0, 0);
            _tex = new Texture2D(MapW, MapH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "MusicMap" };
            _px = new Color32[MapW * MapH];
            var raw = imgRt.gameObject.AddComponent<RawImage>(); raw.texture = _tex; raw.raycastTarget = false;
            _legend = OK.Label(map, "", 1.1f, OrigColors.Muted);
            _mapRow.SetActive(false);
        }

        void PickFolder()
        {
            if (Songs == null || !OwnSongs.Supported) return;
            Songs.PickFolder(Loc.T("songs.prompt"));
        }

        void OnBpmEdited(string s)
        {
            if (Songs == null) return;
            if (double.TryParse((s ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) Songs.SetBpm(v);
            Refresh();
        }

        /// <summary>renderMusic + drawMusicMap: call while the settings overlay is visible.</summary>
        public void Refresh()
        {
            var m = Songs;
            bool supported = OwnSongs.Supported && m != null;
            bool has = m != null && m.Count > 0;
            OK.SetText(_pick.Label, Loc.T(has ? "set.songs.other" : "set.songs"));
            OK.SetText(_next.Label, Loc.T("set.songs.next")); OK.SetText(_off.Label, Loc.T("set.songs.off"));
            OK.SetActive(_next.gameObject, has);
            OK.SetActive(_off.gameObject, has || (m != null && m.Active));
            OK.SetText(_note, supported ? "" : Loc.T("songs.web"));
            OK.SetActive(_note.gameObject, !supported);
            OK.SetText(_half.Label, "÷2"); OK.SetText(_double.Label, "×2"); OK.SetText(_tap.Label, "Tap");
            if (m == null) return;
            bool status = m.Status != OwnSongStatus.None;
            OK.SetActive(_infoRow, has || status);
            OK.SetText(_now, SongsText.Now(m));
            if (!_bpm.isFocused) { var t = m.Active ? m.Bpm.ToString("0.###", CultureInfo.InvariantCulture) : ""; if (_bpm.text != t) _bpm.SetTextWithoutNotify(t); }

            SongPart[] kinds = null; double bar = 0;
            bool show = Settings.TestMode && _ctx.Music != null && _ctx.Music.Timeline(out kinds, out bar);
            OK.SetActive(_mapRow, show);
            if (show) DrawMap(kinds, bar);
        }

        void DrawMap(SongPart[] kinds, double bar)
        {
            var bg = new Color32(0x17, 0x16, 0x1b, 255);
            for (int i = 0; i < _px.Length; i++) _px[i] = bg;
            double w = (double)MapW / kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
            {
                int x0 = (int)Math.Floor(i * w), x1 = Math.Min(MapW, x0 + (int)Math.Ceiling(w));
                var c = MapColors[(int)kinds[i]];
                for (int y = 2; y < MapH - 2; y++) for (int x = x0; x < x1; x++) _px[y * MapW + x] = c;
            }
            int mx = (int)Math.Max(0, Math.Min(MapW - 2, Math.Floor(bar * w + 0.5)));
            for (int y = 0; y < MapH; y++) { _px[y * MapW + mx] = Color.white; _px[y * MapW + mx + 1] = Color.white; }
            _tex.SetPixels32(_px); _tex.Apply(false);
            string L(int k, string key) => OK.Tint("■", MapColors[k]) + " " + Loc.T(key);
            OK.SetText(_legend, L(0, "songs.map.normal") + "  " + L(1, "songs.map.breakdown") + "  " + L(2, "songs.map.buildup") + "  " + L(3, "songs.map.drop"));
        }
    }

    /// <summary>The "Eigene Songs wählen" row of the start screen (#start-songs-row): the button and the status / "N Songs gewählt" text.</summary>
    public sealed class StartSongsRow
    {
        UiContext _ctx;
        OrigButton _btn;
        TextMeshProUGUI _text;

        public void Build(UiContext ctx, Transform row)
        {
            _ctx = ctx;
            _btn = OK.Button(row, "", () => { ctx.Click(); if (ctx.Songs != null && OwnSongs.Supported) ctx.Songs.PickFolder(Loc.T("songs.prompt")); }, true, 1.5f);
            _text = OK.Label(row, "", 1.3f, OrigColors.Muted, false, TextAlignmentOptions.Left);
            if (!OwnSongs.Supported || ctx.Songs == null) _btn.SetDisabled(true);
        }

        public void Refresh()
        {
            var m = _ctx.Songs;
            OK.SetText(_btn.Label, Loc.T("ui.songs.pick"));
            if (!OwnSongs.Supported || m == null) { OK.SetText(_text, Loc.T("songs.web")); return; }
            bool has = m.Count > 0, status = m.Status != OwnSongStatus.None;
            if (has || status)
            {
                OK.SetText(_text, status ? SongsText.Status(m) : Loc.T("songs.chosen", m.Count));
                _text.color = status ? OrigColors.Muted : OrigColors.Green;
            }
        }
    }

    /// <summary>The texts of the own-songs status (the original's German strings, English translation in strings.csv).</summary>
    public static class SongsText
    {
        public static string Status(OwnSongs m)
        {
            switch (m.Status)
            {
                case OwnSongStatus.Loading: return Loc.T("songs.status.loading");
                case OwnSongStatus.DetectBpm: return Loc.T("songs.status.bpm");
                case OwnSongStatus.DetectDrops: return Loc.T("songs.status.drops");
                case OwnSongStatus.CannotPlay: return Loc.T("songs.status.cannot", m.StatusFile);
                case OwnSongStatus.NoFiles: return Loc.T("songs.status.none");
                case OwnSongStatus.EmptyFolder: return Loc.T("songs.status.empty");
                default: return "";
            }
        }

        /// <summary>#music-now: "name · status" while working, else "♪ name (N Songs) · läuft mit T BPM" / "Original-Tempo".</summary>
        public static string Now(OwnSongs m)
        {
            var s = Status(m);
            if (s.Length > 0) return (m.Name.Length > 0 ? m.Name + " · " : "") + s;
            return Loc.T(m.TargetBpm > 0 ? "songs.now" : "songs.now.orig", m.Name, m.Count, Math.Round(m.TargetBpm));
        }
    }
}

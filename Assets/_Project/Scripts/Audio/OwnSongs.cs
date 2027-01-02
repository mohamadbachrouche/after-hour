using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AfterHour.Art.Original;
using UnityEngine;
using UnityEngine.Networking;

namespace AfterHour.Audio
{
    /// <summary>What the status line of the own-songs UI says (the original's <c>song.status</c> strings).</summary>
    public enum OwnSongStatus { None, Loading, DetectBpm, DetectDrops, CannotPlay, NoFiles, EmptyFolder }

    /// <summary>
    /// Philipp's "eigene Songs" feature (ClubAudio.Music in After_Hour.html, L1252-1560): the player picks a folder of songs, they play in
    /// random order (never the same twice in a row) instead of the club tracks, the BPM and the breakdown / build-up / drop map are
    /// detected (<see cref="OwnSongsAnalysis"/>), the song runs at the run tempo (faster or slower), and the light show follows its
    /// detected sections through the same <see cref="MusicPos"/> as the rendered tracks. BPM can be corrected (field, ÷2, ×2, Tap).
    /// Nothing is persisted (like the original). Desktop picks the folder through the OS dialog (osascript / PowerShell) or falls back to
    /// "&lt;Music&gt;/AfterHour Songs"; WebGL has no file access (<see cref="Supported"/> = false). Presentation only: never touches the
    /// simulation. Unity cannot time-stretch without changing the pitch, so a tempo change also shifts the pitch (the original keeps it).
    /// </summary>
    public sealed class OwnSongs : MonoBehaviour
    {
        /// <summary>Command line flag: scan this folder at start and play from it (automation / tests).</summary>
        public const string DirFlag = "-afterhourOwnSongsDir";
        /// <summary>songBus 1.4 x master level 0.45 (the rendered club tracks already carry the 0.45, so their source volume is 1).</summary>
        public const float SourceGain = 1.4f * 0.45f;
        public const float ClubLowpassHz = 4800f;
        const int PartIdStride = 100000;
        const double SyncEvery = 2.0, SyncTolerance = 0.04;

        static readonly string[] Extensions = { ".mp3", ".wav", ".ogg", ".oga", ".m4a", ".aac", ".flac", ".opus", ".webm" };

        /// <summary>False where the player cannot read user files (WebGL): the UI keeps its buttons disabled and shows a note.</summary>
        public static bool Supported => Application.platform != RuntimePlatform.WebGLPlayer;
        public static bool IsAudioFile(string path)
        {
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name) || name.StartsWith(".")) return false;   // macOS resource forks (._song.mp3)
            var ext = Path.GetExtension(name).ToLowerInvariant();
            return Array.IndexOf(Extensions, ext) >= 0;
        }

        // ---------------------------------------------------------------- state
        public event Action Changed;
        /// <summary>Raised with the song count when a folder with songs was chosen (the shell switches the music on, like setMusic(true)).</summary>
        public event Action<int> FilesChosen;

        public bool Active { get; private set; }
        /// <summary>Counts the songs that started playing (lets the clock restart its beat counter).</summary>
        public int SongSerial => _serial;
        public int Count => _files.Count;
        public string Name { get; private set; } = "";
        public OwnSongStatus Status { get; private set; }
        /// <summary>File name of the song that cannot be played (status CannotPlay).</summary>
        public string StatusFile { get; private set; } = "";
        /// <summary>Detected / corrected tempo of the song (the BPM field).</summary>
        public double Bpm => _bpm;
        /// <summary>The tempo folded into the run tempo's range: the game tempo of Original Tempo and the lights' beat.</summary>
        public double BeatBpm { get; private set; }
        /// <summary>Playback rate (run tempo / beat tempo, 1 in Original Tempo).</summary>
        public double Rate => _rate;
        /// <summary>The run tempo the song fits (0 = Original Tempo: unchanged).</summary>
        public double TargetBpm => _orig ? 0 : _runBpm;
        public bool OriginalTempo => _orig;
        /// <summary>Source volume multiplier (music volume x duck, set by the <see cref="MusicPlayer"/> every frame).</summary>
        public float Volume { get; set; } = 1f;
        public SongSections Sections => _a != null ? _a.Sections : null;
        /// <summary>Length of the playing song in seconds (clip time).</summary>
        public double SongLength => _clip != null ? _clip.length : 0;

        readonly List<string> _files = new List<string>();
        readonly List<string> _queue = new List<string>();
        readonly List<double> _taps = new List<double>();
        readonly System.Random _rng = new System.Random();
        string _file;
        AudioSource _src;
        AudioClip _clip;
        SongAnalysis _a;
        double _bpm, _phase, _rate = 1, _t0, _runBpm = 150;
        bool _orig, _awaitFill, _picking, _pickDone;
        string _pickPath;
        int _token, _serial, _stage;
        float _nextSync;
        Coroutine _co;
        readonly object _lock = new object();

        void Awake()
        {
            var go = new GameObject("OwnSong");
            go.transform.SetParent(transform, false);
            _src = go.AddComponent<AudioSource>();
            _src.playOnAwake = false; _src.spatialBlend = 0f; _src.loop = false; _src.volume = 0f;
            var lp = go.AddComponent<AudioLowPassFilter>();   // clubLp: lowpass 4.8 kHz on all music (dark club)
            lp.cutoffFrequency = ClubLowpassHz; lp.lowpassResonanceQ = 1f;
        }

        void Start()
        {
            if (!Supported) return;
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == DirFlag) { SetFolder(a[i + 1]); break; }
        }

        void Notify() { Changed?.Invoke(); }

        // ---------------------------------------------------------------- choosing songs

        /// <summary>Scans a folder (recursively) for songs and starts playing them in random order. Returns the number of songs found.</summary>
        public int SetFolder(string dir)
        {
            var list = new List<string>();
            Scan(dir, list, 0);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return SetFiles(list);
        }

        static void Scan(string dir, List<string> into, int depth)
        {
            if (depth > 8 || into.Count >= 2000) return;
            try
            {
                foreach (var f in Directory.GetFiles(dir)) if (IsAudioFile(f)) into.Add(f);
                foreach (var d in Directory.GetDirectories(dir)) { if (!Path.GetFileName(d).StartsWith(".")) Scan(d, into, depth + 1); }
            }
            catch (UnauthorizedAccessException e) { Debug.LogWarning("[AfterHour] OwnSongs: skipped unreadable folder " + dir + ": " + e.Message); }
            catch (IOException e) { Debug.LogWarning("[AfterHour] OwnSongs: skipped unreadable folder " + dir + ": " + e.Message); }
        }

        /// <summary>Music.setFiles: keeps the audio files, shuffles and starts the first one. Returns the count.</summary>
        public int SetFiles(IEnumerable<string> list)
        {
            _files.Clear(); _queue.Clear();
            foreach (var f in list) if (IsAudioFile(f)) _files.Add(f);
            _awaitFill = false;
            if (_files.Count == 0) { Status = OwnSongStatus.NoFiles; Notify(); return 0; }
            Status = OwnSongStatus.None;
            FilesChosen?.Invoke(_files.Count);
            PlayNext();
            return _files.Count;
        }

        /// <summary>
        /// "Songs wählen": the OS folder dialog on macOS / Windows (run on a worker thread, the result is picked up in Update), elsewhere the
        /// fixed folder "&lt;Music&gt;/AfterHour Songs" which is created and opened for the user.
        /// </summary>
        public void PickFolder(string prompt)
        {
            if (!Supported) return;
#if (UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN) && !UNITY_EDITOR
            if (_picking) return;
            _picking = true; _pickDone = false;
            var t = new Thread(() => { var r = RunChooser(prompt); lock (_lock) { _pickPath = r; _pickDone = true; } }) { IsBackground = true };
            t.Start();
#else
            UseFixedFolder();
#endif
        }

        /// <summary>The fixed fallback folder "&lt;Music&gt;/AfterHour Songs".</summary>
        public static string FixedFolder()
        {
            var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            if (string.IsNullOrEmpty(music)) music = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Music");
            return Path.Combine(music, "AfterHour Songs");
        }

        /// <summary>Fallback chooser: create the folder, open it in Finder / Explorer and scan it; scans again when the game regains focus.</summary>
        public void UseFixedFolder()
        {
            var dir = FixedFolder();
            try { Directory.CreateDirectory(dir); } catch (Exception e) { Debug.LogWarning("[AfterHour] OwnSongs: cannot create " + dir + ": " + e.Message); return; }
            int n = SetFolder(dir);
            if (n == 0)
            {
                Status = OwnSongStatus.EmptyFolder; Notify();
                _awaitFill = true;
                try { Application.OpenURL(new Uri(dir).AbsoluteUri); }
                catch (Exception e) { Debug.LogWarning("[AfterHour] OwnSongs: cannot open " + dir + ": " + e.Message); }
            }
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus && _awaitFill && _files.Count == 0) { var dir = FixedFolder(); if (Directory.Exists(dir)) SetFolder(dir); }
        }

        // returns the chosen path, null when the user cancelled, "" when the dialog is not available
        static string RunChooser(string prompt)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8 };
#if UNITY_STANDALONE_OSX
                psi.FileName = "/usr/bin/osascript";
                psi.ArgumentList.Add("-e");
                psi.ArgumentList.Add("POSIX path of (choose folder with prompt \"" + (prompt ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\")");
#else
                psi.FileName = "powershell.exe";
                psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-STA"); psi.ArgumentList.Add("-Command");
                psi.ArgumentList.Add("[Console]::OutputEncoding=[Text.Encoding]::UTF8; Add-Type -AssemblyName System.Windows.Forms; $d=New-Object System.Windows.Forms.FolderBrowserDialog; $d.Description='" + (prompt ?? "").Replace("'", "''") + "'; if($d.ShowDialog() -eq 'OK'){ $d.SelectedPath }");
#endif
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    var o = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit();
                    return o.Length > 0 ? o : null;   // empty output = cancelled
                }
            }
            catch (Exception e) { Debug.LogWarning("[AfterHour] OwnSongs: folder dialog not available: " + e.Message); return ""; }
        }

        // ---------------------------------------------------------------- controls

        public void Next() { if (_files.Count > 0) PlayNext(); }

        /// <summary>"Eigene Musik aus": forget the songs, stop playing, the club tracks take over again.</summary>
        public void Stop()
        {
            _token++;
            if (_co != null) { StopCoroutine(_co); _co = null; }
            Active = false; _files.Clear(); _queue.Clear(); Name = ""; Status = OwnSongStatus.None; _awaitFill = false;
            StopSource();
            Notify();
        }

        /// <summary>Music.setBpm: a corrected tempo from the field / ÷2 / ×2 (40-250).</summary>
        public void SetBpm(double v)
        {
            if (!(v >= 40 && v <= 250)) return;
            _bpm = v; FitRate(); Notify();
        }

        /// <summary>
        /// Music.tap: from 4 taps within 3 s each the BPM follows the tap interval; the last tap always sets the beat phase.
        /// <paramref name="now"/> is the audio clock (<see cref="AudioSettings.dspTime"/>).
        /// </summary>
        public void Tap(double now)
        {
            if (!Active) return;
            _taps.RemoveAll(x => now - x >= 3);
            _taps.Add(now);
            if (_taps.Count >= 2)
            {
                double iv = (_taps[_taps.Count - 1] - _taps[0]) / (_taps.Count - 1);
                if (_taps.Count >= 4) { _bpm = Math.Floor(60 / (iv * _rate) * 10 + 0.5) / 10; FitRate(); }
            }
            _phase = SongTime(now) % (60 / BeatBpm);
            Notify();
        }

        public void Tap() { Tap(AudioSettings.dspTime); }

        /// <summary>
        /// setTempo: the run tempo (difficulty BPM, 100-200) or Original Tempo. The song plays at the run tempo (pitch follows in Unity),
        /// folded by powers of two when the detected tempo is half or double.
        /// </summary>
        public void SetRunTempo(bool original, double bpm)
        {
            if (!(bpm >= 100 && bpm <= 200)) return;
            if (original == _orig && bpm == _runBpm) return;
            _orig = original; _runBpm = bpm;
            if (Active) FitRate();
            Notify();
        }

        void FitRate()
        {
            if (_bpm < 40) return;
            double newRate;
            BeatBpm = OwnSongsAnalysis.FitRate(_bpm, _runBpm, _orig, out newRate);
            if (_src != null && _clip != null && Active)
            {
                double dsp = AudioSettings.dspTime, t = SongTime(dsp);   // keep the position in the song
                _rate = newRate; _src.pitch = (float)newRate; _t0 = dsp - t / newRate;
            }
            else _rate = newRate;
        }

        // ---------------------------------------------------------------- playing

        void PlayNext()
        {
            if (_files.Count == 0) return;
            int my = ++_token;
            if (_queue.Count == 0) Shuffle(_file);
            _file = _queue[0]; _queue.RemoveAt(0);
            Name = Path.GetFileNameWithoutExtension(_file);
            Status = OwnSongStatus.Loading; Notify();
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(Play(_file, my));
        }

        void Shuffle(string avoid)
        {
            var q = new List<string>(_files);
            for (int i = q.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); var t = q[i]; q[i] = q[j]; q[j] = t; }
            if (q.Count > 1 && q[0] == avoid) { var f = q[0]; q.RemoveAt(0); q.Add(f); }
            _queue.Clear(); _queue.AddRange(q);
        }

        static AudioType TypeFor(string file)
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".mp3": return AudioType.MPEG;
                case ".wav": return AudioType.WAV;
                case ".ogg": case ".oga": return AudioType.OGGVORBIS;
                default: return AudioType.UNKNOWN;
            }
        }

        IEnumerator Play(string file, int my)
        {
            AudioClip clip = null;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, TypeFor(file)))
            {
                yield return req.SendWebRequest();
                if (my != _token) yield break;
                if (req.result == UnityWebRequest.Result.Success) clip = DownloadHandlerAudioClip.GetContent(req);
            }
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            while (clip != null && clip.loadState == AudioDataLoadState.Loading) { yield return null; if (my != _token) yield break; }
            float[] data = null;
            if (clip != null && clip.loadState == AudioDataLoadState.Loaded && clip.samples > 0)
            {
                data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0)) data = null;
            }
            if (data == null) { if (clip != null) Destroy(clip); yield return Fail(file, my); yield break; }

            int ch = clip.channels, sr = clip.frequency;
            Status = OwnSongStatus.DetectBpm; _stage = 1; Notify();
            double fallback = _runBpm;
            var task = Task.Run(() => OwnSongsAnalysis.Analyze(data, ch, sr, fallback, s => _stage = s));   // heavy maths off the main thread
            while (!task.IsCompleted)
            {
                if (my != _token) { Destroy(clip); yield break; }
                if (_stage >= 2 && Status == OwnSongStatus.DetectBpm) { Status = OwnSongStatus.DetectDrops; Notify(); }
                yield return null;
            }
            if (my != _token) { Destroy(clip); yield break; }
            if (task.IsFaulted || task.Result == null) { Destroy(clip); yield return Fail(file, my); yield break; }

            StopSource();
            _a = task.Result;
            _clip = clip; _serial++;
            _bpm = _a.Bpm; _phase = _a.Phase; _taps.Clear();
            Active = true;
            FitRate();
            double start = AudioSettings.dspTime + 0.1;
            _src.clip = clip; _src.pitch = (float)_rate; _src.time = 0f;
            _src.PlayScheduled(start);
            _t0 = start; _nextSync = Time.realtimeSinceStartup + 1.5f;
            Status = OwnSongStatus.None;
            Debug.Log($"[AfterHour] OwnSongs: playing '{Name}' bpm={_bpm:F2} beat={BeatBpm:F2} rate={_rate:F3} phase={_phase:F3} bars={(_a.Sections != null ? _a.Sections.N : 0)} drops={(_a.Sections != null ? _a.Sections.Drops.Count : 0)}");
            Notify();
        }

        IEnumerator Fail(string file, int my)
        {
            Status = OwnSongStatus.CannotPlay; StatusFile = Path.GetFileName(file);
            _files.Remove(file);
            Debug.LogWarning("[AfterHour] OwnSongs: cannot play " + file);
            Notify();
            yield return new WaitForSecondsRealtime(0.8f);
            if (my == _token) PlayNext();
        }

        void StopSource()
        {
            if (_src != null) { _src.Stop(); _src.clip = null; }
            if (_clip != null) { Destroy(_clip); _clip = null; }
            Active = false; _a = null;
        }

        /// <summary>songTime(): seconds in the song, from the audio clock (resynced to the source every 2 s).</summary>
        public double SongTime(double dsp) => (dsp - _t0) * _rate;

        void Update()
        {
            if (_picking)
            {
                bool done; string path;
                lock (_lock) { done = _pickDone; path = _pickPath; }
                if (done)
                {
                    _picking = false; _pickDone = false;
                    if (path == "") UseFixedFolder();            // no OS dialog available
                    else if (!string.IsNullOrEmpty(path)) SetFolder(path);
                }
            }
            if (_src != null) _src.volume = Volume * SourceGain;
            if (!Active || _clip == null) return;
            double dsp = AudioSettings.dspTime, t = SongTime(dsp);
            if (Time.realtimeSinceStartup >= _nextSync && t > 0.5)
            {
                _nextSync = Time.realtimeSinceStartup + (float)SyncEvery;
                if (_src.isPlaying)
                {
                    double d = _src.time - t;
                    if (Math.Abs(d) > SyncTolerance) _t0 -= d / _rate;
                }
            }
            if (t >= _clip.length - 0.05 && _co != null && Status == OwnSongStatus.None) PlayNext();   // el.onended: next song
        }

        // ---------------------------------------------------------------- what the lights and the map see

        /// <summary>The song's position for the light show: beat from the (tap-adjustable) phase, part from the analysis (ClubAudio.beatPosition + Music.section()).</summary>
        public MusicPos Sample(double dsp)
        {
            if (!Active) return default;
            double t = SongTime(dsp);
            double beat = Math.Max(0.0, (t - _phase) * BeatBpm / 60.0);
            var s = OwnSongsAnalysis.SectionAt(_a != null ? _a.Sections : null, t);
            string kind = OwnSongsAnalysis.KindName(s.Kind);
            int baseId = _serial * PartIdStride;
            var p = new MusicPos
            {
                Running = true, Bpm = (int)Math.Round(BeatBpm), Seconds = Math.Max(0.0, t), Beat = beat, Step = (long)Math.Floor(beat * 4.0),
                PartKind = kind, PartName = kind, PartId = baseId, PartProgress = 0f, PartBeats = 4,
            };
            switch (s.Kind)
            {
                case SongPart.Buildup:
                    p.PartId = baseId + s.BuId; p.PartProgress = s.Prog; p.PartBeats = Math.Max(1, _a.Sections.BuLen[s.Bar] * 4);
                    break;
                case SongPart.Drop:
                    p.PartId = baseId + s.Bar;                                   // dropId: only the first beat of a drop start counts (progress*beats < 1)
                    p.PartProgress = s.DropId >= 0 ? (float)s.BarFraction : 1f;
                    break;
            }
            return p;
        }

        /// <summary>Music.timeline(): per-bar kinds and the current (fractional) bar of the song, for the music map.</summary>
        public bool Timeline(out SongPart[] kinds, out double bar)
        {
            kinds = null; bar = 0;
            var sec = _a != null ? _a.Sections : null;
            if (!Active || sec == null || sec.N == 0) return false;
            kinds = sec.Kind;
            bar = (SongTime(AudioSettings.dspTime) - sec.Phase) / (60.0 / sec.Bpm) / 4;
            return true;
        }

        /// <summary>One line for the audio probe log.</summary>
        public string DebugLine()
        {
            if (!Active) return "own=off";
            var s = OwnSongsAnalysis.SectionAt(Sections, SongTime(AudioSettings.dspTime));
            return $"own='{Name}' bpm={_bpm:F2} beatBpm={BeatBpm:F2} rate={_rate:F3} t={SongTime(AudioSettings.dspTime):F1}s part={OwnSongsAnalysis.KindName(s.Kind)} vol={_src.volume:F2}";
        }
    }
}

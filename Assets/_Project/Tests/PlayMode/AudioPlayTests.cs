using System.Collections;
using AfterHour.Audio;
using AfterHour.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AfterHour.Tests.PlayMode
{
    /// <summary>
    /// The audio layer in a live arena, the way ClubAudio behaves: silent title, music starts with the first run
    /// (track of the run's tempo), duck 0.12/0.45 in the intermission, no change when paused or on game over, mute keeps
    /// the track and clock running, and the SFX call sites (whirl, Subwoofer vs blast, win vs waveclear).
    /// </summary>
    public class AudioPlayTests
    {
        Arena _arena;
        AudioDirector _audio;
        float _music, _sfx; bool _on;

        [SetUp]
        public void SetUp()
        {
            _music = AudioPrefs.MusicVolume; _sfx = AudioPrefs.SfxVolume; _on = AudioPrefs.MusicOn;
            AudioPrefs.SetMusicVolume(1f); AudioPrefs.SetSfxVolume(0.35f); AudioPrefs.SetMusicOn(true); AudioPrefs.SetOriginalTempo(false);
            var go = new GameObject("TestArena");
            _arena = go.AddComponent<Arena>();
            _arena.AutoTick = false;
            _arena.Initialise(GameConfig.LoadFromFolder("Assets/_Project/Config"), 3);
            _audio = new GameObject("Audio").AddComponent<AudioDirector>();
            _audio.Bind(_arena);
        }

        [TearDown]
        public void TearDown()
        {
            if (_audio != null) Object.Destroy(_audio.gameObject);
            if (_arena != null) Object.Destroy(_arena.gameObject);
            AudioPrefs.SetMusicVolume(_music); AudioPrefs.SetSfxVolume(_sfx); AudioPrefs.SetMusicOn(_on); AudioPrefs.SetOriginalTempo(false);
        }

        [UnityTest]
        public IEnumerator MusicFollowsTheRunLikeClubAudio()
        {
            yield return null;
            Assert.IsFalse(_audio.Music.Playing, "the title screen is silent");
            Assert.IsFalse(_audio.SampleMusic().Running);

            _arena.Run.BpmPreset = 150;
            _arena.SetPhase(RunPhase.Playing);
            yield return null;
            Assert.IsTrue(_audio.Music.Playing);
            Assert.AreEqual(150, _audio.Music.CurrentBpm, "difficulty 150 plays the Acid track");
            var p = _audio.SampleMusic();
            Assert.IsTrue(p.Running); Assert.AreEqual(150, p.Bpm); Assert.AreEqual("normal", p.PartKind); Assert.AreEqual("Groove", p.PartName);
            Assert.AreEqual(1f, _audio.Music.Level, 1e-3f, "wave level at music volume 100 %");

            _arena.SetPhase(RunPhase.Intermission);                      // enterIntermission: duck(true)
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(MusicPlayer.DuckedVolume, _audio.Music.Level, 0.01f, "intermission 0.12 vs wave 0.45");
            _arena.SetPhase(RunPhase.Shop);                              // shop / chest / level-up stay inside the intermission
            yield return null;
            Assert.AreEqual(MusicPlayer.DuckedVolume, _audio.Music.Level, 0.01f);

            _arena.SetPhase(RunPhase.Playing);                           // startWave: duck(false)
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(1f, _audio.Music.Level, 0.01f);

            _arena.SetPhase(RunPhase.Paused);                            // pause neither ducks nor stops the music
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(1f, _audio.Music.Level, 0.01f);
            Assert.IsTrue(_audio.SampleMusic().Running);
            _arena.SetPhase(RunPhase.Playing);

            _arena.SetPhase(RunPhase.GameOver);                          // nor does game over (the scratch stop of the 3D version is gone)
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(_audio.Music.Playing);
            Assert.AreEqual(1f, _audio.Music.Level, 0.01f);
            _arena.SetPhase(RunPhase.Title);
            Assert.IsTrue(_audio.SampleMusic().Running, "after a quit to the title the track keeps playing until the next start");
        }

        [UnityTest]
        public IEnumerator MuteSilencesButKeepsTheTrackAndClockRunning()
        {
            _arena.Run.BpmPreset = 130;
            _arena.SetPhase(RunPhase.Playing);
            yield return null;
            Assert.AreEqual(130, _audio.Music.CurrentBpm);
            AudioPrefs.SetMusicOn(false);                                // M key
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(0f, _audio.Music.Level, 0.01f);
            Assert.IsTrue(_audio.Music.Playing);
            Assert.IsTrue(_audio.SampleMusic().Running, "the beat clock keeps running while muted (lights stay in time)");
            AudioPrefs.SetMusicOn(true);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(1f, _audio.Music.Level, 0.01f);
        }

        [UnityTest]
        public IEnumerator SameFixedTempoKeepsPlayingOnTheNextRun()
        {
            _arena.Run.BpmPreset = 160;
            _arena.SetPhase(RunPhase.Playing);
            yield return null;
            double s0 = _audio.SampleMusic().Seconds;
            _arena.SetPhase(RunPhase.GameOver); _arena.SetPhase(RunPhase.Title);
            yield return new WaitForSecondsRealtime(0.3f);
            _arena.SetPhase(RunPhase.Playing);                           // setTempo(160) while 160 plays: returns early, music carries on
            yield return null;
            Assert.AreEqual(160, _audio.Music.CurrentBpm);
            Assert.GreaterOrEqual(_audio.SampleMusic().Seconds, s0, "the track was not restarted");
            _arena.SetPhase(RunPhase.Title);
            _arena.Run.BpmPreset = 130;
            _arena.SetPhase(RunPhase.Playing);                           // another tempo: new track
            yield return null;
            Assert.AreEqual(130, _audio.Music.CurrentBpm);
        }

        [UnityTest]
        public IEnumerator OriginalTempoPicksARandomTrack()
        {
            AudioPrefs.SetOriginalTempo(true);
            int bpm = _audio.Music.PrepareRun(true, 140);
            Assert.Contains(bpm, AudioLibrary.TrackBpms);
            _arena.SetPhase(RunPhase.Playing);
            yield return null;
            Assert.IsTrue(_audio.Music.OriginalTempo);
            Assert.AreEqual(bpm, _audio.Music.CurrentBpm, "the run starts on the track that was picked for it");
        }

        [UnityTest]
        public IEnumerator SfxCallSitesAreLikeTheOriginals()
        {
            _arena.SetPhase(RunPhase.Playing);
            yield return null;
            var ev = _arena.Events;
            int n0 = _audio.PlayCount;
            ev.RaiseCue(Cue.PistolShot, Vector2.zero);
            Assert.AreEqual(n0 + 1, _audio.PlayCount, "pistol plays at once");

            // Combat.Blast raises the Subwoofer cue and then BlastStarted at the same centre: silent in the original
            n0 = _audio.PlayCount;
            ev.RaiseCue(Cue.Subwoofer, new Vector2(100, 80)); ev.RaiseBlast(new Vector2(100, 80), 55f, 0.26f, false, "sub");
            yield return null;
            Assert.AreEqual(n0, _audio.PlayCount, "a blast's own Subwoofer cue is silent");
            ev.RaiseCue(Cue.Subwoofer, new Vector2(100, 80));            // the wave shot / Subwoofer ability: waveshot
            yield return null;
            Assert.AreEqual(n0 + 1, _audio.PlayCount, "wave shot plays waveshot");

            n0 = _audio.PlayCount;                                       // katana / whirl is decided by the AttackFx that follows
            ev.RaiseCue(Cue.KatanaSlash, Vector2.zero); ev.RaiseAttackFx("katana_whirl", Vector2.zero, Vector2.right);
            yield return null;
            Assert.AreEqual(n0 + 1, _audio.PlayCount, "one sound per swing");

            n0 = _audio.PlayCount;                                       // ChestOpen plays 'buy'; levelup / boss intro / phase2 / regen are silent
            foreach (var c in new[] { Cue.LevelUp, Cue.BossIntro, Cue.BossPhase, Cue.PickupHeal }) ev.RaiseCue(c, Vector2.zero);
            ev.RaiseBossPhase(2);
            Assert.AreEqual(n0, _audio.PlayCount, "silent in the original");
            ev.RaiseCue(Cue.ChestOpen, Vector2.zero);
            Assert.AreEqual(n0 + 1, _audio.PlayCount);

            n0 = _audio.PlayCount;
            ev.RaiseLevelUp(2);                                          // gainXp: 'second' on every level-up
            Assert.AreEqual(n0 + 1, _audio.PlayCount);

            // win: 'win' only, no waveclear; endless continue: waveclear
            n0 = _audio.PlayCount;
            _arena.SetPhase(RunPhase.Win);
            ev.RaiseCue(Cue.WaveClear, Vector2.zero);
            Assert.AreEqual(n0 + 1, _audio.PlayCount, "win plays win, not waveclear");
            _arena.Run.Endless = true;
            ev.RaiseCue(Cue.WaveClear, Vector2.zero);
            Assert.AreEqual(n0 + 2, _audio.PlayCount, "continue endless plays waveclear");
        }

        /// <summary>The shell hands the light show the playing track's position (OriginalStage.Music) once a run has started.</summary>
        [UnityTest]
        public IEnumerator ShellWiresTheMusicPositionIntoTheLights()
        {
            var go = new GameObject("GameRoot");
            var root = go.AddComponent<AfterHour.UI.GameRoot>();
            root.Autoplay = true; root.Seed = 5;
            yield return null;
            var stage = root.Art.GetComponentInChildren<AfterHour.Art.Original.OriginalStage>();
            Assert.IsNotNull(stage, "Original stage");
            Assert.IsNotNull(stage.Music, "OriginalStage.Music is wired");
            yield return new WaitForSecondsRealtime(1f);
            var m = stage.MusicNow;
            Assert.IsTrue(m.Running, "music is running during the autoplay run");
            Assert.AreEqual(root.Audio.Music.CurrentBpm, m.Bpm);
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator SfxVolumeZeroIsSilent()
        {
            yield return null;
            AudioPrefs.SetSfxVolume(0f);
            int n0 = _audio.PlayCount;
            _arena.Events.RaiseCue(Cue.PistolShot, Vector2.zero);
            Assert.AreEqual(n0, _audio.PlayCount, "SFX.setEnabled(false) at volume 0");
        }
    }
}

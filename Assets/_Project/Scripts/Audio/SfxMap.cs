using AfterHour.Core;

namespace AfterHour.Audio
{
    /// <summary>
    /// Table of every sound effect (id, level, rate limit, voice limit) and the mapping from the Core
    /// <see cref="Cue"/> enum to a sound id. Pure data, no Unity objects, so tests can check that every mapped id has
    /// a file. Sounds of Philipp's web game (<c>Orig</c>) are his rendered files (Audio/Original/Sfx, rendered at user
    /// volume 100 %): they play at Gain 1 times the user volume (default 35 %), centred, unpitched, with his MIN_GAP rate
    /// limits. The few sounds that exist only in the Unity port keep their own files, a little pitch/pan variation and a
    /// Gain that level-matches them to a similar original sound.
    /// </summary>
    public static class SfxMap
    {
        public struct Def
        {
            public string Id; public float Gain; public int MinGapMs; public int Voices;
            /// <summary>True for a sound of the web game (rendered original); false for a Unity-only sound.</summary>
            public bool Orig;
            /// <summary>Random pitch spread (+-) per play: only where the original randomises (shatter, petrify) and for Unity-only sounds.</summary>
            public float Jitter;
            public Def(string id, float gain, int gap, int voices, bool orig, float jitter) { Id = id; Gain = gain; MinGapMs = gap; Voices = voices; Orig = orig; Jitter = jitter; }
        }

        const int V = 8;                 // the original lets every sound overlap freely (new nodes per call)
        const float Rand = 0.06f;        // shatter / petrify draw random grain pitches in the original
        const float UnityJitter = 0.05f; // Unity-only sounds: the old +-5 % pitch variation

        // MIN_GAP of the original (SFX.play): hit 40, crit 40, bosshit 60, dust 50, pfand 35, shatter 60, throw 80, pistol 30; everything else 0
        static Def O(string id, int gap = 0, float jitter = 0f) => new Def(id, 1f, gap, V, true, jitter);
        static Def U(string id, float gain, int gap, int voices) => new Def(id, gain, gap, voices, false, UnityJitter);

        public static readonly Def[] Defs =
        {
            O("pistol", 30), O("katana"), O("waveshot"), O("dash"), O("ultready"), O("ult"),
            O("shatter", 60, Rand), O("whirl"), O("hit", 40), O("crit", 40), O("bosshit", 60), O("dust", 50),
            O("hurt"), O("switch"), O("pfand", 35), O("buy"), O("reroll"), O("nomoney"),
            O("throw", 80), O("wavestart"), O("waveclear"), O("coffin"), O("disc"), O("bass"),
            O("scratch"), O("crowd"), O("phase2"), O("flee"), O("petrify", 0, Rand), O("second"),
            O("gameover"), O("win"), O("ui"),
            // Unity-only sounds (no counterpart in the web game), level-matched (active RMS) to a similar original sound
            U("partner_shot", 0.061f, 60, 3),     // ~ pistol
            U("partner_down", 0.059f, 0, 1),      // ~ hurt
            U("partner_respawn", 0.064f, 0, 1),   // ~ ultready
            U("elite_spawn", 0.10f, 100, 2),      // ~ waveclear
            U("shield_break", 0.068f, 60, 2),     // ~ bosshit
            U("split", 0.062f, 60, 3),            // ~ dust
            U("pickup_xp", 0.049f, 35, 4),        // ~ pfand
            U("ui_hover", 0.0095f, 30, 1),        // ~ ui
        };

        /// <summary>Index of a sound id in <see cref="Defs"/>, or -1.</summary>
        public static int SlotOf(string id)
        {
            if (id == null) return -1;
            for (int i = 0; i < Defs.Length; i++) if (Defs[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// Sound id for a cue, or null when the cue is silent (the original has no sound there, the phase / wave events
        /// play it, or music and lights handle it). Cues whose sound depends on the situation return their usual sound and
        /// <see cref="AudioDirector"/> refines it: EnemyHit is <c>bosshit</c> on the boss, KatanaSlash is <c>whirl</c> on a
        /// whirl swing, Subwoofer only sounds for the wave shot and the Subwoofer ability, BossCoffin only when the boss
        /// leaves the coffin, BossDeath only on the last wave, WaveClear not on the win.
        /// </summary>
        public static string IdFor(Cue c)
        {
            switch (c)
            {
                case Cue.PistolShot: return "pistol";
                case Cue.KatanaSlash: return "katana";
                case Cue.KatanaHit: return "crit";            // raised for crits only
                case Cue.PlayerHurt: return "hurt";
                case Cue.Dash: return "dash";
                case Cue.Bats: return "dash";                 // abBats
                case Cue.Mist: return "dash";                 // abMist
                case Cue.Surf: return "dash";                 // abSurf
                case Cue.Ult: return "ult";
                case Cue.Subwoofer: return "waveshot";        // right-click wave shot, abSubwoofer
                case Cue.Hypnose: return "ultready";          // abHypnose
                case Cue.EnemyHit: return "hit";
                case Cue.EnemyDeath: return "dust";
                case Cue.BottleThrow: return "throw";
                case Cue.BottleShatter: return "shatter";
                case Cue.PickupCoin: return "pfand";
                case Cue.PickupXp: return "pickup_xp";
                case Cue.WaveStart: return "wavestart";
                case Cue.WaveClear: return "waveclear";
                case Cue.ShopBuy: return "buy";
                case Cue.ShopReroll: return "reroll";
                case Cue.ChestOpen: return "buy";             // openChest plays buy
                case Cue.BossDisc: return "disc";
                case Cue.BossScratch: return "scratch";
                case Cue.BossBass: return "bass";
                case Cue.BossCrowd: return "crowd";
                case Cue.BossFlee: return "flee";
                case Cue.BossCoffin: return "coffin";         // bossLeavesCoffin
                case Cue.BossDeath: return "petrify";         // defeatBoss on wave 40
                case Cue.PartnerShot: return "partner_shot";
                case Cue.PartnerDown: return "partner_down";
                case Cue.PartnerRespawn: return "partner_respawn";
                case Cue.UiClick: return "ui";
                case Cue.UiHover: return "ui_hover";
                case Cue.Error: return "nomoney";
                case Cue.EliteSpawn: return "elite_spawn";
                case Cue.ShieldBreak: return "shield_break";
                case Cue.Split: return "split";
                case Cue.WeaponSwitch: return "switch";
                case Cue.SecondLife: return "second";         // Zweites Leben / Unkaputtbar (level-ups play it via the LevelUp event)
                case Cue.UltReady: return "ultready";
                // Silent like the original: BossIntro (fight start), BossPhase (phase2 is never called), LevelUp (chest pick: the
                // original calls the undefined sfx 'levelup'), PickupHeal (regen has no sound), PlayerDeath (the game-over phase plays
                // gameover), Drop (a music event), EnemyAttack / TankStomp / Glowstick (never raised).
                default: return null;
            }
        }
    }
}

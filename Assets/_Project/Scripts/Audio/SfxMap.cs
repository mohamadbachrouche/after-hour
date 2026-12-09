using AfterHour.Core;

namespace AfterHour.Audio
{
    /// <summary>
    /// Table of every sound effect (id, loudness, rate limit, voice limit) and the mapping from the
    /// Core <see cref="Cue"/> enum to a sound id. Pure data, no Unity objects, so tests can check that
    /// every mapped id has a WAV file. Rate limits copy the web game's MIN_GAP table.
    /// </summary>
    public static class SfxMap
    {
        public struct Def
        {
            public string Id; public float Gain; public int MinGapMs; public int Voices;
            public Def(string id, float gain, int gap, int voices) { Id = id; Gain = gain; MinGapMs = gap; Voices = voices; }
        }

        public static readonly Def[] Defs =
        {
            new Def("pistol", 0.55f, 30, 4), new Def("katana", 0.8f, 0, 3), new Def("waveshot", 0.9f, 0, 2),
            new Def("dash", 0.7f, 0, 2), new Def("ultready", 0.7f, 0, 1), new Def("ult", 1.0f, 0, 1),
            new Def("shatter", 0.8f, 60, 3), new Def("whirl", 0.8f, 0, 2), new Def("hit", 0.6f, 40, 4),
            new Def("crit", 0.75f, 40, 3), new Def("bosshit", 0.8f, 60, 3), new Def("dust", 0.7f, 50, 4),
            new Def("hurt", 0.95f, 80, 2), new Def("switch", 0.6f, 0, 1), new Def("pfand", 0.6f, 35, 4),
            new Def("buy", 0.8f, 0, 2), new Def("reroll", 0.7f, 0, 1), new Def("nomoney", 0.8f, 0, 1),
            new Def("throw", 0.55f, 80, 3), new Def("wavestart", 0.9f, 300, 1), new Def("waveclear", 0.9f, 300, 1),
            new Def("coffin", 1.0f, 0, 1), new Def("disc", 0.8f, 0, 3), new Def("bass", 1.0f, 0, 1),
            new Def("scratch", 0.9f, 0, 1), new Def("crowd", 0.8f, 0, 1), new Def("phase2", 1.0f, 300, 1),
            new Def("flee", 0.9f, 0, 1), new Def("petrify", 1.0f, 0, 1), new Def("second", 0.9f, 0, 1),
            new Def("gameover", 1.0f, 0, 1), new Def("win", 1.0f, 0, 1), new Def("ui", 0.45f, 30, 2),
            new Def("levelup", 0.9f, 300, 1), new Def("partner_shot", 0.4f, 60, 3), new Def("partner_down", 0.8f, 0, 1),
            new Def("partner_respawn", 0.8f, 0, 1), new Def("elite_spawn", 0.9f, 100, 2), new Def("shield_break", 0.8f, 60, 2),
            new Def("split", 0.7f, 60, 3), new Def("pickup_xp", 0.45f, 35, 4), new Def("chest_open", 0.9f, 0, 1),
            new Def("ui_hover", 0.35f, 30, 1),
        };

        /// <summary>Index of a sound id in <see cref="Defs"/>, or -1.</summary>
        public static int SlotOf(string id)
        {
            if (id == null) return -1;
            for (int i = 0; i < Defs.Length; i++) if (Defs[i].Id == id) return i;
            return -1;
        }

        /// <summary>Sound id for a cue, or null when the cue is silent here (music/lights handle it).</summary>
        public static string IdFor(Cue c)
        {
            switch (c)
            {
                case Cue.PistolShot: return "pistol";
                case Cue.KatanaSlash: return "katana";
                case Cue.KatanaHit: return "hit";
                case Cue.PlayerHurt: return "hurt";
                case Cue.Dash: return "dash";
                case Cue.Bats: return "whirl";
                case Cue.Mist: return "dash";
                case Cue.Surf: return "waveshot";
                case Cue.Ult: return "ult";
                case Cue.Subwoofer: return "bass";
                case Cue.Hypnose: return "waveshot";
                case Cue.EnemyHit: return "hit";
                case Cue.EnemyDeath: return "dust";
                case Cue.EnemyAttack: return "throw";
                case Cue.BottleThrow: return "throw";
                case Cue.BottleShatter: return "shatter";
                case Cue.TankStomp: return "bosshit";
                case Cue.Glowstick: return "throw";
                case Cue.PickupCoin: return "pfand";
                case Cue.PickupXp: return "pickup_xp";
                case Cue.PickupHeal: return "ultready";
                case Cue.LevelUp: return "levelup";
                case Cue.WaveStart: return "wavestart";
                case Cue.WaveClear: return "waveclear";
                case Cue.ShopBuy: return "buy";
                case Cue.ShopReroll: return "reroll";
                case Cue.ChestOpen: return "chest_open";
                case Cue.BossIntro: return "coffin";
                case Cue.BossDisc: return "disc";
                case Cue.BossScratch: return "scratch";
                case Cue.BossBass: return "bass";
                case Cue.BossCrowd: return "crowd";
                case Cue.BossPhase: return "phase2";
                case Cue.BossFlee: return "flee";
                case Cue.BossCoffin: return "coffin";
                case Cue.BossDeath: return "petrify";
                case Cue.PartnerShot: return "partner_shot";
                case Cue.PartnerDown: return "partner_down";
                case Cue.PartnerRespawn: return "partner_respawn";
                case Cue.UiClick: return "ui";
                case Cue.UiHover: return "ui_hover";
                case Cue.Error: return "nomoney";
                case Cue.EliteSpawn: return "elite_spawn";
                case Cue.ShieldBreak: return "shield_break";
                case Cue.Split: return "split";
                case Cue.WeaponSwitch: return "switch";      // original sfx names (web game)
                case Cue.SecondLife: return "second";
                case Cue.UltReady: return "ultready";
                // None: nothing. PlayerDeath: the game-over phase plays "gameover" (avoids a double sound).
                // Drop: a music event, handled by MusicClock / lights.
                default: return null;
            }
        }
    }
}

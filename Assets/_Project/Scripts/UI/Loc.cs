using System;
using System.Collections.Generic;

namespace AfterHour.UI
{
    /// <summary>
    /// Localisation lookup used by all UI text: Loc.T("key"). Backed by an in-code German/English
    /// dictionary for now (milestone 6 moves it to Unity Localization; keys stay stable, see LocKeys.md).
    /// Unknown keys fall back to <see cref="Fallback"/> (item names from config), then the key itself.
    /// </summary>
    public static class Loc
    {
        /// <summary>Extra lookup (key, lang) -> text or null; set by the shell to serve item names from config.</summary>
        public static Func<string, string, string> Fallback;

        static readonly Dictionary<string, string> De = new Dictionary<string, string>();
        static readonly Dictionary<string, string> En = new Dictionary<string, string>();

        static void A(string key, string de, string en) { De[key] = de; En[key] = en; }

        public static string T(string key)
        {
            var lang = Settings.Language;
            var d = lang == "de" ? De : En;
            if (d.TryGetValue(key, out var s)) return s;
            var f = Fallback?.Invoke(key, lang);
            if (f != null) return f;
            if (De.TryGetValue(key, out s)) return s;
            return key;
        }

        public static string T(string key, params object[] args)
        {
            try { return string.Format(T(key), args); } catch (FormatException) { return T(key); }
        }

        public static bool Has(string key) => De.ContainsKey(key);
        public static IEnumerable<string> Keys => De.Keys;

        static Loc()
        {
            // ---- start / generic
            A("ui.title", "AFTER HOUR", "AFTER HOUR");
            A("ui.start", "Neuer Run", "New run");
            A("ui.continue", "Weiterspielen", "Continue");
            A("ui.settings", "Einstellungen", "Settings");
            A("ui.language", "Sprache: Deutsch", "Language: English");
            A("ui.diff.130", "Leicht · 130 BPM", "Easy · 130 BPM");
            A("ui.diff.140", "Normal · 140 BPM", "Normal · 140 BPM");
            A("ui.diff.150", "Mittel · 150 BPM", "Medium · 150 BPM");
            A("ui.diff.160", "Schwer · 160 BPM", "Hard · 160 BPM");
            A("ui.difficulty", "Schwierigkeit", "Difficulty");
            A("ui.back", "Zurück", "Back");
            A("ui.none", "—", "—");
            // ---- HUD
            A("hud.life", "Leben {0} / {1}", "Life {0} / {1}");
            A("hud.weapon", "Waffe", "Weapon");
            A("hud.weapon.pistol", "Pistolen", "Pistols");
            A("hud.weapon.katana", "Katana", "Katana");
            A("hud.ability.ready", "{0} bereit", "{0} ready");
            A("hud.ability.cd", "{0} {1} s", "{0} {1} s");
            A("hud.ult", "Ult {0} / {1}", "Ult {0} / {1}");
            A("hud.ult.ready", "Ult bereit [Q]", "Ult ready [Q]");
            A("hud.level", "Level {0}", "Level {0}");
            A("hud.level.pending", "Level {0} · +{1} Upgrade(s)", "Level {0} · +{1} upgrade(s)");
            A("hud.wave", "Welle {0} / {1}", "Wave {0} / {1}");
            A("hud.wave.endless", "Welle {0} · Endlos", "Wave {0} · Endless");
            A("hud.remaining", "Noch {0}", "{0} left");
            A("hud.boss", "BOSS", "BOSS");
            A("hud.marks", "Pfandmarken {0}", "Deposit marks {0}");
            A("hud.music.on", "Musik an [M]", "Music on [M]");
            A("hud.music.off", "Musik aus [M]", "Music off [M]");
            A("hud.partner", "Partner {0} / {1}", "Partner {0} / {1}");
            A("hud.help", "WASD laufen · Maus zielen · Linksklick angreifen · Rechtsklick Welle · Q Fähigkeit · Leertaste Bewegung · F / Mausrad Waffe · Esc Pause",
                "WASD move · Mouse aim · Left click attack · Right click wave · Q ability · Space movement · F / wheel weapon · Esc pause");
            A("boss.name", "COUNT 909", "COUNT 909");
            A("banner.wave", "Welle {0}", "Wave {0}");
            A("banner.wave.boss", "Welle {0} · {1}", "Wave {0} · {1}");
            A("banner.cleared", "Welle {0} geschafft", "Wave {0} cleared");
            A("boss.flees", "COUNT 909 FLIEHT IN SEINEN SARG", "COUNT 909 FLEES INTO HIS COFFIN");
            A("boss.petrified", "COUNT 909 IST VERSTEINERT", "COUNT 909 TURNED TO STONE");
            A("mode.endless", "ENDLOS-MODUS", "ENDLESS MODE");
            A("boss.phase2", "PHASE 2", "PHASE 2");
            // ---- intermission
            A("inter.title", "Welle {0} geschafft", "Wave {0} cleared");
            A("inter.sub", "E öffnet den Shop, Leertaste startet die nächste Welle.", "E opens the shop, Space starts the next wave.");
            A("inter.healed", "+{0} Leben", "+{0} life");
            A("inter.next.mods", "Nächste Welle:", "Next wave:");
            A("inter.shop", "Shop [E]", "Shop [E]");
            A("inter.next", "Nächste Welle [Leertaste]", "Next wave [Space]");
            A("mod.none", "Keine Besonderheiten", "No modifiers");
            A("mod.hp_up", "Mehr Leben", "More health");
            A("mod.dmg_up", "Mehr Schaden", "More damage");
            A("mod.speed_up", "Schneller", "Faster");
            A("mod.elites", "Elite-Vampire", "Elite vampires");
            A("mod.elites_more", "Mehr Elite-Vampire", "More elite vampires");
            A("mod.traits", "Eigenschaften", "Traits");
            A("mod.traits_more", "Mehr Eigenschaften", "More traits");
            A("mod.endless", "Endlos-Skalierung", "Endless scaling");
            A("mod.blackout", "Blackout", "Blackout");
            A("mod.rush", "Ansturm", "Rush");
            A("mod.tankwave", "Tank-Welle", "Tank wave");
            A("mod.glowparty", "Glowstick-Party", "Glowstick party");
            // ---- shop / level-up / chest
            A("shop.title", "BAR", "BAR");
            A("shop.marks", "Pfandmarken: {0}", "Deposit marks: {0}");
            A("shop.reroll", "Neu würfeln · {0}", "Reroll · {0}");
            A("shop.close", "Zurück [E]", "Back [E]");
            A("shop.next", "Nächste Welle", "Next wave");
            A("shop.owned", "Deine Items", "Your items");
            A("shop.buy", "Kaufen", "Buy");
            A("shop.sold", "Gekauft", "Sold");
            A("shop.poor", "Zu wenig Pfandmarken", "Not enough deposit marks");
            A("level.title", "LEVEL {0}", "LEVEL {0}");
            A("level.sub", "Wähle ein Upgrade", "Choose an upgrade");
            A("level.reroll", "Neu würfeln · {0} Pfand", "Reroll · {0} marks");
            A("chest.title", "TRUHE", "CHEST");
            A("chest.sub", "Nimm eine neue Fähigkeit oder behalte deine", "Take a new ability or keep yours");
            A("chest.keep", "Behalten", "Keep");
            A("chest.slot.q", "Fähigkeit [Q]", "Ability [Q]");
            A("chest.slot.space", "Bewegung [Leertaste]", "Movement [Space]");
            A("ability.ult", "Druckwelle", "Shockwave");
            A("ability.subwoofer", "Subwoofer", "Subwoofer");
            A("ability.hypnose", "Hypnose", "Hypnosis");
            A("ability.dash", "Dash", "Dash");
            A("ability.bats", "Fledermäuse", "Bats");
            A("ability.mist", "Nebel", "Mist");
            A("ability.surf", "Crowdsurf", "Crowd surf");
            A("rarity.0", "Gewöhnlich", "Common");
            A("rarity.1", "Ungewöhnlich", "Uncommon");
            A("rarity.2", "Selten", "Rare");
            A("rarity.3", "Legendär", "Legendary");
            A("rarity.4", "Mythisch", "Mythic");
            // ---- pause / end screens
            A("pause.title", "PAUSE", "PAUSED");
            A("pause.items", "Deine Items", "Your items");
            A("pause.stats", "Werte", "Stats");
            A("pause.resume", "Weiter [Esc]", "Resume [Esc]");
            A("pause.abort", "Run abbrechen", "Abort run");
            A("pause.abort.ask", "Wirklich abbrechen? Der Run ist dann verloren.", "Really abort? The run will be lost.");
            A("pause.abort.yes", "Ja, abbrechen", "Yes, abort");
            A("pause.abort.no", "Nein", "No");
            A("over.title", "Du bist zu Staub zerfallen", "You crumbled to dust");
            A("over.sub", "Erreicht: Welle {0} · Bestleistung: Welle {1} geschafft", "Reached: wave {0} · Best: wave {1} cleared");
            A("over.new", "Neuer Run", "New run");
            A("win.title", "Run geschafft", "Run complete");
            A("win.sub", "Alle {0} Wellen überlebt · Pfandmarken: {1}", "Survived all {0} waves · Deposit marks: {1}");
            A("win.endless", "Endlos weiter", "Continue endless");
            A("win.new", "Neuer Run", "New run");
            // ---- settings
            A("set.title", "Einstellungen", "Settings");
            A("set.music", "Musik", "Music");
            A("set.sfx", "Effekte", "Effects");
            A("set.shake", "Bildschirm wackeln", "Screen shake");
            A("set.lights", "Lichter wechseln", "Changing lights");
            A("set.solo", "Solo spielen (ohne Partner)", "Play solo (no partner)");
            // ---- stats + upgrades
            A("stat.maxHp", "Max. Leben", "Max life"); A("stat.regen", "Regeneration", "Regeneration");
            A("stat.lifesteal", "Lebensraub", "Lifesteal"); A("stat.dmgPct", "Schaden %", "Damage %");
            A("stat.meleeDmg", "Nahkampfschaden", "Melee damage"); A("stat.rangedDmg", "Fernschaden", "Ranged damage");
            A("stat.atkSpeed", "Angriffstempo %", "Attack speed %"); A("stat.crit", "Krit-Chance %", "Crit chance %");
            A("stat.range", "Reichweite %", "Range %"); A("stat.armor", "Rüstung", "Armor");
            A("stat.speed", "Tempo %", "Speed %"); A("stat.luck", "Glück %", "Luck %");
            A("stat.interest", "Zinsen %", "Interest %"); A("stat.dodge", "Ausweichen %", "Dodge %");
            A("stat.critDmg", "Krit-Schaden %", "Crit damage %"); A("stat.elemPct", "Elementschaden %", "Element damage %");
            A("stat.dashCdPct", "Dash-Abklingzeit %", "Dash cooldown %"); A("stat.dashDist", "Dash-Weite %", "Dash distance %");
            A("stat.ultGain", "Ult-Aufladung %", "Ult charge %"); A("stat.ultDmg", "Ult-Schaden %", "Ult damage %");
            A("stat.ultRadius", "Ult-Radius %", "Ult radius %"); A("stat.bossDmg", "Bossschaden %", "Boss damage %");
            A("stat.magnet", "Magnet %", "Magnet %"); A("stat.knock", "Rückstoß %", "Knockback %");
            A("upgrade.maxHp", "Max. Leben", "Max life"); A("upgrade.regen", "Regeneration", "Regeneration");
            A("upgrade.lifesteal", "Lebensraub", "Lifesteal"); A("upgrade.dmgPct", "Schaden", "Damage");
            A("upgrade.meleeDmg", "Nahkampfschaden", "Melee damage"); A("upgrade.rangedDmg", "Fernschaden", "Ranged damage");
            A("upgrade.atkSpeed", "Angriffstempo", "Attack speed"); A("upgrade.crit", "Krit-Chance", "Crit chance");
            A("upgrade.range", "Reichweite", "Range"); A("upgrade.armor", "Rüstung", "Armor");
            A("upgrade.speed", "Tempo", "Speed"); A("upgrade.luck", "Glück", "Luck"); A("upgrade.interest", "Zinsen", "Interest");
            A("upgrade.dodge", "Ausweichen", "Dodge"); A("upgrade.critDmg", "Krit-Schaden", "Crit damage");
            A("upgrade.elemPct", "Elementschaden", "Element damage"); A("upgrade.dashCdPct", "Dash-Abklingzeit", "Dash cooldown");
            A("upgrade.dashDist", "Dash-Weite", "Dash distance"); A("upgrade.ultGain", "Ult-Aufladung", "Ult charge");
            A("upgrade.ultDmg", "Ult-Schaden", "Ult damage"); A("upgrade.ultRadius", "Ult-Radius", "Ult radius");
            A("upgrade.bossDmg", "Bossschaden", "Boss damage"); A("upgrade.magnet", "Magnet", "Magnet");
            A("upgrade.knock", "Rückstoß", "Knockback");
            A("pause.stat.kills", "Kills", "Kills"); A("pause.stat.damage", "Schaden verursacht", "Damage dealt");
            A("pause.stat.taken", "Schaden erhalten", "Damage taken"); A("pause.stat.marks", "Pfandmarken verdient", "Marks earned");
        }
    }
}

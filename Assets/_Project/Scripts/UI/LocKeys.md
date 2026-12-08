# Localisation keys (Loc.T)

Source of truth: `Assets/_Project/Scripts/UI/Loc.cs` (in-code DE/EN dictionary; milestone 6 moves it to Unity Localization, keys stay stable).

Dynamic keys: `item.<id>.name`, `item.<id>.desc` (fallback `ItemDef.nameDe/descDe`), `upgrade.<stat>`, `stat.<stat>`, `ability.<id>`, `rarity.<0-4>`, `mod.<id>` (modifier keys from `IWaveInfo.ModifierKeys`), plus any key raised through `Events.Message` (shown as toast; unknown keys are shown raw).

| Key | DE | EN |
|---|---|---|
| `ui.title` | AFTER HOUR | AFTER HOUR |
| `ui.start` | Neuer Run | New run |
| `ui.continue` | Weiterspielen | Continue |
| `ui.settings` | Einstellungen | Settings |
| `ui.language` | Sprache: Deutsch | Language: English |
| `ui.diff.130` | Leicht · 130 BPM | Easy · 130 BPM |
| `ui.diff.140` | Normal · 140 BPM | Normal · 140 BPM |
| `ui.diff.150` | Mittel · 150 BPM | Medium · 150 BPM |
| `ui.diff.160` | Schwer · 160 BPM | Hard · 160 BPM |
| `ui.difficulty` | Schwierigkeit | Difficulty |
| `ui.back` | Zurück | Back |
| `ui.none` | — | — |
| `hud.life` | Leben {0} / {1} | Life {0} / {1} |
| `hud.weapon` | Waffe | Weapon |
| `hud.weapon.pistol` | Pistolen | Pistols |
| `hud.weapon.katana` | Katana | Katana |
| `hud.ability.ready` | {0} bereit | {0} ready |
| `hud.ability.cd` | {0} {1} s | {0} {1} s |
| `hud.ult` | Ult {0} / {1} | Ult {0} / {1} |
| `hud.ult.ready` | Ult bereit [Q] | Ult ready [Q] |
| `hud.level` | Level {0} | Level {0} |
| `hud.level.pending` | Level {0} · +{1} Upgrade(s) | Level {0} · +{1} upgrade(s) |
| `hud.wave` | Welle {0} / {1} | Wave {0} / {1} |
| `hud.wave.endless` | Welle {0} · Endlos | Wave {0} · Endless |
| `hud.remaining` | Noch {0} | {0} left |
| `hud.boss` | BOSS | BOSS |
| `hud.marks` | Pfandmarken {0} | Deposit marks {0} |
| `hud.music.on` | Musik an [M] | Music on [M] |
| `hud.music.off` | Musik aus [M] | Music off [M] |
| `hud.partner` | Partner {0} / {1} | Partner {0} / {1} |
| `hud.help` | WASD laufen · Maus zielen · Linksklick angreifen · Rechtsklick Welle · Q Fähigkeit · Leertaste Bewegung · F / Mausrad Waffe · Esc Pause | WASD move · Mouse aim · Left click attack · Right click wave · Q ability · Space movement · F / wheel weapon · Esc pause |
| `boss.name` | COUNT 909 | COUNT 909 |
| `banner.wave` | Welle {0} | Wave {0} |
| `banner.wave.boss` | Welle {0} · {1} | Wave {0} · {1} |
| `banner.cleared` | Welle {0} geschafft | Wave {0} cleared |
| `boss.flees` | COUNT 909 FLIEHT IN SEINEN SARG | COUNT 909 FLEES INTO HIS COFFIN |
| `boss.petrified` | COUNT 909 IST VERSTEINERT | COUNT 909 TURNED TO STONE |
| `mode.endless` | ENDLOS-MODUS | ENDLESS MODE |
| `boss.phase2` | PHASE 2 | PHASE 2 |
| `inter.title` | Welle {0} geschafft | Wave {0} cleared |
| `inter.sub` | E öffnet den Shop, Leertaste startet die nächste Welle. | E opens the shop, Space starts the next wave. |
| `inter.healed` | +{0} Leben | +{0} life |
| `inter.next.mods` | Nächste Welle: | Next wave: |
| `inter.shop` | Shop [E] | Shop [E] |
| `inter.next` | Nächste Welle [Leertaste] | Next wave [Space] |
| `mod.none` | Keine Besonderheiten | No modifiers |
| `mod.hp_up` | Mehr Leben | More health |
| `mod.dmg_up` | Mehr Schaden | More damage |
| `mod.speed_up` | Schneller | Faster |
| `mod.elites` | Elite-Vampire | Elite vampires |
| `mod.elites_more` | Mehr Elite-Vampire | More elite vampires |
| `mod.traits` | Eigenschaften | Traits |
| `mod.traits_more` | Mehr Eigenschaften | More traits |
| `mod.endless` | Endlos-Skalierung | Endless scaling |
| `mod.blackout` | Blackout | Blackout |
| `mod.rush` | Ansturm | Rush |
| `mod.tankwave` | Tank-Welle | Tank wave |
| `mod.glowparty` | Glowstick-Party | Glowstick party |
| `shop.title` | BAR | BAR |
| `shop.marks` | Pfandmarken: {0} | Deposit marks: {0} |
| `shop.reroll` | Neu würfeln · {0} | Reroll · {0} |
| `shop.close` | Zurück [E] | Back [E] |
| `shop.next` | Nächste Welle | Next wave |
| `shop.owned` | Deine Items | Your items |
| `shop.buy` | Kaufen | Buy |
| `shop.sold` | Gekauft | Sold |
| `shop.poor` | Zu wenig Pfandmarken | Not enough deposit marks |
| `level.title` | LEVEL {0} | LEVEL {0} |
| `level.sub` | Wähle ein Upgrade | Choose an upgrade |
| `level.reroll` | Neu würfeln · {0} Pfand | Reroll · {0} marks |
| `chest.title` | TRUHE | CHEST |
| `chest.sub` | Nimm eine neue Fähigkeit oder behalte deine | Take a new ability or keep yours |
| `chest.keep` | Behalten | Keep |
| `chest.slot.q` | Fähigkeit [Q] | Ability [Q] |
| `chest.slot.space` | Bewegung [Leertaste] | Movement [Space] |
| `ability.ult` | Druckwelle | Shockwave |
| `ability.subwoofer` | Subwoofer | Subwoofer |
| `ability.hypnose` | Hypnose | Hypnosis |
| `ability.dash` | Dash | Dash |
| `ability.bats` | Fledermäuse | Bats |
| `ability.mist` | Nebel | Mist |
| `ability.surf` | Crowdsurf | Crowd surf |
| `rarity.0` | Gewöhnlich | Common |
| `rarity.1` | Ungewöhnlich | Uncommon |
| `rarity.2` | Selten | Rare |
| `rarity.3` | Legendär | Legendary |
| `rarity.4` | Mythisch | Mythic |
| `pause.title` | PAUSE | PAUSED |
| `pause.items` | Deine Items | Your items |
| `pause.stats` | Werte | Stats |
| `pause.resume` | Weiter [Esc] | Resume [Esc] |
| `pause.abort` | Run abbrechen | Abort run |
| `pause.abort.ask` | Wirklich abbrechen? Der Run ist dann verloren. | Really abort? The run will be lost. |
| `pause.abort.yes` | Ja, abbrechen | Yes, abort |
| `pause.abort.no` | Nein | No |
| `over.title` | Du bist zu Staub zerfallen | You crumbled to dust |
| `over.sub` | Erreicht: Welle {0} · Bestleistung: Welle {1} geschafft | Reached: wave {0} · Best: wave {1} cleared |
| `over.new` | Neuer Run | New run |
| `win.title` | Run geschafft | Run complete |
| `win.sub` | Alle {0} Wellen überlebt · Pfandmarken: {1} | Survived all {0} waves · Deposit marks: {1} |
| `win.endless` | Endlos weiter | Continue endless |
| `win.new` | Neuer Run | New run |
| `set.title` | Einstellungen | Settings |
| `set.music` | Musik | Music |
| `set.sfx` | Effekte | Effects |
| `set.shake` | Bildschirm wackeln | Screen shake |
| `set.lights` | Lichter wechseln | Changing lights |
| `set.solo` | Solo spielen (ohne Partner) | Play solo (no partner) |
| `stat.maxHp` | Max. Leben | Max life |
| `stat.regen` | Regeneration | Regeneration |
| `stat.lifesteal` | Lebensraub | Lifesteal |
| `stat.dmgPct` | Schaden % | Damage % |
| `stat.meleeDmg` | Nahkampfschaden | Melee damage |
| `stat.rangedDmg` | Fernschaden | Ranged damage |
| `stat.atkSpeed` | Angriffstempo % | Attack speed % |
| `stat.crit` | Krit-Chance % | Crit chance % |
| `stat.range` | Reichweite % | Range % |
| `stat.armor` | Rüstung | Armor |
| `stat.speed` | Tempo % | Speed % |
| `stat.luck` | Glück % | Luck % |
| `stat.interest` | Zinsen % | Interest % |
| `stat.dodge` | Ausweichen % | Dodge % |
| `stat.critDmg` | Krit-Schaden % | Crit damage % |
| `stat.elemPct` | Elementschaden % | Element damage % |
| `stat.dashCdPct` | Dash-Abklingzeit % | Dash cooldown % |
| `stat.dashDist` | Dash-Weite % | Dash distance % |
| `stat.ultGain` | Ult-Aufladung % | Ult charge % |
| `stat.ultDmg` | Ult-Schaden % | Ult damage % |
| `stat.ultRadius` | Ult-Radius % | Ult radius % |
| `stat.bossDmg` | Bossschaden % | Boss damage % |
| `stat.magnet` | Magnet % | Magnet % |
| `stat.knock` | Rückstoß % | Knockback % |
| `upgrade.maxHp` | Max. Leben | Max life |
| `upgrade.regen` | Regeneration | Regeneration |
| `upgrade.lifesteal` | Lebensraub | Lifesteal |
| `upgrade.dmgPct` | Schaden | Damage |
| `upgrade.meleeDmg` | Nahkampfschaden | Melee damage |
| `upgrade.rangedDmg` | Fernschaden | Ranged damage |
| `upgrade.atkSpeed` | Angriffstempo | Attack speed |
| `upgrade.crit` | Krit-Chance | Crit chance |
| `upgrade.range` | Reichweite | Range |
| `upgrade.armor` | Rüstung | Armor |
| `upgrade.speed` | Tempo | Speed |
| `upgrade.luck` | Glück | Luck |
| `upgrade.interest` | Zinsen | Interest |
| `upgrade.dodge` | Ausweichen | Dodge |
| `upgrade.critDmg` | Krit-Schaden | Crit damage |
| `upgrade.elemPct` | Elementschaden | Element damage |
| `upgrade.dashCdPct` | Dash-Abklingzeit | Dash cooldown |
| `upgrade.dashDist` | Dash-Weite | Dash distance |
| `upgrade.ultGain` | Ult-Aufladung | Ult charge |
| `upgrade.ultDmg` | Ult-Schaden | Ult damage |
| `upgrade.ultRadius` | Ult-Radius | Ult radius |
| `upgrade.bossDmg` | Bossschaden | Boss damage |
| `upgrade.magnet` | Magnet | Magnet |
| `upgrade.knock` | Rückstoß | Knockback |
| `pause.stat.kills` | Kills | Kills |
| `pause.stat.damage` | Schaden verursacht | Damage dealt |
| `pause.stat.taken` | Schaden erhalten | Damage taken |
| `pause.stat.marks` | Pfandmarken verdient | Marks earned |

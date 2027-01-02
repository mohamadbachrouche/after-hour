# After Hour - PORT_PLAN (single source of truth for the Unity port)

Derived from `reference/After_Hour.html` (Phaser, ~5,227 lines, German UI). Every constant below was copied from the code; `L1234` = line number in that file. Units: world is **640 x 360 px** (1 px = 1 world pixel); speeds px/s; times ms unless stated (as in the code). Where the spec (`docs/archive/SPEC.md` section 3.2) CHANGES a rule (max alive 10+wave, XP/Pfand multipliers, elites/traits, AI partner, 3D look, EN/DE) the original value is given here as the baseline.

## 0. Table of contents / where to find what
| Required section | Part(s) in this file |
|---|---|
| 1 Overview, states, transitions | 1 |
| 2 Arena, coordinates, collisions | 2A |
| 3 Player, stat object | 3A (tuning), 3B (player), 6A (every stat + derived formula) |
| 4 Weapons | 4A |
| 5 Abilities | 5A |
| 6 XP, levels, upgrades, rarities | 6A, 6C, 10B |
| 7 Enemies | 7A, 7B |
| 8 Waves, run length, endless | 8A, 8B, 8C |
| 9 Boss | 9A |
| 10 Economy, shop, chest | 10A (items), 10B (price, reroll, offers), 10C (chest) |
| 11 Tempo, music, lights, shake | 11A (synth, SFX), 11B (beats, lights, shake, BPM scaling) |
| 12 Settings, persistence | 12A, 12B |
| 13 UI strings | 13 |
| 14 Effects | 14 |
| 15 Cheats, controls, misc | 15 |
| 16 Ambiguities and dead code | 16 |

## 1. Overview, game loop, states (reference L2197-2343, L2520-2830, L3891-4042)
Genre: top-down arena survivor / roguelite (Brotato-like stats + wave timer) in a Berlin club. Single scene (`ClubScene`), single arena 640x360 logical px. The vampires are "Raver". Boss "Count 909" (spec name: Bvici) = DJ.
### State machine (`this.state`)
| state | meaning | entered from | leaves to |
|---|---|---|---|
| ready | start screen shown; game not started | scene create | wave (startRun) or intermission (continue) |
| wave | live combat, timer running | startWave | paused (Esc), intermission (endWave), gameover (hp<=0), won |
| paused | pause/settings screen, physics+tweens paused | Esc in wave | wave (Esc/Weiter) |
| intermission | between waves: walkable map, lights on, bar glow, panel "Welle N geschafft", E opens shop, chest after boss | endWave / continue | shop, levelup, chest, wave (Space / button) |
| shop | bar shop overlay (player frozen) | E in intermission | intermission (E/Esc/Zurück), wave (Nächste Welle) |
| levelup | choose 1 of 4 upgrades (frozen, Esc disabled) | gainXp pending levels at intermission | intermission |
| chest | choose new ability (frozen, Esc disabled) | walk into chest in intermission | intermission |
| gameover | "Du bist zu Staub zerfallen" + dance party | hp<=0 | new run (button) |
| won | win screen after wave 40 boss | endWave at wave 40 | endless (intermission) or new run |
| (endless) | flag `endless`, not a separate state | continueEndless | - |
### Full run flow
Start screen (difficulty = BPM preset, own songs, Continue / New run) -> `startRun`: tempo applied -> wave 1. Wave N (30 s, or 45 s above wave 20, boss waves untimed) -> kills give XP/ult/Pfandmarken -> wave timer hits 0 -> no more spawns; remaining enemies must be killed (HUD shows "Noch N"); once 0 alive and `now > waveEndsAt + 1100` ms -> `endWave()` -> intermission (regen heal, interest, level-ups pending, shop, chest after boss) -> Space = next wave. After wave 40 boss (petrified) -> win screen -> endless or new run. Death at any time -> game over. Wave timer pause: the countdown continues while enemies are alive? No: spawns stop when `left <= 0` but enemies persist until killed (L4031-4040), so a wave can be longer than its timer.
Note intermission player abilities: weapons/abilities unusable (`useSpace/useQ/attack` gated to wave).
Game-over best score: `saveBest(wave-1)`.
Run length: 40 waves; waves 1-20 = 30 s, waves 21-40 = 45 s (excluding boss waves 10/20/30/40 which end on boss death and have no timer): timed waves total = 18*30 + 18*45 = 1350 s = 22.5 min of timer (+ clean-up time and boss fights + shop time).

## 2A. World, arena layout (reference L2081-2164, L2237-2248)
World/logical resolution `W=640, H=360` px (L2081); the Phaser game is pixel art, 1 px = 1 world unit. Origin top-left, y down. All speeds below are px/s in that space. Unity port: 1 px = 1/16 (suggest) world unit or keep px scale; the top wall band is 30 px tall.
Rendering depth rule: sprites sorted by `y` (depth = y + offset); e.g. pillars depth py+46, sofa y+90.

### Wall / obstacle rectangles `OBSTACLES` [x, y, w, h] (L2123-2131). Each creates a solid static collider for player AND enemies (`walls`). All also block bullets (`bulletWalls`) **except** the DJ booth (236,0,168,102): bullets fly over the DJ booth (L2239 `forBullets = !(x===236&&y===0)`).
| # | rect [x,y,w,h] | what |
|---|---|---|
| 1 | 0,0,640,30 | top wall band |
| 2 | 0,0,12,360 | left wall |
| 3 | 628,0,12,360 | right wall |
| 4 | 0,348,640,12 | bottom wall |
| 5 | 236,0,168,102 | DJ booth/stage (x 236-404, y 0-102); bullets pass over it |
| 6 | 194,30,28,34 | left lamp/speaker box next to DJ booth |
| 7 | 418,30,28,34 | right box (mirror) |
| 8 | 12,28,50,40 | top-left corner door/box (exit 1 area) |
| 9 | 578,28,50,40 | top-right corner block |
| 10 | 572,108,22,160 | bar counter (x 572-594, y 108-268), with `BAR_COUNTER=[572,108,594,268]` (L2138) |
| 11 | 610,88,18,204 | back bar shelf along the right wall |
| 12-15 | 552,130 / 552,172 / 552,214 / 552,256 each 14x12 | four bar stools |
Pillars `PILLARS` (L2132): top-left anchors (135,108), (135,210), (472,108), (472,210). Sprite drawn at (px-4, py-68), depth py+46; collision box `addBlock(px, py+20, 33, 27, true)` i.e. [px, py+20, 33, 27] (L2242).
Sofa corner (left, counterpart to the bar; L2140, L2245-2248): `SOFA = {x:13, y:150}` collision [13, 152, 32, 86]; `ARMCHAIR = {x:45, y:114}` collision [45, 121, 34, 24]. Sofa sprite depth y+90, armchair depth y+34 (player can walk behind the armchair).
Player collision body: 12x6 px at offset (10,25) of the 32x? sprite (L2262) = a small foot box. Player starts at (320, 230) (L2261). `setCollideWorldBounds(true)`.
Dance floor: free rect in front of the DJ booth; `FLOOR_BLOCK` (no-spawn-of-decor areas, L2141-2143): [0,0,640,30], [12,28,64,70], [576,28,640,70], [190,28,226,66], [414,28,450,66], [232,0,408,106], [530,88,640,296], [8,108,90,246] plus per pillar [px-4, py-68, px+37, py+50]. Dance party after death: enemies line up at y = 112 + row*18, x = 320 + (col-(n-1)/2)*24 (+12 odd rows) (L2719-2720).
Boss positions `BOSS.home=[320,66]` (feet behind the DJ desk), `BOSS.coffin=[263,60]`, `BOSS.floorY=150` (landing on the dance floor) (L2174-2176).
Bar zone (shop opens here; L2144): `BAR_ZONE = {x0:515, y0:90, x1:612, y1:292}`; prompt text "E: Bar" shown near; barGlow red rect at x0+10, y0, 52 x (y1-y0), alpha 0.12 in intermission.
### Exits `EXITS` (enemy spawn points, mirrored around x=320; L2116-2121)
| exit | spawn point | EXIT sign |
|---|---|---|
| top-left | (108, 42) | (108, 4) |
| top-right | (532, 42) | (532, 4) |
| bottom-left | (108, 330) | (108, 353) |
| bottom-right | (532, 330) | (532, 353) |
Decor must stay >= 34 px from every exit spawn point (L2450).
### Lamps (stage lights on the top wall) `LAMPS` (L2146-2164): y = `LAMP_Y = 13`; axis `AXIS = 323` (mirror x' = 646 - x). 9 lamps at x = 163, 203, 243, 283, 323, 363, 403, 443, 483; alternating red/white: red = 163, 243, 323, 403, 483; white = 203, 283, 363, 443. Light targets per lamp: RED_163 [[90,206],[230,158],[200,320]]; RED_243 [[140,130],[280,225],[470,300]]; WHITE_203 [[80,149],[250,225],[120,320]]; WHITE_283 [[150,225],[300,140],[420,320]]; centre lamp 323: [[323,149],[323,239],[323,320]]; the right half uses mirrored targets. Lamp pair ids: r1(163,483) w1(203,443) r2(243,403) w2(283,363) rc(323). `BLACKOUT_EVERY = 8` (waves: every 8th wave is a blackout wave - see 11B).
Decor (cosmetic only, but the layout is part of the look): per-run random stickers (20-32, wall band y 12-28), tags (5-8), 1-3 posters + 0-3 stickers per pillar; per wave: 1-3 puddles, 6-9 dirt, 3-5 cans, 2-4 bottles (10 % broken), 0-2 baggies, 0-2 bottle caps, 25 % each of briefs/handbag/totebag; **1-2 beer crates** placed on left edge (x=13, y 80-300) or bottom (x 130-460, bottom at y 347) which ARE solid obstacles (collider rect (x+w/2, y+h-6, w-2, 10), also block bullets, L2476-2491) and are not placed within 36 px of the player; bar mats at 30 % and 70 % of the counter; glasses (bier, longdrink, shot, mate) along the bar counter. Crates are rebuilt every wave start (`scatterDecor` in `startWave`).

## 3A. Tuning constants (TUNING, L2083-2093)
| field | value | note |
|---|---|---|
| playerSpeed | 105 px/s | times stats.speed multiplier and other buffs |
| hurtInvuln | 600 ms | i-frames after being hit |
| pistol | damage 2, cooldown 278 ms, bulletSpeed 300, range 134 | "-10 % attack speed, -33 % range" |
| katana | damage 4, cooldown 1000 ms, radius 30, arc PI/2 (90 deg) | "-33 % attack speed" |
| dash | duration 150 ms, speed 450 | base cooldown 5000 ms (statsFromRun.dashCd) |
| ult | radius 135, damage 24, duration 420 ms | "Druckwelle" (pressure wave), formerly on R |
| waveShot | speed 260, range 210, cooldown 1000 ms | right-click ranged wave (needs flag waveAttack / Kick-Drum) |
| magnetRadius | 42 px | pickup magnet radius (x (1+magnet)) |
| rerollBase / rerollStep | 5 / 2 | shop reroll cost; level-up reroll cost 2 + 2*rerolls |
Tempo scaling (L2532-2553): `targetTempo = clamp(1 + (bpm-140)/100, 0.7, 1.5)` where bpm is first folded into 100..200 by doubling/halving; so 130 -> 0.9, 140 -> 1.0, 150 -> 1.1, 160 -> 1.2. `this.tempo` eases to the target: `tempo += (target-tempo)*min(1, dt/1500)`. Comment: "Nur die Gegner werden schneller (laufen, werfen)" - only enemy movement speed and throw/attack pace scale with tempo (verify per use in section 7).

## 3B. Player (reference L2258-2297, L3308-3356, L3956-4042)
### State fields / defaults at run start (L2258-2297)
| field | default | note |
|---|---|---|
| position | (320, 230) | sprite 32 px tall; collision body 12x6 at offset (10,25): the feet |
| hp | stats.maxHp (100) | integer |
| maxHp | 100 (raw base) | + upgrades/items |
| marks (Pfandmarken) | 0 | |
| level / xp / pendingLevels | 0 / 0 / 0 | |
| ultPoints | 0 | cost 40 (stats.ultCost; 25 with Endlos-Loop) |
| weapon | 'pistol' | |
| nextShot / nextWaveShot / nextSwitch | 0 | |
| leftHand | true | alternates which pistol fires |
| swingCount | 0 | katana swing counter (Drehteller every 4th) |
| dashReady | [0,0] | per charge slot (dashCharges 1 or 2) |
| abil | {q:'ult', space:'dash'} | ability slots |
| qReady / spaceReady | 0 | |
| usedSecondLife | false | Notarztkoffer once per run |
| invulnerable | false | set during dash/ult/bats/surf |
| hurtUntil | 0 | i-frames |
| shadowUntil | 0 | Darkroom |
| speedBuffUntil | 0 | Blutmond |
| volley | 0 | pistol volley counter (Feuerwerk) |
| regenAt, stealReady | 0 | |
| collision | collides with `walls`, world bounds (640x360) | |
Visuals: ground shadow ellipse 20x6 (0x0e0e12), ring ellipse 26x9 stroke 0xc8c8d2 alpha .9 at feet (colour toggles red/white with Dance King), sprite texture `player_pistol` / `player_katana`. Crosshair: 6x6 white outline square with 2x2 red (#e61e30) dot at mouse; hardware cursor hidden.
### Movement (L3956-4004)
- Input: W/A/S/D, 8-direction, normalised. Speed = `105 * stats.speed` px/s (stats.speed = max(0.3, 1 + speed%/100)); x1.3 while Dance King white ring phase (wave state); x1.15 while Blutmond buff (3 s after a kill); x`popMul` 1.4 during Poppers (3 s every 15 s); x1.6 while Fledermausschwarm bats; x stick magnitude (touch).
- No acceleration (velocity set directly per frame).
- During the dash: velocity = dashDir * 450 px/s for `150 * stats.dashDist` ms; during knockback (`knockUntil`, from tank hits): velocity = knockVel (220 px/s for 140 ms).
- Frozen (velocity 0) in states: shop, ready, levelup, chest; the whole update returns early in paused/gameover/won/shop/ready/levelup/chest.
- In intermission the player can walk around freely (the map stays walkable); weapons disabled (attack code only runs in 'wave'); chest opens when the player is within 20 px of chest anchor (320, 214) measured from (x, y+12) (L4015).
### Taking damage `hurtPlayer(dmg)` (L3308-3356)
Order of checks (returns false if no damage): state must be 'wave'; not invulnerable; `now >= hurtUntil`.
1. Dodge: rand < stats.dodge (max 60 %) -> `hurtUntil = now+300`, text "Ausgewichen" (#c4cad6).
2. Awareness-Team: first hit each wave fully blocked (`shieldReady`, reset each wave start) -> `hurtUntil = now+600`, text "Geblockt" (#b05cff).
3. Damage = `max(1, round(dmg * armorFactor(armor + (standing still (speed<5) ? standArmor : 0))))`.
4. hp -= dmg; `hurtUntil = now + 600` (TUNING.hurtInvuln); text "-N" (#ff5a68); sfx 'hurt' (except when the hit is fatal and a second life will trigger); camera shake 120 ms intensity 0.006; tint 0xff5a68 + blink alpha 0.35 yoyo x4 at 75 ms.
5. Unkaputtbar (once per wave, `unbreakUsed` reset at wave start): at hp<=0 -> hp=1, `hurtUntil = now+3000` (3 s invulnerable), text "UNKAPUTTBAR" (#ff3040), sfx 'second', blink.
6. At hp<=0: Notarztkoffer (`secondLife`, once per run): hp = ceil(maxHp/2), `hurtUntil = now+1500`, text "ZWEITES LEBEN" (#b05cff), sfx 'second', blast radius 90 dmg 10 duration 360 non-big. Else `gameOver()`.
Invulnerability sources: i-frames 600 ms; dash (150 ms*dist); ult 420 ms; Fledermausschwarm 1200 ms; Crowdsurf 600 ms in the air; Darkroom (shadow) 1 s after a dash makes enemy contact and thrown bottles ignore... (contact is ignored `now < shadowUntil`; enemies target the decoy position at dash start instead).
### Healing
- Lifesteal: chance per damaging hit (rand < lifesteal, where lifesteal = raw%/100, doubled by Blutmond): heal 1 HP, max once per 100 ms; not from element/chain damage.
- Regeneration (`regen` stat) = HP healed **after each wave** at intermission start: `hp += round(regen)` (capped at max HP); no in-wave regen implemented in this file (the helper `regenInterval` is defined but unused - verify nothing else uses it), no full heal between waves, no heal from level-ups except max HP gain (hp += gained max HP).
- `heal(n)`: no effect when hp>=maxHp or hp<=0.

## 4A. Weapons (L3683-3833)
Weapon swap: key **F** or mouse wheel, 200 ms swap cooldown (`nextSwitch`), sfx 'switch', squash tween (scale 1.15/0.9, 60 ms yoyo). Only in wave state. Weapon fire shares the cooldown variable `nextShot` between pistol and katana (swapping does not reset it). Left mouse (hold) = attack with current weapon; right mouse = wave shot (only with katana equipped and flag `waveAttack` / Kick-Drum).
### Pistols (`firePistol`, L3728-3761)
| param | value |
|---|---|
| base damage | 2 + stats.pistolDmg (flat, rangedDmg stat), then x dmgMul, crit etc. |
| cooldown | `278 / (fireRate * popMul)` ms (fireRate = 1 + atkSpeed%/100, min 0.25) |
| bullet speed | 300 px/s |
| bullet range | `134 * pistolRange` px (lifetime = range/300 s) |
| bullet hitbox | 3x3 px |
| muzzle | two pistols: alternates left (-12 px) and right (+12 px) of the player at y+6; with Doppelshot both fire together |
| spread / fan | n = 1 + stats.fan bullets, angular step 0.16 rad, centred on the aim angle (Konfettikanone: fan +2 -> 3 bullets) |
| pierce | `stats.pierce` (Silberkugeln 99); a bullet hits each enemy once (`hit` set) |
| ricochet | `stats.ricochet` bounces off walls/pillars (Flipperautomat = 1), bullets never bounce off the DJ booth (they fly over it) |
| hail (Feuerwerk) | every 3rd volley also 8 extra bullets in a ring (every 45 deg) from the player |
| knockback | 70 px/s * (1 + knock stat) for 80 ms; not on tanks |
| burn | Feuerzeug: 2 dmg/s for 3 s |
| sfx | 'pistol' (min gap 30 ms), flash circle 2.5 px white 70 ms |
| aim | angle from muzzle to mouse (or aim-assist target) |
Bullets are destroyed on wall hit (spark colour 0xc4cad6), enemy hit unless pierce>0.
### Katana (`swingKatana`, L3782-3815)
| param | value |
|---|---|
| damage | 4 + stats.katanaDmg (meleeDmg) |
| cooldown | `1000 / (katanaRate * popMul)` ms |
| radius | `30 * katanaRange` px (katanaRange = 1 + range%/200); hit test: distance <= r + 12 for enemies (r + 22 and centre y+6 for the boss) |
| arc | 90 degrees (PI/2) centred on aim, angular test `|wrap(angle - aim)| <= arc/2` |
| backSlash (Spiegelwand) | second arc 180 deg behind |
| whirl (Drehteller) | every 4th swing (swingCount%4==0) = full 360 degrees, sfx 'whirl' |
| bladeStorm (Sägezahn-Synth) | each swing also spawns a red pressure wave projectile (same as wave shot) |
| knockback | 70 px/s for 80 ms (not tanks) |
| visuals | red arc line width 4 (0xe61e30, alpha .85) + white arc inside; fades 160 ms |
Wave shot (right click, `fireWaveShot`/`spawnWaveShot`, L3817-3833): requires katana equipped + `waveAttack`; cooldown 1000 ms; projectile speed 260 px/s, range 210 px, hitbox 14x14, damage = katana damage (4 + katanaDmg), pierces everything (each enemy once), destroyed by walls/pillars (bulletWalls), additive red crescent sprite 14x24; spawn 10 px from player in aim direction.
### Crit / damage pipeline: see 7B. Crit chance `stats.crit`, damage x(2 + critDmg%/100); crit text yellow "!N".
### Aim assist ("Frau Muschel", L3695-3713): setting `autoaim` (set by a password-protected hidden toggle on the pause screen, see section 15). When on in wave state: nearest enemy within weapon range (katana: radius*katanaRange+6; pistol: 134*pistolRange) is auto-targeted AND attacks fire automatically (L4021); holding left mouse overrides aim. NOT required for the port.

## 5A. Abilities (L2180-2192, L3861-4177)
Slots: **Q** (`abil.q`: ult | subwoofer | hypnose) and **Space** (`abil.space`: dash | bats | mist | surf). Defaults ult + dash. Slots are replaced via the boss chest (see 9/10). Use only in wave state. Cooldown HUD for non-default Q shows seconds.
Cooldown formulas (L4060-4061): `spaceCd = ability.cd * (stats.dashCd / 5000)` (so Dash-Abklingzeit stat scales all Space abilities; floor/ceiling: dashCd = 5000*(1-min(0.6,...)) -> multiplier 0.4..1); `qCd = ability.cd / (1 + stats.ultGain)`.
| slot | id | German name | cooldown | description (German) | effect |
|---|---|---|---|---|---|
| Q | ult | Druckwelle | charge: 40 ult points (25 with Endlos-Loop) | "Lädt sich durch Kills auf. Rote Druckwelle um dich, kurz unverwundbar." | `fireUlt`: needs ultPoints>=cost, resets to 0; invulnerable 420 ms; `blast(R = 135*ultRadius, dmg = 24*ultDmg, duration 420, big, source 'ult')`; with Echogerät: after 1000 ms a second non-big blast radius R*0.8 dmg D/2 (only if still in wave). Ult kills do not charge the ult. Ult points per kill = enemy `ult` value * (1 + stats.ultGain); capped at cost; "ULT BEREIT" text (#ff5a68) + sfx 'ultready' when full |
| Q | subwoofer | Subwoofer | 10000 ms | "Wirf eine Box auf den Boden: 3 Bass-Stöße mit Schaden und Rückstoß." | box at player feet (x, y+10); 3 pulses at 0, 600, 1200 ms (if still wave): blast radius `55*ultRadius`, damage `8*ultDmg`, duration 260, source 'sub'; box removed at 1500 ms; sfx 'waveshot' |
| Q | hypnose | Hypnose | 9000 ms | "Alle Gegner um dich tanzen 2,5 s und greifen nicht an." | radius `85*ultRadius` around (x, y+6): every non-spawning enemy inside gets `hypnoUntil = now+2500` (stops, dances, deals no contact damage, thrower stops throwing); pink ring 0xff6ad5; sfx 'ultready' |
| Space | dash | Dash | `dashCd` = 5000 ms base (min 1000 ms enforced: `max(1000, dashCd)`) | "Kurzer, schneller Sprint, dabei unverwundbar." | `tryDash`: picks the ready charge slot (dashCharges 1, or 2 with Turnschuhe); duration `150*dashDist` ms at 450 px/s in the movement direction (or aim direction if standing); invulnerable during; decoy stored at start position (enemies target decoy while Darkroom hidden); red ghost trail every 25 ms; Pogo (`dashCut`): bites enemies within 16 px once each for 5 damage (source 'dash'; boss within 22 px (y+10)); Stagedive (`bassDash`) at dash end: blast radius 40 dmg 8 duration 220; Darkroom (`shadow`): after dash 1 s alpha 0.35, enemies ignore player/contact |
| Space | bats | Fledermausschwarm | 6000 ms | "1,2 s als Fledermäuse: unverwundbar, schneller, beißt jeden Gegner im Weg." | 1200 ms: invulnerable, speed x1.6, tint 0x9a6cff alpha .55; each enemy within 18 px bitten once for 4 damage (source 'bats'); player still moves under control |
| Space | mist | Nebelschritt | 5000 ms | "Teleport zum Mauszeiger, am Startpunkt bleibt verlangsamender Nebel." | teleports to the aim point up to 90 px away (not into a wall: `isFree` checks a 12x6 foot box, steps back by 6 px; clamp x 20..620, y 30..334); fog circle r=50 at the start: enemies within 55 px get `fogUntil = now+2000` (half speed); alpha 0.3 -> 1 in 200 ms |
| Space | surf | Crowdsurf | 7000 ms | "Sprung zum Mauszeiger, in der Luft nicht treffbar, Druckwelle bei der Landung." | jump to aim point up to 110 px away in 600 ms with 26 px arc, collision off and invulnerable; on landing blast radius 50 dmg 10 duration 250 + camera shake 140 ms 0.006; no input during |
Blast function (`blast(cx, cy, R, dmg, dur, big, src)`, L3637-3681): ellipse area (flattened by 0.65 vertically: enemy inside if `hypot(dx, dy/0.65) <= R`); each enemy takes `damageEnemy(dmg, angle away, src)` after a delay `(dist/R)*dur*0.6`; boss inside if dist <= R+16 (uses boss y+10); `big` (ult) adds camera shake 220 ms 0.012 + red flash 140 ms + white core; 32 sparks (big) or 14.
Timed/passive item effects (L3216-3277; reset at each wave start, tick only in wave state; first trigger after the first full period):
| item | period | effect |
|---|---|---|
| Discokugel | 5 s | 8 bullets (every 45 deg) damage 8, tint 0xfff3a0, source 'disco' |
| Nebelmaschine | 8 s | fog radius 55 around player (visual circle r55 alpha .22, 1.6 s) -> enemies inside fogUntil +2 s |
| Scherben | 10 s | a shard stays at player's feet; first enemy within 10 px takes 10 damage (source 'shard'), shard removed; cleared at wave end |
| Poppers | 15 s | 3 s of x1.4 move speed AND attack speed (popMul), text "Poppers" #ffd628 |
| Lasershow | 3 s | laser at nearest enemy (or boss if none) from player (x, y-2): line 700 px, hit width |perp| < 10, 15 damage pierces everything (sources 'laser'; boss 15) |
| Drop the Bass | 8 s | blast radius 80 dmg 10 dur 300 not big |
| Strobo-Blendung | 6 s | enemies move at x0.5 for 1.5 s, white flash alpha .25 |
| König der Tanzfläche | 2 s toggles | red ring: damage x1.3; white ring: move speed x1.3; ring colour 0xff2234 / 0xffffff |
| Afterhour-Ticket | per wave end | random grey upgrade |
| Blutmond | per kill | +15 % speed 3 s (code uses x1.15) |

## 6A / 3A. Stat system, rarities, level-up upgrades (reference L1788-2024)

### Rarities (L1793-1808)
| idx | key | German name | color |
|---|---|---|---|
| 0 | common | Häufig | #a3a3ab |
| 1 | uncommon | Ungewöhnlich | #28e66e |
| 2 | rare | Selten | #3c8cff |
| 3 | legend | Legendär | #b05cff |
| 4 | mythic | Mythisch | #ff3040 |

`RARITY_WEIGHTS` (percent weight for [common, uncommon, rare, legend, mythic]), applies to both shop items and level-up upgrades (L1803-1808):
| Phase (`rarityPhase(wave)`: wave<10 ->0, wave<20 ->1, else 2) | common | uncommon | rare | legend | mythic |
|---|---|---|---|---|---|
| 0 (waves 1-9, before boss 1) | 90 | 9 | 1 | 0 | 0 |
| 1 (waves 10-19) | 40 | 50 | 9 | 1 | 0 |
| 2 (waves 20+) | 10 | 20 | 30 | 35 | 5 |
(Luck modifier on rarity roll: see shop/level-up code in section 6B/10.)

### The 24 stats (`STATS`, L1812-1837) - raw values (all default 0 except maxHp=100)
| key | German name | unit | on main stat sheet | notes |
|---|---|---|---|---|
| maxHp | Max. Leben | - | yes | raw default 100 (L1954) |
| regen | Regeneration | - | yes | default 0 |
| lifesteal | Lebensraub | % | yes | |
| dmgPct | Schaden | % | yes | |
| meleeDmg | Katana-Schaden | - | yes | flat |
| rangedDmg | Pistolen-Schaden | - | yes | flat |
| atkSpeed | Angriffstempo | % | yes | |
| crit | Krit-Chance | % | yes | |
| range | Reichweite | % | yes | |
| armor | Rüstung | - | yes | |
| speed | Geschwindigkeit | % | yes | |
| luck | Glück | - | yes | |
| interest | Zinsen | % | yes | |
| dodge | Ausweichen | % | no (shown only when != 0) | |
| critDmg | Krit-Schaden | % | no | |
| elemPct | Elementschaden | % | no | |
| dashCdPct | Dash-Abklingzeit | % | no | `low:true` (lower is better) |
| dashDist | Dash-Weite | % | no | |
| ultGain | Ult-Ladung | % | no | |
| ultDmg | Ult-Schaden | % | no | |
| ultRadius | Ult-Radius | % | no | |
| bossDmg | Schaden gegen Count 909 | % | no | |
| magnet | Pfand-Anziehung | % | no | |
| knock | Rückstoß | % | no | |
Stat formatting: `fmtStat` = sign (+ or the real minus sign U+2212) + abs(round(v*10)/10) + unit + " " + name (L1838). `fmtVal` = sign + abs value + (" " + unit if unit) (L1858).

### Derived gameplay stats `statsFromRun` (L1981-2014) - formulas
| field | formula |
|---|---|
| maxHp | max(1, round(raw.maxHp)) |
| regen | max(0, raw.regen) |
| lifesteal | max(0, raw.lifesteal/100) * (bloodMoon ? 2 : 1) |
| dmgMul | max(0.1, 1 + raw.dmgPct/100) |
| katanaDmg | raw.meleeDmg (flat add) |
| pistolDmg | raw.rangedDmg (flat add) |
| fireRate | max(0.25, 1 + raw.atkSpeed/100) |
| katanaRate | = fireRate |
| crit | max(0, raw.crit/100) |
| pistolRange | max(0.3, 1 + raw.range/100) |
| katanaRange | max(0.5, 1 + raw.range/200) (range affects katana half as strong) |
| armor | raw.armor |
| speed | max(0.3, 1 + raw.speed/100) |
| luck | raw.luck/100 |
| interest | max(0, raw.interest)/100 |
| dodge | clamp(raw.dodge/100, 0, 0.6) |
| critDmg | raw.critDmg/100 |
| elemMul | 1 + raw.elemPct/100 |
| dashCd | 5000 ms * (1 - min(0.6, -raw.dashCdPct/100)) (base dash cooldown 5000 ms, max -60 %) |
| dashDist | 1 + raw.dashDist/100 |
| ultGain | raw.ultGain/100 |
| ultDmg | 1 + raw.ultDmg/100 |
| ultRadius | 1 + raw.ultRadius/100 |
| bossDmg | 1 + raw.bossDmg/100 |
| magnet | raw.magnet/100 |
| knock | raw.knock/100 |
| markChance | min(1, 0.4 * (1 + max(-100, raw.luck)/100)) - base 40 % Pfandmarken drop chance per kill, scaled by Luck |

Armor (L2018): `armorFactor(a) = a>=0 ? 1/(1+a/15) : (15-2a)/(15-a)` (15 armor = half damage; negative armor increases damage). Damage taken is multiplied by this factor.
Regeneration (L2020): `regenInterval(r) = r<=0 ? Infinity : 5 / (1 + (r-1)/2.25)` seconds per 1 HP (Brotato). Note the comment L1955 "Heilung nach jeder Welle (Start: keine)" - regen default 0; see player section for actual usage.
Boolean/flag fields `baseStats()` (L1959-1967) with defaults: fan 0, pierce 0, backSlash false, markBonus 0, dashCut false, freeReroll false, waveAttack false, doubleShot false, whirl false, ricochet 0, bassDash false, dashCharges 1, ultEcho false, chain false, strobe false, secondLife false, bladeStorm false, bloodMoon false, ultCost 40, dropBass false, shadow false, burn false, hail false, goldFlask false, danceKing false, autoCollect false, discount 0, standArmor 0, shards false, poppers false, afterhour false, fog false, disco false, awareness false, laser false, unbreakable false.
XP curve (L2023): `xpNeeded(level) = 10 + level*5` (level = current level, starting at 0 -> first level-up needs 10 XP; see 6B for how `level` is indexed).

### Level-up upgrades (13 base stats, L1842-1862)
Offer: one of 4 cards per level-up; rarity tier = index 0..4 (common..mythic). Value formula `upgradeValue(up, tier)`: for **full** upgrades (`u_kdmg, u_pdmg, u_armor, u_steal`): `base*(tier+1)`; for all others: `ceil(base*(tier+1)/2)`.
| id | stat | base | common (t0) | uncommon | rare | legend | mythic | icon |
|---|---|---|---|---|---|---|---|---|
| u_hp | maxHp | 10 | +5 | +10 | +15 | +20 | +25 | s_heart |
| u_regen | regen | 5 | +3 | +5 | +8 | +10 | +13 | - |
| u_steal | lifesteal | 1 | +1 | +2 | +3 | +4 | +5 | n04 |
| u_dmg | dmgPct | 4 | +2 | +4 | +6 | +8 | +10 | - |
| u_kdmg | meleeDmg | 1 | +1 | +2 | +3 | +4 | +5 | g02 |
| u_pdmg | rangedDmg | 1 | +1 | +2 | +3 | +4 | +5 | - |
| u_atk | atkSpeed | 5 | +3 | +5 | +8 | +10 | +13 | g01 |
| u_crit | crit | 2 | +1 | +2 | +3 | +4 | +5 | n07 |
| u_range | range | 10 | +5 | +10 | +15 | +20 | +25 | g05 |
| u_armor | armor | 1 | +1 | +2 | +3 | +4 | +5 | s_armor |
| u_speed | speed | 3 | +2 | +3 | +5 | +6 | +8 | g04 |
| u_luck | luck | 5 | +3 | +5 | +8 | +10 | +13 | - |
| u_interest | interest | 3 | +2 | +3 | +5 | +6 | +8 | s_interest |
(Values computed from the formula: ceil(base*(t+1)/2); e.g. base 5: ceil(2.5)=3, 5, ceil(7.5)=8, ceil(10)=10, ceil(12.5)=13.) The upgrade name = the stat name; description = formatted value only (e.g. "+10" or "+5 %").

## 6C. XP and kill rewards (consolidated)
| source | XP | ult points | Pfandmarken |
|---|---|---|---|
| raver | 1 | 1 | 1 x (40 % chance base) |
| raver_glow | 2 | 2 | 1 |
| raver_tank | 3 | 3 | 5 |
| raver_thrower | 2 | 4 | 2 |
| Boss defeat | 20 | 10 | 30 (guaranteed, no luck roll) |
Pfandmarken drop: `P(drop) = markChance = min(1, 0.4*(1+luck))`; on success amount = marks * (1 + markBonus), integer part always + fractional part as probability. Expected marks per raver kill at luck 0 = 0.4. Ult points gained x(1+ultGain). Spec changes (fewer enemies) require multiplying XP and marks (documented elsewhere).
XP curve: level L -> L+1 needs 10+5L XP (0->1: 10, 1->2: 15, ..., 9->10: 55, 19->20: 105). Cumulative XP to reach level L = 10L + 5L(L-1)/2. Level-up shows "LEVEL <n>" where n = level - pending + 1.
Level-ups are queued (`pendingLevels`), chosen during intermission (see 10B). Max level: none.

## 7A. Enemies (reference L2095-2106, L3042-3460)
### Base table `ENEMIES` (L2095-2100). hp is multiplied by `hpScale(wave)` (rounded to 0.1) at spawn: `e.hp = round(def.hp * hpScale(wave) * 10)/10` (L3097). Enemy damage multiplier: see `enemyDmg()` (section 7C).
| key | German/Display | hp | speed px/s | contact dmg | Pfandmarken (marks) base | ult points | xp | collision body [w,h,offX,offY] | spawn weight | flags |
|---|---|---|---|---|---|---|---|---|---|---|
| raver | Raver (basic vampire) | 5 | 40 | 10 | 1 | 1 | 1 | [16,18,8,13] | 1 | - |
| raver_glow | Glowstick-Raver | 4 | 72 | 8 | 1 | 2 | 2 | [12,18,10,12] | 0.7 | zigzag, toxic |
| raver_tank | Tank | 16 | 26 | 15 | 5 | 3 | 3 | [24,20,4,11] | 0.35 | knock (hits push player), immune to knockback |
| raver_thrower | Thrower (bottle) | 8 | 36 | 6 | 2 | 4 | 2 | [14,18,9,13] | 0.3 | ranged |
Sprite frames are 32 px wide (eyes use x flipped as 31 - ex); eye glow positions `EYES` (L2101-2106): raver [[13,13],[18,13]], glow [[13,13],[18,13]], tank [] (sunglasses, no glowing eyes), thrower [[13,11],[18,11]]. Eyes are visible only in blackout (red halo scale 4 tint 0xff2234 alpha .35 additive, core tint 0xff4050). Shadow ellipse under enemy: 18x5 (tank 28x5), colour 0x0e0e12, at y+15.
Type availability by wave (`waveTypes`): w1-10 raver; w11-20 raver + thrower; w21-30 + tank; w31+ + glow. Weighted pick uses the `weight` column among available types (so e.g. w31+: weights 1, 0.3, 0.35, 0.7 total 2.35).
### Spawning (`updateSpawning`, L3043-3056)
- Runs only in state 'wave', not on boss waves(see boss). Timer `nextSpawnAt`: first spawn at wave start + 1200 ms. progress = clamp(1 - (waveEndsAt - now)/total, 0, 1) where total = waveDuration*1000.
- Each tick: `nextSpawnAt = now + spawnInterval(wave) * (1 - 0.5*progress)` (spawn interval halves by the end of the wave); if active enemies >= maxAlive(wave) -> skip. Else choose exit, `n = groupSize(wave) + floor(progress * 2)` enemies, flash the exit sign (green 0x28e66e rect 26x10 at the sign, alpha toggles 10x per second, plus ellipse 60x24 at the spawn point, for 1000 ms), then after 1000 ms (if still wave and not ended) spawn n enemies at `spawn.x + rand(-14,14)`, `spawn.y + rand(-4,4)`, each with an independently weighted random type.
- Exit pick (L3058-3066): weight_i = 0.35 + (d_i/100)^2 where d_i = distance from the exit's spawn point to the player -> farther exits are more likely.
- Spawn-in: alpha 0->1 over 300 ms (`spawning=true`, cannot hurt or be hit while spawning).
- Enemy bodies collide with walls (`walls` group) and with each other; also world bounds.
- Initial `nextThrow = now + (2500 + rand*2000)/tempo` ms.
### AI (`updateEnemies`, L3125-3165) - all enemies chase the player (or the decoy if the player is hidden by Darkroom 'shadow'; decoy position `this.decoy`)
- Slow factor: `slow = 0.5` while Strobe-Blendung active (`strobeSlowUntil`), x0.5 while in Nebelmaschine fog (`fogUntil`), times global `tempo` (0.7-1.5). Velocity = direction * def.speed * slow * fog * tempo.
- Hypnotised (`hypnoUntil > now`): velocity 0, sways with angle sin(now/110 + x)*12, deals no contact damage, can still be damaged.
- Direct pursuit: unit vector toward player; if `blocked` by a wall on left/right: vx*=0.2 and vy = sign(dy||1) (slide); blocked up/down: vy*=0.2, vx = sign(dx||1).
- **zigzag** (glow raver): adds perpendicular component `sin(now*0.008 + phase)*0.9` to heading.
- **ranged** (thrower): if distance < 110 flee (reverse direction); else if distance < 160 strafe (perpendicular, 0.6 weight); throws a bottle when `now > nextThrow && dist < 210 && player not hidden`: next throw in `(3800 + rand*1200)/tempo` ms.
- Knockback: `knockUntil` -> velocity = (knockVx, knockVy) (see damage).
- Burning (Feuerzeug, L3159): every 1000 ms deals 2 damage with source 'burn' (burn lasts 3000 ms; first tick 1000 ms after the hit; element damage mult).
- Contact damage (`touchEnemy`, L3175-3183): player body overlaps enemy body, enemy not spawning/dying, state 'wave', player not in Darkroom 'shadow' phase, enemy not hypnotised -> `hurtPlayer(enemyDmg(def.dmg))`. Tank (`knock`) additionally pushes the player: velocity 220 px/s for 140 ms in the direction away from the enemy. Hit rate is bounded by the player's i-frames (600 ms).
### Thrower bottle (`throwBottle`, L3185-3212)
Targets the player's predicted position: `tx = px + vx*0.15`, `ty = py + 14 + vy*0.15`. Flight time 950 ms (arc height 50 px, spin 720 deg), landing marker: red ellipse 6x3 stroke growing x2.4 over 950 ms. On landing: sfx shatter, 8 sparks (alternating brown 0x6a4a2a / glass 0xd8f0e0), damage = `enemyDmg(def.dmg)` (6 base) if `hypot(fx-tx, (fy-ty)*1.5) < 13` where (fx,fy) = player feet (x, y+14). Not interruptible by killing the thrower (tween continues); removed at endWave. sfx 'throw' on launch.
### Death (`killEnemy(e, reward)`, L3384-3429)
- On reward kill: `addUlt(def.ult)` unless the last hit source was `'ult'`; `gainXp(def.xp)`; Pfandmarken: with probability `markChance` (=min(1, 0.4*(1+luck))) amount = def.marks*(1 + markBonus) -> n = floor(amount) + (1 with prob frac(amount)); each drops at (x + rand(-6,6), y + 10 + rand(-4,4)); Blutmond: +3 s speed buff; Staubexplosion (`chain`): after 60 ms deal 2 damage (source 'chain') to all enemies within 34 px.
- Dust animation: 22 particles colours [0x8a827a,0xa89f94,0x6e6760,0xc2b8aa], enemy tinted 0x9a9088, squashes in 380 ms; sfx 'dust'; ellipse dust pile 14x4.
- Glow raver death (`toxic`, only when rewarded and in wave): spawns a **toxic puddle** at (x, y+16): ellipse 30x11 (outer 0x1fa64a alpha .45, inner 20x7 0x6dff7a additive); lasts 4500 ms; damages the player for **4** (through armor/i-frames via hurtPlayer) when the player's feet (x, y+16) are inside the ellipse `((fx-x)/15)^2 + ((fy-y)/6)^2 < 1` (L3452). Cleared at end of wave.
- Unrewarded kills (end of wave sweep) give nothing.
### 7B. Damage dealt to enemies (`damageEnemy(e, base, knockAngle, source)`, L3359-3382)
`dmg = base * testMul(1; test mode 10) * stats.dmgMul`; element sources `['burn','toxic','shock','holy','fire']` additionally `* elemMul`; danceKing red phase and state wave `* 1.3`; crit if source != 'burn' and rand < stats.crit: `dmg *= (2 + stats.critDmg)`; lifesteal: for non-element, non-'chain' sources, if `now >= stealReady` and rand < stats.lifesteal -> heal 1 and `stealReady = now+100` (max 1 heal per 100 ms); then `dmg = round(dmg*10)/10`; `hp -= dmg`; sfx crit/hit (none for burn); tint 0xff5a68 for 80 ms; floating text `"-dmg"` white or `"!dmg"` yellow #ffd628 for crits at (x, y-20).
Knockback (if knockAngle given and enemy not `knock`-flagged tank): speed `70 * (1 + (source=='pistol' ? stats.knock : 0))` for 80 ms. Pistol hit with `burn` flag: burn 3000 ms. Death at hp <= 0.
Note: `katanaDmg`/`pistolDmg` flat bonuses are added in the attack code (see section 4).

## 8A. Run / wave rules (L2108-2114, L2555-2700)
| rule | formula | ref |
|---|---|---|
| TOTAL_WAVES | 40 | L2108 |
| waveDuration(w) | 30 s for w<=20, 45 s for w>20 (boss waves: no timer, ends when boss is done) | L2109 |
| waveTypes(w) | raver always; +thrower from w>=11; +tank from w>=21; +glow from w>=31 | L2110 |
| hpScale(w) | (1.05^10)^floor((w-1)/10) = 1.62889^floor((w-1)/10): waves 1-10 x1.0, 11-20 x1.629, 21-30 x2.653, 31-40 x4.322 (endless continues the formula) | L2111 |
| spawnInterval(w) | max(0.55, 2.0 - w*0.04) s: w=1 1.96 s ... w=36+ 0.56... clamps at w=36.25 -> 0.55 s | L2112 |
| groupSize(w) | 1 + floor(w/5) | L2113 |
| maxAlive(w) | 20 + 2w (spec changes to 10 + w) | L2114 |
| first spawn | wave start + 1200 ms | L2559 |
| isBossWave(w) | w % 10 == 0 (10, 20, 30, 40, and 50, 60... in endless) | L2178 |
Wave flow: `startWave(n)`: state='wave', waveEndsAt = now + duration; hides house lights/bar glow; music un-ducked; HUD wave text; sfx 'wavestart'; scatterDecor; clearChest; reset timed effects; if coffin decor -> boss leaves coffin; boss wave: `waveEndsAt = Infinity`, banner "Welle N · COUNT 909", timer shows "BOSS", boss fight starts after 900 ms (boss at DJ desk) or 1700 ms (after coffin); else banner "Welle N" and timer shows duration (L2555-2582).
`endWave()` (L2584-2634): clears shards, poppers; Afterhour-Ticket adds random grey (tier 0) upgrade (floating text pink #ff6ad5 after 1300 ms); clear boss attacks/toxic; hide boss bar; **kill all remaining enemies (no drops, `killEnemy(e,false)`)**; remove bottles and wave shots; Pfandmarken lying on the floor: with autoCollect -> all collected (+N Pfand, sfx pfand); otherwise unless goldFlask 40 % (round(lying*0.4)) randomly vanish ("-N Pfand verschwunden"); the rest stay on the floor for the intermission; **Interest**: `floor(marks * stats.interest)` added (text "+N Zinsen" after 700 ms); if wave == 40 and not endless -> state 'won', save cleared, best saved, win screen, sfx 'win'; else sfx 'waveclear', intermission.
`enterIntermission(fresh)` (L2637-2663): state 'intermission', blackout off, lights on (houseLights rect 0xfff1dc alpha 0.13), bar glow on, player stops, music ducked to 0.12; **no full heal**: `hp += round(stats.regen)` after each wave (regen stat = HP per wave; text "+N Leben" green after 400 ms); shop offers rolled (4); `showIntermission`; boss waves spawn a **chest** (see 9/10); level-up screen opens automatically if pendingLevels > 0; `saveRun()`; banner "Welle N geschafft". Next wave starts via button/Space (`continueRun`: only if intermission or shop open; not while level-up is open).
Game over (L2695-2705): state gameover, player grey tint 0x777777, sfx gameover, blackout off, **dance party** (all live enemies walk at 60 px/s to dance spots in front of the DJ and dance in beat), save cleared, `best = saveBest(wave-1)`; screen shows reached wave and best. Best wave key `clubBestWave` = max(reached waves completed).
Abort run: saves best (max(0, wave-1)), clears save, restarts the scene to start screen (L2800-2814). `newRun()` restarts with RUN_START='new'.
Test mode jump (L2666-2687): jump to wave n (1..999); if n > 40 endless=true; resets HP to max, removes boss, starts wave n.
Pause (`openSettings`, L2828-2851): only in states other than gameover/won; if state 'wave' -> 'paused', physics + tweens paused; on close waveEndsAt and nextSpawnAt shifted by paused duration.

## 8B. Endless mode (L4222-4240)
After wave 40 and the win screen, "Endlos weiter" (`continueEndless`): `endless = true`; boss statue fades; boss returns to 'coffin' state (hidden), banner "ENDLOS-MODUS", sfx 'waveclear', enters intermission (fresh). HUD shows "Welle N · Endlos · BPM". Rules in endless:
- `waveTotal()` = 0 (no cap); waves continue with the same formulas (waveDuration 45 s, hpScale keeps growing x1.629 per 10 waves, spawnInterval at floor 0.55 s, groupSize 1+floor(w/5), maxAlive 20+2w, all 4 types).
- Enemy damage: `enemyDmg(d) = round(d * (1 + 0.05 * max(0, wave - 40)))` (+5 % per wave beyond 40; applies to contact damage and bottle damage).
- Boss waves every 10th wave (50, 60, ...): see 9A scaling (HP x(1+0.6n), dmg x(1+0.2n)); each boss defeat -> coffin + chest; boss at wave 50+ uses fight index 3 attacks.
- Game over saves best wave. Endless flag is saved in the run save.
- No win screen again. Best score key `clubBestWave`.

### 8C. Computed wave table (from the formulas above; boss waves have no regular spawns)
| wave | duration s | types | hpScale | spawnInterval s (start -> end of wave) | group size (start -> end) | maxAlive (orig) | raver HP | tank HP |
|---|---|---|---|---|---|---|---|---|
| 1 | 30 | raver | 1.000 | 1.96 -> 0.98 | 1 -> 3 (end: +floor(2*progress)) | 22 | 5.0 | 16.0 |
| 2 | 30 | raver | 1.000 | 1.92 -> 0.96 | 1 -> 3 (end: +floor(2*progress)) | 24 | 5.0 | 16.0 |
| 5 | 30 | raver | 1.000 | 1.80 -> 0.90 | 2 -> 4 (end: +floor(2*progress)) | 30 | 5.0 | 16.0 |
| 9 | 30 | raver | 1.000 | 1.64 -> 0.82 | 2 -> 4 (end: +floor(2*progress)) | 38 | 5.0 | 16.0 |
| 10 BOSS | - | raver | 1.000 | 1.60 -> 0.80 | 3 -> 5 (end: +floor(2*progress)) | 40 | 5.0 | 16.0 |
| 11 | 30 | raver+thrower | 1.629 | 1.56 -> 0.78 | 3 -> 5 (end: +floor(2*progress)) | 42 | 8.1 | 26.1 |
| 15 | 30 | raver+thrower | 1.629 | 1.40 -> 0.70 | 4 -> 6 (end: +floor(2*progress)) | 50 | 8.1 | 26.1 |
| 20 BOSS | - | raver+thrower | 1.629 | 1.20 -> 0.60 | 5 -> 7 (end: +floor(2*progress)) | 60 | 8.1 | 26.1 |
| 21 | 45 | raver+thrower+tank | 2.653 | 1.16 -> 0.58 | 5 -> 7 (end: +floor(2*progress)) | 62 | 13.3 | 42.5 |
| 25 | 45 | raver+thrower+tank | 2.653 | 1.00 -> 0.50 | 6 -> 8 (end: +floor(2*progress)) | 70 | 13.3 | 42.5 |
| 30 BOSS | - | raver+thrower+tank | 2.653 | 0.80 -> 0.40 | 7 -> 9 (end: +floor(2*progress)) | 80 | 13.3 | 42.5 |
| 31 | 45 | raver+thrower+tank+glow | 4.322 | 0.76 -> 0.38 | 7 -> 9 (end: +floor(2*progress)) | 82 | 21.6 | 69.2 |
| 35 | 45 | raver+thrower+tank+glow | 4.322 | 0.60 -> 0.30 | 8 -> 10 (end: +floor(2*progress)) | 90 | 21.6 | 69.2 |
| 36 | 45 | raver+thrower+tank+glow | 4.322 | 0.56 -> 0.28 | 8 -> 10 (end: +floor(2*progress)) | 92 | 21.6 | 69.2 |
| 39 | 45 | raver+thrower+tank+glow | 4.322 | 0.55 -> 0.28 | 8 -> 10 (end: +floor(2*progress)) | 98 | 21.6 | 69.2 |
| 40 BOSS | - | raver+thrower+tank+glow | 4.322 | 0.55 -> 0.28 | 9 -> 11 (end: +floor(2*progress)) | 100 | 21.6 | 69.2 |
| 41 | 45 | raver+thrower+tank+glow | 7.040 | 0.55 -> 0.28 | 9 -> 11 (end: +floor(2*progress)) | 102 | 35.2 | 112.6 |
| 50 BOSS | - | raver+thrower+tank+glow | 7.040 | 0.55 -> 0.28 | 11 -> 13 (end: +floor(2*progress)) | 120 | 35.2 | 112.6 |
| 60 BOSS | - | raver+thrower+tank+glow | 11.467 | 0.55 -> 0.28 | 13 -> 15 (end: +floor(2*progress)) | 140 | 57.3 | 183.5 |
Per-tick spawn count = groupSize + floor(progress*2) where progress goes 0..1 over the wave (so +0, +1 from 50 % progress, +2 only at exactly 100 %). Enemy count per wave is limited by maxAlive, not by a quota; waves are timed, not kill-quota based. The 4 spawn exits are chosen by distance weighting (far exits likelier).

## 9A. Boss "Count 909" (a.k.a. Bvici in the spec; in the code the boss name is **COUNT 909**; reference L2168-2178, L4222-4634)
The spec calls him "Bvici"; the HTML only ever says "Count 909" / "COUNT 909" (UI strings, bar name, banners, item "Backstagepass: Mehr Schaden gegen Count 909"). Treat "Bvici" as the new name/skin if desired; localization key `boss.name` = "COUNT 909" in DE. NOTE: ambiguity - no code mentions Bvici.
### Constants `BOSS` (L2169-2177)
| field | value |
|---|---|
| hp per fight | [300, 550, 850, 1300] (fights 1-4 = waves 10, 20, 30, 40) |
| dmgMul per fight | [1, 1.2, 1.4, 1.6] |
| pace per fight | [1, 0.85, 0.72, 0.6] (smaller = faster attacks) |
| contact damage | 15 |
| disc damage | 12 |
| bass damage | 20 |
| scratch damage | 18 (declared, but the scratch dash only does contact damage via the overlap = `contact` 15; no separate 18 hit found) |
| home (feet behind the desk) | (320, 66) |
| coffin | (263, 60) |
| floorY (landing on dance floor) | 150 |
`fight` index = `min(3, max(0, wave/10 - 1))` (L4243). All damage to the player = `round(base * bossDmgMul())`, `bossDmgMul = BOSS.dmgMul[fight] * (1 + 0.2*n)`, `n = max(0, floor(wave/10) - 4)` (L4226). Boss HP = `round(BOSS.hp[fight] * bossHpMul())`, `bossHpMul = 1 + 0.6*n` (L4227). So endless boss waves 50, 60, 70...: fight index stays 3; HP 1300 x1.6, x2.2, x2.8...; damage mul 1.6*1.2, 1.6*1.4 ...
Boss wave properties: wave 10/20/30/40 (every `w%10==0`), no timer (`waveEndsAt=Infinity`), HUD timer text "BOSS"; no regular spawns (only Crowd Call spawns). The wave ends only when the boss is defeated.
### Arc: DJ -> fight -> flee into coffin (fights 1-3) / petrify (fight 4)
1. Normal waves: the boss stands behind the DJ desk (sprite `boss` at (320, 66), origin bottom-centre, depth -6000), bobbing to the beat: `x = 320 + side*2*sin(frac*PI)`, `y = 66 + (frac<0.3 ? 2 : 0)`, angle `side*3*sin(frac*PI)`, side alternates each beat.
2. Boss wave start: banner "Welle N · COUNT 909"; after 900 ms (if he was at the DJ desk) or 1700 ms (if he was in the coffin: first `bossLeavesCoffin`: sfx 'coffin', fades in at coffin (263,60) in 250 ms, flashes red rectangle 22x50, then tweens to home (320,66) in 500 ms after 300 ms) `startBossFight()` (L4261).
3. startBossFight: physics sprite at (320, 42) [home.y - 24], body 28x34 offset (10,12), HP as above, phase 1, first attack timer = now + 1500 ms, but he first jumps: `bossJumpToFloor` (delay 300 ms, duration 650 ms, Sine.InOut, arc 40 px) to (320, 150) while **invulnerable** and busy; on landing camera shake 220 ms 0.01, blue ring FX radius 50 (0x7fd8ff), invuln off, `nextAttack = now + 1200`. Camera shake 250 ms 0.008 at start, floating text "COUNT 909" (#7fd8ff). Boss bar shown.
4. Collision: boss collides with `walls` after landing (not with pillars specially). Contact: if the player overlaps him and he is not invulnerable/dead and the player is not hidden (shadowUntil): `hurtPlayer(round(15 * bossDmgMul))` (rate limited by 600 ms i-frames).
5. Death (`defeatBoss`, L4575): +20 XP (flat via gainXp(20)), +10 ult points, 30 Pfandmarken drop around him (x +-22, y+20 +-10), all remaining enemies killed without reward, attacks cleared, camera shake 300/0.012.
   - Fights 1-3 (waves 10/20/30; and endless waves handled as fight 3? In endless `wave === TOTAL_WAVES` is false so flee path is used): banner "COUNT 909 FLIEHT IN SEINEN SARG"; if on the floor he jumps back to the desk (400 ms delay, 500 ms, arc 40) then runs to the coffin (380 ms, Quad.In), flash, fades (200 ms), `bossDecor='coffin'` (boss hidden), after 700 ms `endWave()` -> intermission with chest. Sfx 'flee'.
   - Fight 4 (wave 40, not endless): banner "COUNT 909 IST VERSTEINERT", tinted grey 0x8a8a92 stone statue stays where he died (`bossDecor='stone'`), 24 grey dust particles, sfx 'petrify'; after 2600 ms `endWave()` -> win screen. If the player chooses "Endlos weiter" the statue flashes the coffin and fades; the boss returns to 'coffin' state and will rise again at wave 50.
   - **There is no phase 2 in the live code**: `bossPhase2()` exists (banner "PHASE 2", sfx 'phase2', tint cyan, nextAttack<=now+700) but is never called ("keine Phase 2 mehr: der Boss ändert sich nur von Kampf zu Kampf", L4322). `phase` stays 1; the `phase === 2` attack lists and `0.8` pace factor are dead code. Port: implement phase 1 only (optionally keep phase 2 hooks).
### Movement (L4378-4395)
Phase 1 behaviour: while not busy/dashing, wanders: picks a random point x in [60,520], y in [120,310], re-picks every 3000 ms or when within 8 px; speed 50 px/s; flips sprite toward target. (Chase code with speed 62 px/s toward the player/decoy exists for phase 2 only.) While `busy` velocity 0.
### Attack scheduling (L4361-4405)
`nextAttack = now + (fight==0 ? 1900 : 2600) * pace[fight] * (phase2 ? 0.8 : 1)` ms after each attack start. Attack list is cycled by `attackIdx`:
| fight | waves | phase-1 list |
|---|---|---|
| 0 | 10 | ['discs'] |
| 1 | 20 | ['discs','discs','scratch'] |
| 2 | 30 | ['discs','bass','discs','scratch'] |
| 3 | 40+ | ['discs','bass','scratch','discs','crowd'] |
Delay between attacks: fight 0: 1900 ms; fight 1: 2600*0.85 = 2210 ms; fight 2: 2600*0.72 = 1872 ms; fight 3: 2600*0.6 = 1560 ms.
### Attacks
**Discs (`bossDiscs`, L4409-4446)**: sfx 'disc'. Aim at the player. Random style: kurz (5 discs, spread 0.4 rad, out time 0.35 s), mittel (3, 0.35, out 0.6 s), weit (2, 0.18, out 1.0 s, speed 260), gemischt (4, 0.3, out times cycling [0.35,0.6,1.0]); +1 disc for fights 2 and 3 (index >= 2). Disc speed 220 px/s (260 for weit). Fan: angle = base + (k - (n-1)/2)*spread. Spawn at (boss.x+14, boss.y-6). Boomerang: after `out` seconds `back=true`: velocity eases toward the boss at speed 280 (`v += (target - v)*min(1, dt*4)`), disc destroyed within 14 px of the boss or after 4 s. Disc rotates 900 deg/s. Hit if distance to player (x, y+4) < 11 -> `hurtPlayer(round(12 * dmgMul))`, one hit per disc. Discs are not blockable by walls. Texture 11x11.
**Scratch dash (`bossScratch`, L4505-4530)**: boss stops (busy), computes direction to player; draws a red warning line (width 3, 0xe61e30 alpha .6, blinking 3x at 100 ms) from (x, y+10) over length `420 * dashTime/1000` (357 px for fights 0-1 -> dashTime 850 ms, 420 px for fights 2+ -> 1000 ms); after **650 ms** warning the boss dashes at **420 px/s** for dashTime (850 ms fights index 0-1, 1000 ms index >= 2) in the locked direction (sfx 'scratch'); damage = contact (15 * dmgMul) via overlap while dashing; afterwards stops and resumes. Boss collides with walls during the dash.
**Bass drop (`bossBass`, L4449-4502)**: sfx 'bass'; boss stops (busy) for a 900 ms telegraph: blue ellipse 70x30 at (x, y+24) pulsing; then camera shake 300 ms 0.012 and a **ring** expands: radius = 420*k (k=(t)/1500 ms), drawn as ellipse (2r x 1.3r), blue 0x3c8cff width 8; damage band: ring hits the player if `|dist - rad| < 8` where dist = `hypot(fx-cx, (fy-cy)/0.65)` with feet (x, y+14), once per ring, damage `round(20*dmgMul)`; **cover**: not hit if the line from ring centre to the player feet passes through a pillar's lower half (`behindPillar`: sampled x in [px-2, px+35], y in [py+14, py+50]); fight index 3 spawns a second ring 450 ms later. Ring lifetime 1500 ms. Boss is busy only during the 900 ms telegraph.
**Crowd call (`bossCrowd`, L4533-4545)**: floating text "CROWD CALL!" (#28e66e), sfx 'crowd'; for each of the 4 exits: flash then after 1000 ms spawn `2 + fight` enemies (fight 3: 5 each = 20 total) of random wave type (`pickType` with the current wave's type list) at the exit; only if boss alive and state wave. Boss not busy (continues moving).
### Boss damage taken (`damageBoss(base, source)`, L4306-4323)
Ignored while `invuln` or dead. `dmg = base * testMul * dmgMul * bossDmg(stat)`; element sources `* elemMul`; Dance King red `* 1.3`; crit (2+critDmg); lifesteal as normal; HP bar updates; hit flash tint 0xff5a68 for 70 ms; sfx 'bosshit' / 'crit'. Sources that can hit the boss: pistol bullets (hitbox overlap), katana (reach r+22, centre y+6), wave shot, blast (ult etc., within R+16), laser 15, dash bite 5. Not hit by: burn, chain, shard, disco bullets (disco bullets do count as pistol overlap with `bullet.dmg`). 
Boss visuals: sprite 'boss' 40 px wide area (body 28x34), name label "COUNT 909" in cyan #7fd8ff; bar fill gradient 90deg #3c8cff -> #7fd8ff.
Boss rewards: 30 Pfandmarken + 20 XP + 10 ult points + treasure chest at (320, 210) in the following intermission (see 10C). Fight 4 = win.

## 10A. Pfand-Items (shop items, `ITEMS`, L1865-1947)
All items have `max = 1` (L1948: each item can be owned once -> "stacking" is by buying different items; no duplicates). Each item adds listed `stats` to raw values (a stat change, + or -) and may set a flag via `apply`. `r` = rarity index, `elem` = element tag used for icons/colour (licht, blut, bass, feuer, heilig). Price = base price here; actual price formula in 10B.
### Häufig (r0)
| id | German name | description (German) | stats | price | flag / apply |
|---|---|---|---|---|---|
| n01 | Konfettikanone | Jede Salve +2 Schüsse im Fächer | rangedDmg -1 | 15 | fan += 2 |
| n03 | Spiegelwand | Katana schlägt nach vorne und hinten | atkSpeed +5 | 15 | backSlash |
| n09 | Stammgast | 1 kostenloses Neuwürfeln pro Shop-Besuch | luck +5 | 12 | freeReroll |
| b04 | Flipperautomat | Kugeln prallen einmal von Wänden und Säulen ab | range +10 | 18 | ricochet = 1 |
| b10 | Strobo-Blendung (licht) | Alle 6 s blendet ein Strobo-Blitz: Gegner 1,5 s halb so schnell | crit +3 | 15 | strobe |
| n08 | Pogo (blut) | Du dashst durch Gegner hindurch und beißt jeden (5 Schaden) | lifesteal +2 | 18 | dashCut |
| i_atem | Ventilator | Dash lädt schneller nach | dashCdPct -25, speed +3 | 14 | - |
| i_sprung | Plateau-Boots | Der Dash trägt dich weiter | dashDist +30, speed +2 | 12 | - |
| i_nase | Greifzange | Pfand fliegt dir aus größerer Entfernung zu | magnet +60, luck +5 | 12 | - |
| i_knock | Bassbox | Kugeln stoßen Gegner deutlich weiter weg | knock +60, rangedDmg +1 | 14 | - |
| i_speedult | Speed | Die Ult lädt viel schneller | ultGain +25, armor -1 | 15 | - |
| i_jacke | Bikerkutte | Schwer, aber schützt | armor +3, speed -3 | 16 | - |
| i_weste | Awareness-Weste | Neon-Pink, sicher ist sicher | maxHp +25, speed -3 | 16 | - |
| c01 | Gästeliste | Alle Shop-Preise -10 % | luck +3 | 14 | discount += 0.10 |
| c02 | Ohrstöpsel | (no desc) | armor +2, range -5 | 12 | - |
| c03 | Leitungswasser | | regen +10, maxHp +3 | 12 | - |
| c04 | Kaugummi | | atkSpeed +6, armor -1 | 12 | - |
| c05 | Sonnenbrille | | range +15, speed -3 | 12 | - |
| c06 | Glitzer | | luck +10, maxHp -3 | 12 | - |
| c07 | Handfächer | | speed +6, meleeDmg -1 | 12 | - |
| c08 | Eintrittsstempel | | maxHp +6, regen +5 | 14 | - |
| c09 | Kippe | | dmgPct +6, regen -5 | 12 | - |
| c10 | Garderobenmarke | | interest +5, speed -2 | 14 | - |
| c11 | Türsteher-Handschuhe | | meleeDmg +2, knock +25, atkSpeed -3 | 14 | - |
| c12 | Pfandtüte | | magnet +50, luck +3 | 12 | - |
### Ungewöhnlich (r1)
| id | German name | description | stats | price | flag |
|---|---|---|---|---|---|
| b01 | Kick-Drum (bass) | Rechtsklick mit Katana: rote Welle als Fernangriff | meleeDmg +1 | 30 | waveAttack |
| b03 | Drehteller | Jeder 4. Katana-Hieb trifft rundherum | armor +1 | 30 | whirl |
| b06 | Stagedive (bass) | Am Ende jedes Dashs landest du mit einer Schockwelle (8 Schaden) | speed +5 | 30 | bassDash |
| b07 | Turnschuhe | 2 Dash-Ladungen | speed +5 | 35 | dashCharges = 2 |
| b09 | Staubexplosion | Zerfallende Vampire explodieren (2 Schaden rundherum) | dmgPct +5 | 32 | chain |
| l08 | Feuerzeug (feuer) | Pistolen-Treffer setzen Gegner in Brand: 2 Schaden/s für 3 s | rangedDmg +1 | 35 | burn |
| i_ausw | Tanzschritt (icon u_dodge) | Du weichst Treffern öfter aus | dodge +10, maxHp -5 | 28 | - |
| i_wucht | Stahlkappen | Krits treffen viel härter | critDmg +50, crit +2 | 30 | - |
| i_elem | Neonfarbe | Feuer, Gift, Strom und Heilig machen mehr Schaden | elemPct +30 | 30 | - |
| i_ultw | Lautsprecherturm | Größere, stärkere Ult | ultDmg +30, ultRadius +15 | 32 | - |
| i_boss | Backstagepass | Mehr Schaden gegen Count 909 | bossDmg +25, dmgPct +2 | 28 | - |
| c13 | Pappe | | dmgPct +15, armor -3 | 28 | - |
| c14 | Blue Punisher | | atkSpeed +8, speed +5, maxHp -8 | 28 | - |
| c15 | Club-Mate | | atkSpeed +10, regen -10 | 26 | - |
| c16 | Bauchtasche | | interest +10, luck +5, speed -3 | 30 | - |
| c17 | Laserpointer | | range +20, crit +4, meleeDmg -1 | 28 | - |
| c18 | Lederharness | | armor +3, maxHp +6, speed -4 | 28 | - |
| c19 | Blutkonserve | | lifesteal +3, maxHp +5, regen -10 | 30 | - |
| c20 | Stammplatz | Solange du stillstehst: +6 Rüstung | speed -3 | 26 | standArmor += 6 |
| c21 | Scherben | Alle 10 s bleibt eine Scherbe liegen: 10 Schaden für den ersten Gegner, der drauftritt | dmgPct +2 | 30 | shards |
| c22 | Poppers | Alle 15 s für 3 s: +40 % Tempo und Angriffstempo | maxHp -3 | 30 | poppers |
### Selten (r2)
| id | German name | description | stats | price | flag |
|---|---|---|---|---|---|
| b02 | Doppelshot | Beide Pistolen feuern gleichzeitig | atkSpeed -10 | 50 | doubleShot |
| b05 | Silberkugeln (heilig) | Kugeln fliegen durch alle Gegner in einer Linie | rangedDmg +2 | 55 | pierce = 99 |
| b08 | Echogerät | 1 s nach der Ult eine zweite, halb so starke Welle | ultGain +10 | 50 | ultEcho |
| l04 | Blutmond (blut) | Lebensraub zählt doppelt, jeder Kill 3 s +15 % Tempo | lifesteal +3 | 50 | bloodMoon |
| l07 | Darkroom | Nach einem Dash 1 s unsichtbar | (none) | 48 | shadow |
| l03 | Feuerwerk | Jede 3. Salve feuert zusätzlich 8 Kugeln rundherum | atkSpeed -5 | 55 | hail |
| l10 | König der Tanzfläche (licht) | Wechselt alle 2 s: roter Ring +30 % Schaden · weißer Ring +30 % Tempo | dmgPct +5 | 55 | danceKing |
| l09 | Goldene Pfandflasche | +50 % Pfand, liegengebliebenes Pfand verschwindet nicht mehr | luck +10 | 45 | markBonus += 0.5; goldFlask |
| c23 | Lederjacke | | armor +4, maxHp +10, atkSpeed -6 | 48 | - |
| c24 | Keta | | dmgPct +20, crit +5, speed -10 | 50 | - |
| c25 | Pfandautomat | | luck +15, interest +8 | 48 | - |
| c26 | Afterhour-Ticket | Nach jeder Welle ein zufälliges graues Level-Upgrade gratis | (none) | 55 | afterhour |
| c27 | Nebelmaschine | Alle 8 s Nebel um dich: Gegner darin 2 s halb so schnell | armor +1 | 50 | fog |
| c28 | Kopfhörer | | dmgPct +10, atkSpeed +8, range -10 | 50 | - |
### Legendär (r3)
| id | German name | description | stats | price | flag |
|---|---|---|---|---|---|
| l01 | Notarztkoffer | Einmal pro Run bei 0 Leben mit halbem Leben aufstehen | maxHp +20 | 85 | secondLife |
| l02 | Sägezahn-Synth (bass) | Jeder Katana-Hieb schickt eine rote Druckwelle los | atkSpeed +10 | 85 | bladeStorm |
| l05 | Endlos-Loop | Die Ult braucht nur 25 statt 40 Punkte | maxHp -10 | 90 | ultCost = 25 |
| l11 | Flaschensammler | Am Wellenende wird alles liegende Pfand automatisch eingesammelt | luck +10 | 85 | autoCollect |
| l06 | Drop the Bass (bass) | Alle 8 s eine Druckwelle um dich (10 Schaden) | armor +2 | 95 | dropBass |
| c29 | Discokugel | Alle 5 s schießen 8 Lichtstrahlen aus dir (je 8 Schaden) | luck +5 | 85 | disco |
| c30 | Champagner | | interest +15, luck +15, dmgPct -5 | 80 | - |
| c31 | Awareness-Team | Der erste Treffer jeder Welle wird komplett geblockt | maxHp +5 | 85 | awareness |
### Mythisch (r4)
| id | German name | description | stats | price | flag |
|---|---|---|---|---|---|
| c32 | Headliner | | dmgPct +20, atkSpeed +15, speed +8, armor -4 | 120 | - |
| c33 | Lasershow | Alle 3 s trifft ein Laser den nächsten Gegner (15 Schaden, durchbohrt alles) | range +10 | 130 | laser |
| c34 | Goldene Gästeliste | Alle Shop-Preise -25 % | luck +25 | 110 | discount += 0.25 |
| c35 | Unkaputtbar | Einmal pro Welle bei 0 Leben: 3 s unverwundbar, dann weiter mit 1 Leben | maxHp +10 | 140 | unbreakable |
Total items: **72** (25 common, 21 uncommon, 14 rare, 8 legend, 4 mythic; counted from the code). Items without a `desc` (the stat-only club items c02-c12, c13-c19, c23-c25, c28, c30, c32) show only their coloured stat lines on the card. Items without an `icon` field use an icon keyed by their id.

## 10B. Shop rules (L2860-2910)
- Offers: 4 slots per intermission (`rollOffers`, L2873-2886). For each slot, candidate rarities = those with weight>0 and at least one unowned item not already offered; roll proportionally to weights; pick uniformly random available item of that rarity. No duplicates in one offer; owned items never offered (max=1).
- Rarity weights with luck (L2860-2864): `w = RARITY_WEIGHTS[phase(wave)]`, `luck = max(0.1, 1 + stats.luck)`; all non-common weights x luck. Test mode: [20,20,20,20,20].
- Price: `max(1, round(item.price * (1 - min(0.9, stats.discount))))` (L2867); discount from Gästeliste 0.10, Goldene Gästeliste 0.25 (additive, cap 90 %). Test mode: price 0.
- Reroll cost (shop): `TUNING.rerollBase(5) + rerollStep(2) * rerollsUsed` (verify at the shop UI code, section 10C); free reroll once per shop visit if `freeReroll` (Stammgast) (`shop = {offers, rerolls:0, freeUsed:false}` L2656).
- Level-up reroll cost: `2 + 2*rerolls` Pfandmarken (reset to 0 each new level-up card set), test mode 0 (L2954).
- Level-up offers (L2926-2945): 4 distinct upgrades; for each: rollTier = weighted by `RARITY_WEIGHTS[rarityPhase(wave)]` with non-common weights x luck (min luck factor 0.1); test: uniform 0..4. `minTier` filter unused. After picking, if more levels pending a fresh set (rerolls 0) is opened.
- XP (L2913-2923): `gainXp(n)`: `xp += n; while xp >= xpNeeded(level) { xp -= xpNeeded(level); level++; pendingLevels++; text "LEVEL UP" green; sfx 'second' }`. xpNeeded(level)=10+5*level with level starting at 0 -> level 0->1 needs 10, 1->2 needs 15, 2->3 needs 20 ... L->L+1 needs 10+5L.
- `recalcStats`: new stats computed from picks+owned; hp += max(0, newMax - oldMax) (gaining max HP heals that amount), hp capped to new max.
- Wave of pending level-ups: levels are taken in the intermission (`openLevelUp` at intermission start if pending); `state='levelup'` freezes the player.

## 10C. Chest (L4179-4220)
- Spawned in the intermission after every boss wave defeat (`fresh && isBossWave(wave)`): crate sprite (decor crate_0 tinted 0xffd628) at (320, 210), depth 210; glow circle r18 at (320, 214) additive yellow pulsing (scale 1.35, alpha .18->.05, 700 ms yoyo); floating text "TRUHE" at (320,190). Removed at next wave start.
- Opens by walking into it: player within 20 px (distance from (x, y+12) to (320, 214)); sfx 'buy'.
- Offers exactly 2 cards: one new **Q ability** and one new **Space ability**, each randomly chosen among the abilities of that slot other than the currently equipped one (`swap(slot)`): Q options: subwoofer or hypnose or ult (if replaced); Space options: dash/bats/mist/surf minus current.
- Card: title = ability name, rarity line = "Q · ersetzt <current name>" or "Leertaste · ersetzt <current name>", description + " (N s)" cooldown if the ability has one; border colour #ffd628. Button "Behalten" (skip = keep current). Choosing sets the slot, resets the slot cooldown to ready, text with ability name (#ffd628), sfx 'levelup' (not defined in FX -> silent; the SFX table has no 'levelup'), returns to intermission, saves.
- Note: picking replaces; if ult was replaced the ult points remain but do nothing (HUD shows the new Q).

## 11A. Music synthesis and audio engine (reference L360-L1785)

All music/SFX are generated with Web Audio (no files). Unity may synthesise via a custom `OnAudioFilterRead` synth or use pre-rendered loops. Key facts to reproduce the structure:

### 11A.1 Common arrangement (all 4 tracks) - `CLUB_PARTS` L817-825
| # | kind | name | bars | notes |
|---|---|---|---|---|
| 1 | normal | Groove | 16 | |
| 2 | breakdown | Bridge | 8 | |
| 3 | buildup | Build-up | 8 | |
| 4 | drop | Drop | 16 | |
| 5 | normal | Bridge | 8 | `alt:true` |
| 6 | buildup | Build-up | 4 | |
| 7 | drop | Drop | 8 | `alt:true` |
Total = 68 bars (4 beats/bar, 16 steps/bar; STEP = 60/BPM/4, BAR = 16*STEP). Loops forever. Acid track (150 BPM) uses same lengths (L367-375) but its row 5 has `roll:true`.
Build-up behaviour (L553-584, L772-784): kick density by progress `prog`: prog<0.25 -> every 8 steps; <0.5 -> every 4; <0.7 -> every 2; <0.85 -> every step; else two kicks per step. Kick level `lvl = 0.2+0.8*min(1,prog*1.3)`. Last bar steps 12-15 = **silence** ("kurze Stille vor dem Drop"; `section().silent` true on last beat). Snare roll interval: >half bars left -> every 4 steps, >2 bars left -> 2, else 1; vol 0.1+prog*0.3, pitch 1+prog*1.6. A riser (noise bandpass 300->9000 Hz) spans the whole build-up. Drop bar 0 step 0 -> crash. Breakdown has no kick (Acid/Hard house/trance: pad, bells).
`section(beats)` returns `{kind, name, prog, dropId, buId, silent}` (L588-598, L802-813) - this is what lights and screen shake read. `dropId` = bar index at the first beat of a drop.

### 11A.2 The four tracks (one per BPM preset)
| BPM | Preset | Track | Key/style | Reference |
|---|---|---|---|---|
| 130 | Leicht | HardHouse | F; swung 16ths (SWING = STEP*0.14), chords F-F-Eb-Ab (semitone offsets [0,0,-2,3]), offbeat bass, "Donk" pitched triangle, horn stabs, cowbell on steps 3 and 11, shout, kick style 'house' | L830-922 |
| 140 | Normal | Trance | A minor, chords Am-F-C-G (ROOT [0,-4,3,-2]), double kick (house + trance at 0.5), bounce bass, offbeat supersaw stabs (5 voices), 7-voice lead with portamento, 16-step pluck arpeggio ARP [0,1,2,1,0,2,1,2,0,1,2,1,2,1,0,1] | L927-1008 |
| 150 | Mittel | AcidTrack | Eb minor, ROOT 38.89 Hz (Eb1), 303 saw+square sub through filters Q 18 and 6, tanh distortion k=14, dotted-8th delay (3*STEP, fb 0.38) | L364-601 |
| 160 | Schwer | HardTechnoTrack (Schranz) | A tone 110 Hz, kick clipped k=14, rumble saw 55->46 Hz, bitcrusher percussion loop LOOP=[1,.45,.7,.55,.95,.4,.75,.6,1,.45,.65,.55,.9,.5,.8,.7], metal hits at 560/470 Hz, screech sweeps | L1014-1166 |

Acid 303 patterns (L382-387, notation: semitones above Eb1; `a`=accent, `s`=slide, `-`=rest):
- P0 `12a 12 24s 12 12 12a 15 12 12a 12 24 12 19s 12 12a 10`
- P1 `12a - 12 - 24as - 12 - 15a - 12 - 22s - 19 -`
- P2 `12a 12 12 24as 12 12a 12 15 12a 12 24s 22 12a 12 19s 17`
- P3 `12 24 12 24a 12 22s 12 24 12 27a 12 24 12 19as 12 17`
Acid parts use pat 0,1,0,2,3,3,2 for the 7 parts. Octave jump (+12) in drops when bar%4==3 and step>=8. Filter cutoff by kind (L519-527): drop base 700+sweep*1800 env 6000/3000 q 21; buildup base 200+prog^2*4200; breakdown base 240+...; normal base 180+sweep*1400. `sweep = 0.5-0.5*cos((bar%16)/16*2pi)`.
HardHouse DONK pattern [step, semitone]: `[2,12],[6,12],[7,19],[10,12],[14,15],[15,12]`; DONK_ALT `[2,12],[3,24],[6,12],[10,19],[11,12],[14,24]` (L838-839). Horn chord sets HI=[12,16,19], HB=[10,14,17], HU=[14,17,21], HD=[15,19,22]; HORN pattern = [HI,HI,HB,HI,HI,HU,HI,HB] at steps 0,2,4..14; HORN_ALT = [HI,HU,HI,HD,HI,HU,HB,HI] (L842-844).
Trance LEAD per chord bar `[step, semitone over A3, len]`: bar0 `[0,12,6],[6,12,2],[8,15,8]`; bar1 `[0,15,6],[6,15,2],[8,12,8]`; bar2 `[0,19,6],[6,19,2],[8,22,8]`; bar3 `[0,17,6],[6,17,2],[8,14,8]` (L936-940). Chords CH = [[0,3,7],[-4,0,3],[3,7,10],[-2,2,5]].
Generic drum rules (Groove/Drop): kick on steps %4==0 (house kick), clap on steps 4 and 12, open hat on step%4==2, closed hat otherwise, ride in drops, fill noise (highpass 7000) at bar%4==3 step 14. Kick envelopes: 'house' 180->48 Hz in 0.07 s ->42 at 0.3, gain 1.1; 'techno' 260->54->44, gain 1.35; schranz 340->58->46 gain 1.8, clip k=14 (L398-409, L657-690, L1044-1055).
Sidechain duck (L638-643): depth 0.65 on every kick, release time const STEP*0.9.
Master chain (L1575-1590): master gain -> lowpass 4800 Hz Q 0.6 ("dull dark club") -> DynamicsCompressor -> out. synthBus gain 1; songBus gain 1.4. Scheduler: setInterval 25 ms, LOOKAHEAD 0.12 s (L1179, L1589).

### 11A.3 ClubAudio API / volume rules (L1175-1620)
- Music level = `(muted?0 : (ducked?0.12:0.45) * musicVol)` (L1182). `duck(true)` during the inter-wave pause panel (comment L1592). `musicVol` default 1.0 (setting `musicVol` 0-100 step 5, default 100).
- `setTempo(bpm)` accepts 100..200 or `'orig'`; rebuilds the track and restarts at step 0 (L1555-1569). Default BPM var 150 (L1176).
- 'orig' mode ("Original Tempo"): TRACK_BPMS [130,140,150,160]; random track, never the same twice in a row (L1186-1192), switches to next random track after one full arrangement (L1219-1226). With own songs: songs play at native speed.
- Without orig: own songs are time-stretched to run BPM (`rate = BPM/b`, with halving/doubling so BPM/b stays in 0.69..1.45, L1243-1255), pitch preserved.
- `beatPosition()` returns the beat clock for the game (beats since track start); fallback `ms/1000*BPM/60` if no AudioContext (L1615-1619). The lights and shake sync to it.
- Stretch (own MP3): BPM detection from onset envelope of 150 Hz low-passed signal, 10 ms grid; candidate BPM 85..180 step 0.5, comb scoring; fine tune +-0.6 step 0.02; section analysis per bar: quiet bar = kick score <0.3*refK or bass <0.4*refB (75th percentile refs); breakdown/buildup/drop classification (L1281-1440). This is the "stretch goal" - spec says optional. Messages in German (see strings).
- Own-song UI: button "Songs wahlen" (file picker, accepts .mp3,.wav,.ogg,.m4a,.aac,.flac,.opus), "Nachster Song", "Eigene Musik aus", BPM field 40-250 step 0.1, buttons /2, x2, Tap (>=4 taps within 3 s), mini timeline canvas with colour legend normal grey #5a5a64 / Breakdown blue #3c8cff / Build-up yellow #ffd628 / Drop red #e61e30.

### 11A.4 SFX (L1625-1785)
Master gain = `BASE(0.4) * volume`; default `volume = 0.35` (setting `sfxVol` default 35). Compressor on master. Min gap per id in ms (rate limit): hit 40, crit 40, bosshit 60, dust 50, pfand 35, shatter 60, throw 80, pistol 30 (L1629). Chosen variants (CHOICE L1630): pistol R, katana B, waveshot W, dash B, ultready A, ult B, shatter B. All others via FX table. Unity: either synthesise equivalents or use similar one-shots. The sound **ids and what they should sound like** (tone = oscillator f->f2 Hz, d = decay s):
| id | Sound recipe (summary) |
|---|---|
| pistol (R) | square 1400->180 Hz 0.09 s vol .25 + highpass 3000 noise 0.03 s |
| katana (B) | bandpass noise 500->3500 Hz swish (0.14 s), second noise 3500->700 at +0.12 s, triangle 2350 Hz ping at +0.1 |
| waveshot (W) | two detuned saws 220/224->110/112 (0.85 s) lowpass sweep, sine 65->45 sub vol .75, noise 3000->500 -- "Vwoom" used for the right-click wave / Space-slot abilities (see table) |
| dash (B) | bandpass noise sweep 2800->350 Hz, 0.26 s |
| ultready (A) | triangles 330 Hz then 440 Hz (+0.1 s) |
| ult (B) | lowpass noise riser + two saws 110/113.5->40 over 1 s + sine 70->30 sub vol .8 |
| shatter (B) | sine 180->80, highpass noise .25 s, 20 random high tones 2500-8500 Hz, 10 noise ticks |
| whirl | noise sweep 600->4500 then 4500->800 + triangle 1900 Hz vibrato |
| hit | square 240->70 Hz 0.07 s + lowpass noise 1200 |
| crit | square 300->80 + lowpass noise + triangle 1760->2200 chirp |
| bosshit | square 140->50 + lowpass noise 900 + triangle 620->400 |
| dust | lowpass noise 4000->250 0.6 s + highpass hiss + sine 330->70 (vampire death) |
| hurt | saw 200->60 lowpass 1200 0.22 s + noise |
| switch | weapon swap click: noise highpass 3000 + tones 1300 Hz, 850 Hz |
| pfand | tones 988 Hz then 1319 Hz (+0.06 s) |
| buy | highpass noise + triangles 2093, 2637, + square 1319 |
| reroll | 4 ticks 400/520/640/820 Hz at 35 ms spacing |
| nomoney | square 160 Hz then 115 Hz (+0.12 s) |
| throw | bandpass noise 500->1500 |
| wavestart | saw 440->880 (0.5 s) + sine 150->40 sub at +0.5 |
| waveclear | arpeggio 392, 523, 659, 784 (0.09 s spacing) + chord triangles 523/659/784 at +0.36 |
| coffin | boss coffin: saw 75->60 vibrato + noise, sub thud at +1.0 s |
| disc | saw 300->900 0.12 s + bandpass noise 1200 Hz |
| bass | boss bass drop: saw 400->60, sine 85->30 sub (1.1 s) at +0.3, 42 Hz tone, noise |
| scratch | DJ scratch: bandpass noise through pts [2600,500,2200,700,3000,400] 60 ms each + saw |
| crowd | boss crowd summon: noise 900 Hz + sine 1800->2600 + 2600->1800 |
| phase2 | lowpass noise 200->3000 riser 0.6 s then saws [110,131,156] + sine 70->35 |
| flee | noise 1500->400 + sine 110->40 at +0.3 |
| petrify | 22 noise ticks + saw 60->35 + sine 90->30 at +1.05 s |
| second | triangle 523->1047 + sine 1568 vib (second life / revive) |
| gameover | saw 440->55 (1.4 s) + sine 110->40 |
| win | arpeggio 523,659,784,1047 + chord 0.9 s |
| ui | tiny click: 1500 Hz 0.02 s + highpass noise |

## 11B. Lights, beat logic, screen shake (reference L3489-3618, L3891-3940)
Beat clock: `pos = ClubAudio.beatPosition(now)` (beats since track start); `beat = floor(pos)`; `frac = pos - floor(pos)`; section from `Music.section()`.
| event | rule |
|---|---|
| every beat (`onBeat`) | if section == breakdown: switch lights every 4th beat with a slow 3-beat sweep to the new targets; else switch every beat (instant). `switchLights` toggles red/white lamp set (red = lamps 163,243,323,403,483; white = 203,283,363,443); for the newly active lamp pairs picks a different random target index (0..2) than before; does nothing if setting `lights` is false |
| beat camera shake | only if setting `shake` and state in [wave, intermission, ready, shop] and section != breakdown: duration 70 ms, intensity: buildup `0.0018*(1+2.5*prog)`, drop `0.003`, normal `0.0018` (Phaser fractions of the 640x360 view) |
| drop (`dropHit`, when `section.dropId` changes) | white camera flash 380 ms; camera shake 380 ms intensity 0.014 (only if shake setting); all lamps red for 2 beats (`allRedUntil = pos + 2`); blackout off |
| build-up (prog) | lamp switch subdivision: prog>0.8 -> 4 switches per beat, prog>0.5 -> 2, else 1 (`div`); lamp beam strength x(0.7 + 0.5*prog); (black/white full screen strobo in 2nd half with 33 % chance exists but is **disabled**: `bwOn = false && ...`, L3924) |
| blackout wave pulse | `dark = state=='wave' && section kind in (normal, drop) && beat >= allRedUntil && beat % 8 === 7` (BLACKOUT_EVERY = 8): every 8th beat the screen goes almost black for that beat: overlay rgba(0,0,0,0.95) at depth 8500 with cut-outs (destination-out) where the currently active coloured lamps hit the floor (trapezoid beam + ellipse); enemy eyes (red glowing dots, halo scale 4) visible. It is a per-beat effect, not a wave type. |
| beam drawing (`drawLights`) | each active lamp draws 3 stacked trapezoid beams from lamp (x, y=13) to its target: widths [26, 18, 10] with alphas [.07, .08, .10] x strength x boost (boost 1.6 for red, 1 for white), plus 3 ellipses at the target radii [30, 20, 11] (width = 2*r, height = 1.1*r) alphas [.10,.12,.16], plus a lamp dot r=3 at (x, 11) alpha .9. Colours: red 0xff2234, white 0xffffff. `strength = 0.55 + 0.45*(1-frac)` (pulses with beat), breakdown `0.45 + 0.1*(1-frac)`, buildup multiplied by `0.7+0.5*prog`. Lights drawn in states wave, ready and gameover-dance only; cleared otherwise; additive blend, depth 9000. |
| DJ boss bobbing | on each beat boss x = 320 + side*2*sin(frac*PI), y = 66 + (frac<0.3 ? 2 : 0), angle side*3*sin(frac*PI), side alternates per beat |
| bar glow | in intermission red rectangle alpha 0.6+0.4*(1-frac) times base .12 |
| strobe flash | `flashStrobe(alpha)` white additive full-screen rect fades in 70 ms (used by Strobo-Blendung: alpha .25) |
| house lights | intermission: warm overlay 0xfff1dc alpha 0.13 |
Shake not gated by the `shake` setting: hurt shake (120 ms, 0.006), big blast (220, 0.012), boss start/land/bass, crowdsurf landing (140, 0.006); only beat and drop shake obey `shake`.
Difficulty/tempo (`DIFF_BPM`): leicht 130, normal 140 (default), mittel 150, schwer 160, orig. What BPM scales in gameplay: (1) the music track (4 tracks, 11A.2); (2) **enemy speed and enemy attack pace**: `tempo = clamp(1 + (bpm-140)/100, 0.7, 1.5)`: multiplies enemy move speed (all enemies incl. in hypnosis exceptions) and divides thrower throw intervals ((2500+rand*2000)/tempo initial, (3800+rand*1200)/tempo between throws). The boss ignores tempo. The player speed is unaffected; wave timer/spawn rates are unaffected. HUD shows "Welle N / 40 · <bpm> BPM". In `orig` mode tempo smoothly follows the playing track (time const 1500 ms).

## 12A. Settings / save (reference L2026-2073)
| localStorage key | content | default |
|---|---|---|
| `clubSettings` | JSON `{music:true, shake:true, sfx:true, sfxVol:35, musicVol:100, lights:true, test:false, diff:'normal'}` merged with stored | see left (L2028) |
| `clubRunSave` | JSON run save; start screen shows "Weiterspielen (nach Welle N)" when `save.wave` exists; save also stores `bpm` (continue uses saved bpm) (L2037-2054) | null |
Difficulty = tempo: `DIFF_BPM = {leicht:130, normal:140, mittel:150, schwer:160}`; `'orig'` = Original Tempo; invalid -> reset to 'normal' (L2044-2050). Start button -> `go('new')`, Continue -> `go('continue')`: sets tempo, hides start, starts audio, `setMuted(!music)`, starts run; `hud-help` text auto-hides after 12 s (L2066). UI click sound `ui` plays on any click of buttons in start/pause/over/win/inter overlays (L2070). Mobile: fullscreen + landscape lock when `body.touch` (touch controls exist in the HTML; spec says no touch -> skip).

## 12B. Persistence details (L2753-2800)
| key | value |
|---|---|
| `clubBestWave` | integer best wave completed |
| `clubRunSave` (SAVE_KEY L2166) | `{wave, marks, ult (ultPoints), owned{id:1}, picks[[id,tier]...], level, xp, pending (pendingLevels), bpm (runBpm: number or 'orig'), usedSecondLife, weapon ('pistol'|'katana'), hp, abil{q,space}, endless, lying[[x,y]...] (Pfandmarken on the floor with alpha>0.5)}` - saved on every `enterIntermission` and after each level-up pick / shop buy. On load: state restored, goes to intermission without healing (fresh=false); if the saved wave is a boss wave the boss is shown as 'coffin' decor (L2790). Saving only happens in intermission; mid-wave quitting loses the wave. |
| `clubSettings` | see 12A |
Weapon-switch on load: if `d.weapon === 'katana'` call switchWeapon(true).

## 13. UI: HUD, screens and all German strings (reference L169-353, L4640-4968)
### HUD (always visible during play, HTML overlay)
Top-left stack (bars 14cqw x 0.9cqw): HP bar (fill #c4cad6) + label "Leben {hp} / {max}"; weapon line "Waffe <Pistolen|Katana> [Q]" (label text outdated: weapon swap is F/wheel); Space-ability bar (fill dark red #8c0c1a, ready #e61e30) + label "<name> bereit" or "<name> {s} s"; Q bar (ult: fill grows with points; ready glow #ff2234) + label "Druckwelle {pts} / {cost}" / "Druckwelle bereit [Q]" / "<ability> bereit [Q]" / "<ability> {s} s"; XP bar (#28e66e) + label "Level {n}" (+ " · +{k} Upgrade(s)" when pending). Top-right: "Welle {n} / 40 · {bpm} BPM" (red #e61e30; endless: "Welle {n} · Endlos · {bpm} BPM"), timer "M:SS" (white, 2.2cqw bold), or "Noch {n}" when the timer has run out, or "BOSS"; "Pfandmarken {n}" (blue #5aa0ff); "Musik an [M]" / "Musik aus [M]". Gear button (settings, top-right). Banner (centre, 4cqw, 2.2 s animation: scale 1.3->1 fade in 12 %, hold to 75 %, fade out): e.g. "Welle 5", "Welle 10 · COUNT 909", "Welle N geschafft", "PHASE 2" (dead), "COUNT 909 FLIEHT IN SEINEN SARG", "COUNT 909 IST VERSTEINERT", "ENDLOS-MODUS". Boss bar (top centre, width 34cqw): "COUNT 909 {hp} / {max}" + gradient bar. Help line (bottom, hidden after 12 s of play): "WASD laufen · Maus zielen · Linksklick angreifen · Rechtsklick Welle · Q Fähigkeit · Leertaste Bewegung · F / Mausrad Waffe · Esc Pause". In-world floating texts: 10 px bold monospace with black 3 px stroke, rise 14 px and fade in 600 ms.
Floating strings: "-{n}" (dmg), "!{n}" (crit, #ffd628), "LEVEL UP" (#28e66e), "ULT BEREIT" (#ff5a68), "Ausgewichen" (#c4cad6), "Geblockt" (#b05cff), "ZWEITES LEBEN" (#b05cff), "UNKAPUTTBAR" (#ff3040), "Poppers" (#ffd628), "TRUHE" (#ffd628), "CROWD CALL!" (#28e66e), "COUNT 909" (#7fd8ff), "+{n} Leben" (#28e66e), "+{n} Zinsen" (#5aa0ff), "+{n} Pfand" (#5aa0ff), "-{n} Pfand verschwunden" (#8a8890), "{+value} {upgrade name}" pink #ff6ad5 for the Afterhour-Ticket, "E: Bar" prompt (hidden: `near=false`).
### Screens (German strings)
| screen | strings |
|---|---|
| Start (L335-352) | title "AFTER HOUR"; difficulty buttons "Leicht · 130 BPM", "Normal · 140 BPM", "Mittel · 150 BPM", "Schwer · 160 BPM", "Original Tempo" (selected = highlighted); "Eigene Songs wählen" + status "{n} Songs gewählt"; buttons "Weiterspielen" / "Weiterspielen (nach Welle {n})" (only with a save) and "Neuer Run" |
| Intermission panel (L210-217, L4732) | title "Welle {n} geschafft"; sub "Regeneration: +{n} Leben. " or "Keine Regeneration. " + "E öffnet den Shop, Leertaste startet die nächste Welle."; buttons "Shop [E]", "Nächste Welle [Leertaste]" |
| Shop (L231-243, L4921) | title "BAR"; "Pfandmarken: {n}"; 4 cards (icon, name, rarity name, description, stat lines coloured green/red e.g. "+10 Krit-Chance", "Einmaliger Effekt", button "Kaufen · {price}" or "Kaufen · gratis" / "Gekauft"); messages "Zu wenig Pfandmarken", "{item} gekauft"; buttons "Neu würfeln · {cost}" (or "gratis"), "Zurück [E]", "Nächste Welle"; "Deine Items" list (or "Noch keine Items") with tooltips and ×n |
| Level-up (L224-230, L4688) | "LEVEL {n}"; "Wähle ein Upgrade" / "Noch {k} Upgrades zu wählen"; 4 cards (icon, stat name, rarity coloured, value e.g. "+10"); button "Neu würfeln · {2,4,6...} Pfand"; message "Zu wenig Pfandmarken" |
| Chest (L218-223) | "TRUHE"; "Nimm eine neue Fähigkeit oder behalte deine"; 2 cards ("Q · ersetzt {name}" / "Leertaste · ersetzt {name}"); button "Behalten" |
| Game over (L244-248) | "Du bist zu Staub zerfallen"; "Erreicht: Welle {n} · Bestleistung: Welle {best} geschafft"; button "Neuer Run" |
| Win (L249-253) | "Run geschafft"; "Alle 40 Wellen überlebt · Pfandmarken: {n}"; buttons "Endlos weiter", "Neuer Run" |
| Pause / settings (L254-320) | left panel "Deine Items" (grid 5 columns, icon with rarity border; level-upgrades dashed border with total value and "×n"; empty text "Noch keine Upgrades"; tooltip: name, rarity (or "Level-Upgrade" green), description, stat lines); right panel "Werte" (stat sheet, below); "Einstellungen"; sliders "Musik" (0-100 step 5, default 100 %), "Effekte" (0-100 step 5, default 35 %); buttons "Songs wählen"/"Andere Songs", "Nächster Song", "Eigene Musik aus"; BPM field + "÷2" ("Halbes Tempo"), "×2" ("Doppeltes Tempo"), "Tap" ("Mindestens 4-mal im Takt tippen"); checkboxes "Bildschirm wackeln" (default on), "Lichter wechseln" (default on); "Testmodus" (password box "Passwort", "OK", "Falsches Passwort"); test jump "Zu Welle springen" (default 10), "Springen", "Test-Shop"; "Weiter [Esc]", "Run abbrechen" -> "Wirklich abbrechen? Der Run ist dann verloren." + "Ja, abbrechen" / "Nein"; hidden aim-assist button "Frau Muschel" / "Frau Muschel aus" with password field (placeholder "Passwort", message "Falsch") |
| Test-Shop | "Test-Shop"; "Alles gratis · Level-Upgrades: Seltenheit anklicken zum Hinzufügen, − entfernt eins · Items: Klick kauft oder entfernt"; "Level-Upgrades", "Pfand-Items", "Gekauft", "Alle entfernen", "Zurück" |
| Own-song status strings | "lädt …", "erkenne BPM …", "erkenne Drops …", "kann {file} nicht abspielen", "keine Audiodateien im Ordner", "♪ {name} ({n} Songs) · läuft mit {bpm} BPM" / "Original-Tempo"; legend "normal / Breakdown / Build-up / Drop" |
| Touch (skip) | "Tipp: Handy quer halten", buttons "Move", "Q", "Waffe", "Welle", "II" |
| Error box | "Fehler: {message}" |
### Stat sheet ("Werte", L4755-4810)
Rows for all 13 main stats with **actual** values: Max. Leben = maxHp; Regeneration = "{n} / Welle"; Lebensraub = "{x} %"; Schaden = "{x} %" (dmgMul*100); Katana-Schaden = 4 + katanaDmg; Pistolen-Schaden = 2 + pistolDmg; Angriffstempo = "{x} Schüsse/s" (pistol: 1000/(278/fireRate)) or "{x} Hiebe/s" (katana: 1000/(1000/katanaRate)) depending on equipped weapon (decimal comma); Krit-Chance "{x} %"; Reichweite = round(134*pistolRange) for pistol or round(30*katanaRange) for katana; Rüstung; Geschwindigkeit "{x} %" (speed mult*100); Glück (raw); Zinsen "{x} %". Row colour: green if raw>0 (or <0 for dashCdPct), red if != 0 otherwise, maxHp neutral. A "Sonstiges" separator + rows for non-main stats whose raw != 0 (shown as "+v unit"). Tooltips (title text): Max. Leben "Maximales Leben"; Regeneration "Nach jeder Welle heilst du {n} Leben" or "Keine Heilung nach den Wellen"; Lebensraub "Chance pro Treffer, 1 Leben zu heilen (max. 10 pro Sekunde)"; Schaden "Erhöht jeden Schaden"; Katana-Schaden "Zusätzlicher Schaden pro Katana-Hieb"; Pistolen-Schaden "Zusätzlicher Schaden pro Kugel"; Angriffstempo "Angriffe pro Sekunde mit der Waffe, die du gerade trägst (Q wechselt)" [sic: should be F]; Krit-Chance "Chance auf doppelten Schaden"; Reichweite "Reichweite der Waffe, die du gerade trägst (Q wechselt)"; Rüstung "Du nimmst {x} % weniger Schaden" / "mehr Schaden"; Geschwindigkeit "Wie schnell du läufst"; Glück "Mehr Pfand-Drops und seltenere Items und Upgrades"; Zinsen "Am Wellenende bekommst du so viel Prozent deiner Pfandmarken dazu".
### Rarity display names: Häufig, Ungewöhnlich, Selten, Legendär, Mythisch. Ability names/descriptions: see 5A. Weapon names: "Pistolen", "Katana". Item strings: see 10A.
### Item card colours: border = rarity colour; stat lines "+X unit Name" green (good), red (bad; for `dashCdPct` negative is good).

## 14. Visual and audio effects (what triggers them)
| trigger | effect |
|---|---|
| player shoots | muzzle flash white circle r2.5 (70 ms), sfx pistol |
| bullet hits wall | spark 4 px particles grey 0xc4cad6 (4 sparks, 200 ms) |
| enemy hit | tint 0xff5a68 80 ms, floating damage text, sfx hit/crit, knockback |
| enemy dies | dust (22 particles + dust pile + squash), sfx dust, spawn toxic puddle for glow raver; Pfandmarken pop (6 px hop in 160 ms), blue 7x7 coin sprite 'mark' with highlight |
| spawn | exit sign flashes green + ellipse glow for 1 s, enemy fades in 300 ms |
| bottle thrown | arcing bottle sprite with spin, red expanding landing ring, shatter sparks + sfx |
| katana swing | red arc + white inner arc (160 ms fade) |
| dash | red ghost images every 25 ms (alpha .5, 220 ms), sfx dash |
| ult / blasts | expanding red ellipse rings (additive), sparks (14 or 32), white core flash + camera flash/shake for big |
| player hurt | red tint + blink, shake 120 ms, sfx hurt, floating "-N" |
| bass drop (boss) | pulsing blue telegraph ellipse, camera shake 300 ms, expanding blue double ring |
| disc | spinning 11x11 record, sfx disc; scratch dash red warning line |
| level up | text + sfx 'second' |
| chest | glowing pulsing yellow circle + crate tinted gold |
| wave start/end | sfx wavestart / waveclear, banner, music ducking in intermission |
| death | dance party of vampires on the floor, grey player tint, sfx gameover |
| win | sfx win, statue petrify particles + sfx petrify |
| beat/drop | see 11B |
Depth/layers: world sprites depth = y; lights additive at 9000; dark overlay 8500; exit FX 8600; HUD texts 15000; crosshair 20000; strobe 19000.
Pixel art assets referenced (embedded base64): sprites `base` (arena background), `booth`, `boss`, `pillar_0-3`, `sofa`, `armchair`, `player_pistol`, `player_katana`, `raver`, `raver_glow`, `raver_tank`, `raver_thrower`, `decor` atlas (posters, crates, bottles, cans, glasses, stickers, tags, puddles, dirt, broken bottles, mats, caps, briefs, handbag, totebag), 114 icons (item icons `b01..`, `c01..c35`, `g01..g10`, `l01..l11`, `n01..n10`, `r_*` variants, `s_armor, s_heart, s_interest`, `u_*` upgrade icons). For the Unity port these are placeholders for art direction only.

## 15. Other: cheats, tutorial, achievements, high scores, controls
- **Controls**: W A S D move; mouse aim; Left mouse (hold) attack; Right mouse = katana wave shot (needs Kick-Drum); **Space** = movement ability (dash default) and "next wave" in intermission; **Q** = attack ability (ult default); **F** or mouse wheel = swap weapon; **E** = open/close shop (intermission); **Esc** = pause (also closes shop; ignored in level-up and chest); **M** = music on/off. Walk into the chest to open it. Unused key R is registered.
- **Cheats / debug**: "Testmodus" in the pause menu, password `1234`: all rarities equally likely (20 % each), everything free (shop price 0, rerolls 0), **10x damage** (`testDmgMul`), jump-to-wave input (1-999), Test-Shop (add/remove any level upgrade at any rarity and any item), music timeline strip shown. "Frau Muschel" aim-assist toggle, password `ich bin ein loser` (case-insensitive): auto-targets and auto-fires at nearest enemy within weapon range. Both persist in `clubSettings` (`test`, `autoaim`).
- **High score**: single number `clubBestWave` (best wave completed); shown on the game over screen ("Bestleistung").
- **Tutorial**: none except the help line and the HUD labels.
- **Achievements**: none.
- **Save/continue**: after each intermission one save slot (`clubRunSave`).
- **Touch controls**: exist in the HTML (dual stick, buttons); out of scope for the port.
- **Drag & drop of music files / folders**: onto the game window starts custom music mode (stretch goal).

## 16. Ambiguities, dead code, bugs in the reference (decide in the port; log in ASSUMPTIONS.md)
1. Boss name is "COUNT 909" everywhere; spec says "Bvici". Phase 2 is dead code (never triggered). Scratch damage constant 18 unused (contact 15 is applied).
2. `sfx('levelup')` is called after picking a chest ability but no such sound exists -> silent.
3. Several tooltips/HUD labels still say "[Q]" for weapon swap although F/wheel does it (old binding). Use F.
4. Regeneration stat is "HP healed after each wave" only (no in-wave regen); `regenInterval()` (Brotato formula) is unused.
5. `minTier` on upgrades unused.
6. Item stacking: every shop item is unique (max 1); only level-up upgrades stack (unlimited picks, each pick sums). The `x n` counters in UI only apply to upgrade groups.
7. Interest is applied on all marks at wave end, including floor leftovers not counted. Floor Pfandmarken lying at the wave end persist through the intermission (40 % vanish unless Goldene Pfandflasche; all collected with Flaschensammler). They remain collectable by walking over them (pickup radius 7 px; magnet radius 42 px x (1+magnet), pull speed 200 px/s).
8. Waves end only when all enemies are dead after the timer; endless `maxAlive` 20+2w grows without bound (spec: 10 + wave).
9. `hpScale` applies only to regular enemy HP (not damage); damage scaling only exists in endless (+5 % per wave above 40, `enemyDmg`).
10. The "tempo" multiplier is not applied to boss patterns, discs or spawn rates.
11. Katana wave shots and ult blast timing use per-enemy delayed damage (distance/R * dur * 0.6).
12. `dashCd` clamp: stat can reduce to 40 % of 5000 ms (2000 ms), `tryDash` enforces >= 1000 ms.
13. Aim assist / touch / test mode: not part of the required port except as dev cheats.
14. Camera shake intensities are Phaser fractions of the view size; convert to roughly (intensity * 640) px of max offset.
15. The beat/lights are driven by the audio clock; if the port uses pre-rendered music, expose `beatPosition` and `section()` equivalents.

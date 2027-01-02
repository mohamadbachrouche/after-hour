# Original presentation spec – `reference/After_Hour.html`

Exact description of everything the player **sees and hears** in Philipp's web game (Phaser 4.2.1, 640x360, HTML/CSS overlay, Web Audio),
for the Unity `Original` presentation (see `docs/archive/ORIGINAL_THEME_PLAN.md`). `L1234` = line number in `reference/After_Hour.html` (5,227 lines).
Gameplay numbers (HP, damage, speeds, wave tables) are in `docs/archive/PORT_PLAN.md`; this file only covers presentation, plus the gameplay
numbers that are needed to draw things correctly. The checklist of every item is `docs/archive/PARITY.md`.

Line numbers: function starts and the cited statements were checked against the file; ranges inside long functions can be off by a few lines. When in doubt, search the quoted identifier.
Items marked **verify** (Phaser draw-order effects, camera shake fall-off) should be confirmed with the Playwright capture harness before the Unity version is tuned.

Conventions used below
- Coordinates are **game pixels** (0..640 x, 0..360 y, y down). Phaser default origin of `add.image/sprite/ellipse/circle/text` is **0.5/0.5** unless
  `.setOrigin()` is shown. Colours are `0xRRGGBB`. `depth` = Phaser depth (higher draws on top; Unity: world height `depth * 1e-4`).
- Phaser tints are **multiplicative** (white pixel -> tint colour). `ADD` = Phaser `BlendModes.ADD` (additive).
- Phaser tween default ease is `Linear`; `yoyo:true` doubles the total time; `repeat:3` = 3 extra plays.
- `Math.random()` / `Phaser.Math.Between(a,b)` = `floor(random()*(b-a+1))+a` are **all unseeded** in the original; decor uses them (section c).
  In Unity the presentation RNG must be its own (never the arena RNG).
- `time.now` is the Phaser clock in ms; tweens are paused with `tweens.pauseAll()` while the pause menu is open.

---

## a. Canvas, scale, camera

| Item | Value | Line |
|---|---|---|
| Phaser config | `type: AUTO, width 640, height 360, parent '#game', pixelArt: true, roundPixels: true, backgroundColor '#0d0d10', scale {mode FIT, autoCenter CENTER_BOTH}, physics arcade (debug false), scene [ClubScene]` | L5209-5218 |
| `pixelArt:true` | NEAREST texture filtering everywhere, no antialias; `roundPixels` snaps sprites to whole pixels | L5213-5214 |
| Canvas CSS | `#game { position:relative; width:min(100vw,177.78vh); height:min(56.25vw,100vh); container-type:size }` (= largest 16:9 box that fits, centred by `#stage` flex); `#game canvas { cursor:none; display:block; image-rendering:pixelated }` | L9-10 |
| Page background | `html, body { background:#0d0d10 }` (letterbox bars have the same colour as the canvas clear colour) | L8 |
| System cursor | hidden over the canvas; a game-drawn crosshair is used instead (see e) | L10, L3941-3948 |
| Camera | single main camera, no zoom/scroll/follow; the whole 640x360 world is always visible | - |
| Context menu | disabled (`input.mouse.disableContextMenu()`), right button = wave shot | L2205 |

### Camera effects (all on `cameras.main`)
Phaser `shake(duration_ms, intensity)`: each frame a random offset in `[-intensity*W, +intensity*W]` px (x) and `[-intensity*H, +intensity*H]` px (y) is added while running
(W=640,H=360; verify the fall-off by capture in the harness, Phaser applies none by default). `flash(duration, r,g,b)`: full-screen rectangle of that colour starts at alpha 1 and fades linearly to 0.

| Trigger | Call | Condition | Line |
|---|---|---|---|
| Player hurt | `shake(120, 0.006)` | always (not gated by the *shake* setting) | L3329 |
| Drop of the music (new `dropId`) | `flash(380, 255,255,255)` + `shake(380, 0.014)` | shake only if setting `shake` true | L3600-3601 |
| Beat (every beat) | `shake(70, amp)` | setting `shake`; state in `wave, intermission, ready, shop`; section not `breakdown`. `amp`: buildup `0.0018*(1+2.5*prog)`, drop `0.003`, normal `0.0018` | L3611-3613 |
| Big blast (ult) | `shake(220, 0.012)` + `flash(140, 230,30,48)` | `big === true` | L3639-3640 |
| Crowdsurf landing | `shake(140, 0.006)` | end of surf | L4175 |
| Boss fight start | `shake(250, 0.008)` | `startBossFight` | L4302 |
| Boss lands on the floor | `shake(220, 0.01)` | end of jump | L4341 |
| Boss bass ring released | `shake(300, 0.012)` | after 900 ms telegraph | L4468 |
| Boss defeated | `shake(300, 0.012)` | `defeatBoss` | L4589 |

Not shaking: katana, pistol, normal damage to enemies, level-up.

---

## b. Texture inventory

### b1. `ASSETS` (L357, base64 PNG, loaded in `preload()` L2200-2202 with `this.load.image(key, dataUri)`)
| key | px size | use |
|---|---|---|
| `base` | 640x360 | whole club floor + walls + everything static that is *not* listed below (bar counter, stools, bottles on the bar, speakers, coffin, EXIT signs, door frames, DJ stage floor, wall lamps, ...). Drawn at (0,0) origin 0,0 depth -10000 |
| `booth` | 169x47 | DJ booth (desk) at (236,56) origin 0,0 depth -5000 |
| `boss` | 48x48 | Count 909 (DJ pose; the same sprite is also the fighting boss) |
| `pillar_0..3` | 41x120 each | four pillar images (one per pillar, index = order in `PILLARS`) |
| `sofa` | 32x90 | Chesterfield sofa, left wall |
| `armchair` | 34x34 | armchair above the sofa |
| `decor` | 256x106 | decoration atlas (frames from `DECOR_FRAMES`, b3) |
| `player_pistol` | 32x32 | player with pistols (single static frame, no animation) |
| `player_katana` | 32x32 | player with katana |
| `raver` | 32x32 | normal vampire |
| `raver_glow` | 32x32 | Glowstick raver (zigzag, toxic) |
| `raver_tank` | 32x32 | tank (sunglasses, no glowing eyes) |
| `raver_thrower` | 32x32 | bottle thrower |

There are **no spritesheets, no `anims.create`, no frame animation anywhere**. All movement feel comes from tweens, tints, flip and sinusoidal wobble.
Sprites face right by default; vampires and the fighting boss `setFlipX(dx < 0)`; the player never flips and has no walk bob.

### b2. `ICONS` (L358, 114 PNGs, all **16x16**, shown with `image-rendering:pixelated` in the DOM; used as `ICONS[x.icon || x.id]`)
Keys: `b01-b10`, `c01-c35`, `g01-g10`, `l01-l10`, `n01-n10`; reskinned item icons `r_b01 r_b02 r_b03 r_b04 r_b07 r_b08`, `r_l01 r_l02 r_l03 r_l05 r_l07 r_l08 r_l11`,
`r_n01 r_n03 r_n08`, `r_i_atem r_i_boss r_i_elem r_i_jacke r_i_knock r_i_nase r_i_sprung r_i_ultw r_i_wucht`; stat icons `s_armor s_heart s_interest`;
level-upgrade icons `u_boss u_critdmg u_dashdist u_dmg u_dodge u_elem u_kspd u_luck u_pdmg u_regen u_ultdmg`.
Item -> icon is `it.icon || it.id` (table in L1865-1948; items without `icon` use their id as key, e.g. `n09`, `b10`, `c01`). Level upgrade -> icon: `u_hp s_heart, u_regen u_regen, u_steal n04, u_dmg u_dmg, u_kdmg g02, u_pdmg u_pdmg, u_atk g01, u_crit n07, u_range g05, u_armor s_armor, u_speed g04, u_luck u_luck, u_interest s_interest` (L1842-1856).
Ability icons (L2180-2193): Druckwelle `g09`, Subwoofer `r_i_knock`, Hypnose `l10`, Dash `g08`, Fledermausschwarm `n08`, Nebelschritt `c27`, Crowdsurf `b06`.
`ICONS.r_i_knock` is also registered as Phaser texture `ab_sub` (L2331, `textures.addBase64`) and used as the **Subwoofer box sprite** in the world.

### b3. `DECOR_FRAMES` (L2077, atlas `decor`, frames `[x,y,w,h]`, registered at L2250-2251)
Poster 18x26: `poster_0..15` (0..12 in row y=0 at x=0,19,...,228; 13..15 in row y=27). `mat` 12x24 [57,27]. `crate_0..5` 20x21 (x=70+21*i, y=27).
`bottle_0..2` 15x6 (lying bottles), `bottle_3,4` 6x14. `totebag` 12x14. `tag_0..15` (21x12: ids 0,3,4,6,7,8,9,10,12; 26x12: ids 1,2,5,11,13,14,15).
`handbag` 12x11. `caps_0..2` 15x10. `puddle_0` 18x9, `puddle_1` 22x10, `puddle_2` 14x8. `dirt_0..5` 14x10. `bbroken_0..2` 17x9 (broken bottles). `baggy_0,1` 8x9.
`briefs` 12x9. `glass_bier|longdrink|shot|mate` 7x9 each. `can_0..4` 12x7. `sticker_0..39` (7x7: ids 0,1,4,6,7,8,11,13,14,15,18,20,21,22,25,27,28,29,32,34,35,36,39; 10x6: 3,5,10,12,17,19,24,26,31,33,38; 9x5: 2,9,16,23,30,37).
The exact rectangles are in L2077 (the asset tool reads them from the HTML).
**Original bug:** the Scherben item (`shards`) creates `'decor','broken_'+Between(0,2)` (L3249) but the atlas only has `bbroken_N`, so the original shows Phaser's missing-texture box (`__MISSING`, 32x32 green box with cross) at depth `py`. Decision for Unity: use `bbroken_N` (record in ASSUMPTIONS).

### b4. Runtime-generated textures (`makeTextures()`, L2345-2387, via `make.graphics` + `generateTexture`)
| key | size | how drawn |
|---|---|---|
| `bullet` | 4x2 | `fillRect(0,0,4,2)` 0xfff3c4; `fillRect(3,0,1,2)` 0xffffff (bright tip at the right end). Points right; sprite `setRotation(angle)`. |
| `px` | 2x2 | white 2x2 (spark / dust / particle; tinted per use) |
| `px1` | 1x1 | white single pixel (dust, eyes) |
| `mark` | 7x7 | Pfandmarke coin, rows (L2360): `..kkk.. / .kbbbk. / khlbbbk / kbbdbbk / kbbbbsk / .ksssk. / ..kkk..` with k 0x08080b, b 0x3c8cff, l 0xbfdcff, h 0x8cc0ff, d 0x1a4fa8, s 0x2a66c8 (`.` transparent) |
| `bottle` | 5x9 | `fillRect(0,0,5,9)` 0x000000 (opaque black box!), `fillRect(1,3,3,5)` 0x6a4a2a, `fillRect(2,1,1,2)` 0x6a4a2a, `fillRect(1,4,1,2)` 0xffffff. I.e. a black 5x9 rectangle with a brown bottle silhouette and one white highlight (looks like a dark box in game; keep) |
| `waveshot` | 14x24 | crescent opening to the right: `lineStyle(3,0xe61e30,1)`, `arc(2,12,10,-1.1,1.1,false)` stroke; then `lineStyle(1,0xffb0b8,1)` `arc(2,12,9,-0.9,0.9,false)` stroke. Used with ADD blend. |
| `disc` | 11x11 | vinyl record: `fillCircle(5,5,5)` 0x000000; `fillCircle(5,5,4)` 0x1c1c20; `strokeCircle(5,5,3)` 1px 0x5a5a64; `fillCircle(5,5,1.5)` 0xe61e30 (red label) |
| `dark` (canvas texture 640x360, L2229) | 640x360 | 2D canvas redrawn on demand for the blackout, see d6 |
| `ab_sub` | 16x16 | `ICONS.r_i_knock` (Subwoofer box) |

Non-texture shapes (Phaser `Graphics`/`Shape` objects): player shadow/ring ellipses, vampire shadow ellipses, beams, ring graphics, `Rectangle` objects (strobe, bw, houseLights, barGlow), circles (flash, fog, glow, hypnose ring), see sections d/e.

---

## c. The club (static world)

Scene `create()` L2204-2340. Object creation order = this order. Collision geometry (`OBSTACLES`, `PILLARS`...) is in PORT_PLAN 2A; positions below are for drawing.

| Object | Texture / shape | Position | Origin | Depth | Blend / tint / alpha | Line |
|---|---|---|---|---|---|---|
| Base | `base` 640x360 | (0,0) | 0,0 | -10000 | - | L2209 |
| DJ (Count 909 idle) | `boss` 48x48 | (320,66) feet | 0.5,1 | -6000 | bobs on the beat, see e | L2210 |
| DJ booth | `booth` 169x47 | (236,56) | 0,0 | -5000 | - | L2211 |
| Light beams | `Graphics` | whole screen | - | 9000 | ADD | L2213 |
| Strobe flash | Rectangle 640x360 centred (320,180) | - | 0.5 | 19000 | colour 0xffffff, alpha 0, ADD | L2220 |
| B/W strobe (**disabled**: `bwOn = false && ...` L3924) | Rectangle 680x400 centred | - | 0.5 | 19500 | 0x000000 alpha 0 | L2221 |
| Dark overlay | image of canvas `dark` | (0,0) | 0,0 | 8500 | hidden unless blackout | L2230 |
| House lights | Rectangle 640x360 | (0,0) | 0,0 | 8400 | colour 0xfff1dc alpha 0.13, visible only in intermission | L2232 |
| Exit glow | `Graphics` | - | - | 8600 | ADD | L2233 |
| Bar glow | Rectangle 52 x 202 | (525,90) (`BAR_ZONE.x0+10, y0`) | 0,0 | 8450 | 0xff2234 alpha 0.12 (then animated), ADD, visible only in intermission | L2234 |
| Pillars 0..3 | `pillar_i` 41x120 | (px-4, py-68) for (px,py) in [(135,108),(135,210),(472,108),(472,210)] | 0,0 | `py+46` | - | L2240-2243 |
| Sofa | `sofa` 32x90 | (13,150) | 0,0 | `150+90 = 240` | - | L2245 |
| Armchair | `armchair` 34x34 | (45,114) | 0,0 | `114+34 = 148` | - | L2246 |
| Posters, graffiti, stickers, tags, floor litter, crates, bar mats and glasses | atlas frames | see c1/c2 | 0,0 | see c1/c2 | - | L2389-2501 |
| Coffin, EXIT signs, bar counter, stools, bottles behind the bar, speakers, wall lamp housings | **painted into `base`** (no separate objects). Coffin centre `BOSS.coffin=(263,60)`; EXIT sign anchors `EXITS[i].sign` (d7); lamps at `LAMPS[i].x`, y=13 (the lamp dot itself is drawn at y=11 by `drawLights`) | - | - | - | - | L2116-2164, L2169 |

Floor/wall dark areas, stage, door frames etc. are all in `base`; the presentation must not re-draw them. Physics rectangles (`addBlock`) are `setVisible(false)` -> not rendered.

### c1. `decorateRun()` – once per run (and again on `scene.restart` = new run), L2389-2436
Pseudo-code with the **same RNG call order as JS**. Note: `for (i=0; i < R(a,b); i++)` re-evaluates `R` on **every** loop test (first test and the final failing test included), so the count is re-rolled each iteration.
```
R(a,b) = floor(random()*(b-a+1))+a        // Phaser.Math.Between
hit(a,b,pad) = !(a.x1+pad <= b.x0 || a.x0 >= b.x1+pad || a.y1+pad <= b.y0 || a.y0 >= b.y1+pad)   // boxes [x0,y0,x1,y1]
WALL_Y = [12,28];  WALL_BLOCK = [[0,0,72,72],[568,0,640,72],[82,0,134,32],[506,0,558,32],[186,18,230,72],[408,18,454,72],[242,0,280,64],[364,6,402,44]]
        + for lx in [163,203,243,283,323,363,403,443,483]: [lx-6,0,lx+6,15]
tagBoxes=[], stBoxes=[]
for (i=0; i < R(5,8); i++)                         // TAGS on the top wall
    n = 'tag_' + R(0,15); (w,h) = size(n)
    for t in 0..199:
        x = R(4, 636-w); y = R(12, 20)             // WALL_Y[0], WALL_Y[1]-8
        b = [x, y, x+w, y+h-2]
        if any(hit(b,o,0) for o in WALL_BLOCK) or any(hit(b,o,2) for o in tagBoxes+stBoxes): continue
        tagBoxes.push(b); image(x,y,'decor',n) origin 0,0 depth -9200; break
for (i=0; i < R(20,32); i++)                       // STICKERS on the top wall
    n = 'sticker_' + R(0,39); (w,h) = size(n)
    for t in 0..199:
        x = R(4, 636-w); y = R(13, 29-h)           // WALL_Y[0]+1, WALL_Y[1]-h+1
        b = [x,y,x+w,y+h]; inner = [x+3,y+3,x+w-3,y+h-3]
        if any(hit(b,o,0) for o in WALL_BLOCK) or any(hit(b,o,1) for o in tagBoxes) or any(hit(inner,o,0) for o in stBoxes): continue
        stBoxes.push(b); image(x,y,'decor',n) origin 0,0 depth -9199; break
PW=18, PH=26, M=3
for (px,py) in PILLARS (order 135/108, 135/210, 472/108, 472/210):
    solid = py - 42; n = R(1,3); placedP = []
    for k in 0..n-1:
        for t in 0..119:
            x = R(px+M, px+32-M-PW); y = R(solid+M, py+46-M-PH)   // x first, then y
            ok = all( max(0,PW-|x-ox|) * max(0,PH-|y-oy|) <= 0.25*PW*PH  and  |x-ox| >= 4   for (ox,oy) in placedP )
            if !ok: continue
            placedP.push((x,y))
            image(x,y,'decor','poster_'+R(0,15)) origin 0,0 depth py+46+0.1*(k+1); break     // R(0,15) drawn only after success
    for (k=0; k < R(0,3); k++)                      // re-rolled on each test
        sn = 'sticker_'+R(0,39); (w,h)=size(sn)
        image(R(px+2, px+30-w), R(solid+2, py+44-h), 'decor', sn) origin 0,0 depth py+46.5    // x R then y R, no overlap check
```
`decorateRun` never calls `Math.random()` directly (only `R`).

### c2. `scatterDecor()` – every wave start (`startWave`) and once in `create` (L2439-2501)
First destroys all previous `decorObjs` and crate colliders. Then:
```
free(x,y,w,h,gap,edge=false):
    b = [x,y,x+w,y+h]
    if edge ? (x < 12 || y+h > 348) : (x < 16 || y < 32 || x+w > 624 || y+h > 346): return false
    if b overlaps (strict; touching is ok) any FLOOR_BLOCK rect: return false
    if any EXITS[e]: hypot(x+w/2 - e.spawn.x, y+h/2 - e.spawn.y) < 34: return false
    return all( b.x1+gap <= o.x0 || b.x0 >= o.x1+gap || b.y1+gap <= o.y0 || b.y0 >= o.y1+gap   for o in placed )   // placed = this call's accumulated boxes
FLOOR_BLOCK = [[0,0,640,30],[12,28,64,70],[576,28,640,70],[190,28,226,66],[414,28,450,66],[232,0,408,106],[530,88,640,296],[8,108,90,246]]
              + for (px,py) in PILLARS: [px-4, py-68, px+37, py+50]
scatter(names, count, depth, gap=6):
    for i in 0..count-1:                            // count was evaluated once by the caller
        n = names[R(0, len-1)]
        if n startsWith 'bottle_' && random() < 0.1:   // random() is consumed only for bottle_ names
            n = 'bbroken_' + (int(n.slice(7)) % 3)
        (w,h) = size(n)
        for t in 0..59:
            x = R(16, 620-w); y = R(34, 342-h)
            if !free(x,y,w,h,gap): continue
            placed.push([x,y,x+w,y+h]); im = image(x,y,'decor',n) origin 0,0 depth <depth>
            if random() < 0.5 && !n.startsWith('puddle'): im.flipX = true     // random() consumed even for puddles
            break
scatter(['puddle_0','puddle_1','puddle_2'],  R(1,3), -9600, gap 4)
scatter(['dirt_0'..'dirt_5'],                R(6,9), -9590, gap 2)
scatter(['can_0'..'can_4'],                  R(3,5), -9580)
scatter(['bottle_0'..'bottle_4'],            R(2,4), -9580)
scatter(['baggy_0','baggy_1'],               R(0,2), -9580)
scatter(['caps_0','caps_1','caps_2'],        R(0,2), -9580)
for n in ['briefs','handbag','totebag']: if random() < 0.25: scatter([n], 1, -9580, gap 10)   // a 1-name list still draws R(0,0)
// beer crates (solid, with collision)
for (i=0; i < R(1,2); i++):                              // re-rolled each test
    n = 'crate_'+R(0,5); (w,h)=size(n)                   // 20x21
    for t in 0..79:
        left = random() < 0.5
        x = left ? 13 : R(130,460);  y = left ? R(80,300) : 347-h        // R only evaluated in the taken branch
        if !free(x,y,w,h,10,edge=true): continue
        if player exists && hypot(player.x-(x+w/2), player.y+12-(y+h/2)) < 36: continue   // (player does not exist during create)
        placed.push; image(x,y,'decor',n) origin 0,0 depth y+h
        collider rectangle centre (x+w/2, y+h-6) size (w-2) x 10 in walls AND bulletWalls; break
// bar: mats and glasses; counter BAR_COUNTER [572,108,594,268]  (cx0=572, cy0=108, cy1=268, L=160)
for f in [0.3, 0.7]: image(cx0+2, round(cy0+f*L-12), 'decor','mat') depth -9400           // (574,144) and (574,208)
kinds = ['bier','bier','longdrink','shot','shot','mate']
y = cy0 + 14 + R(0,10)
while y < cy1-23:                                        // y < 245
    image(cx0+2+R(0,7), y, 'decor', 'glass_'+kinds[R(0,5)]) depth -9300      // x's R first, then the kind's R
    y += random() < 0.4 ? R(4,8) : R(10,34)
```
Sorting: litter depths -9600..-9580 are above `base` (-10000) and below tags (-9200); crates sort with characters by `y+h`. Posters on pillars sort just above the pillar image (`py+46+0.1*(k+1)`).

---

## d. Lighting

All light code lives in `ClubScene` (L3490-3619) and the per-frame driver `updateFrame` (L3908-3945). Music section kinds are `normal | breakdown | buildup | drop` (see h).

### d1. Lamps (L2146-2164)
`LAMP_Y = 13`, `AXIS = 323`, `mirror(pts) = pts.map(([x,y]) => [646-x, y])`, `BLACKOUT_EVERY = 8`.
Target tables: `RED_163 = [[90,206],[230,158],[200,320]]`, `RED_243 = [[140,130],[280,225],[470,300]]`, `WHITE_203 = [[80,149],[250,225],[120,320]]`, `WHITE_283 = [[150,225],[300,140],[420,320]]`.
| # | x | colour group | pair id | targets (3 positions, index = `lampState[pair]`) |
|---|---|---|---|---|
| 0 | 163 | red | r1 | RED_163 |
| 1 | 203 | white | w1 | WHITE_203 |
| 2 | 243 | red | r2 | RED_243 |
| 3 | 283 | white | w2 | WHITE_283 |
| 4 | 323 | red | rc | [[323,149],[323,239],[323,320]] |
| 5 | 363 | white | w2 | mirror(WHITE_283) |
| 6 | 403 | red | r2 | mirror(RED_243) |
| 7 | 443 | white | w1 | mirror(WHITE_203) |
| 8 | 483 | red | r1 | mirror(RED_163) |
Mirrored lamps share `lampState` with their left twin (same pair id), so the picture is always left/right symmetric.
Init (L2214-2215): `for each lamp in order: lampState[lamp.pair] = Between(0,2)` (9 draws; the last lamp of a pair wins). `lampFrom = {}`, `sweep = {start:0, beats:0}`, `allRedUntil = -1`, `lightRed = true`.

### d2. Beams `drawLights(frac, pos)` (L3490-3530) – Graphics, depth 9000, ADD, cleared and redrawn every frame
Called only while `state in {wave, ready}` or (`gameover` and `danceParty`); in every other state `beams.clear()` (so **no beams in intermission, shop, level-up, chest, pause, win**; note: while paused the state is `paused` -> beams vanish).
```
allRed = pos < allRedUntil;  red = allRed || lightRed
col   = red ? 0xff2234 : 0xffffff;   boost = red ? 1.6 : 1
kind  = musicSec ? musicSec.kind : 'normal'
strength = 0.55 + 0.45*(1-frac)                       // frac = fractional part of (pos*div), div see d4
if kind == breakdown: strength = 0.45 + 0.1*(1-frac)
elif kind == buildup: strength *= 0.7 + 0.5*prog
k = sweep.beats > 0 ? clamp((pos-sweep.start)/sweep.beats, 0, 1) : 1;  ease = k*k*(3-2k)        // smoothstep
for lamp in LAMPS:
    if !allRed && lamp.red != lightRed: continue          // only lamps of the current colour (all 9 when allRed)
    (tx,ty) = lamp.targets[lampState[lamp.pair]]
    from = lampFrom[lamp.pair]
    if from && ease < 1:                                  // slow pan during breakdown
        (fx,fy) = lamp.x < AXIS ? from : (646-from.x, from.y)
        (tx,ty) = lerp((fx,fy), target, ease)
    ang = atan2(ty-13, tx-lamp.x);  n = (-sin ang, cos ang)
    for (wid, a) in [(26,.07),(18,.08),(10,.1)]:          // 3 stacked translucent trapezoids
        fill col alpha a*strength*boost: polygon [ (lamp.x+nx*2, 13+ny*2), (tx+nx*wid, ty+ny*wid*0.55), (tx-nx*wid, ty-ny*wid*0.55), (lamp.x-nx*2, 13-ny*2) ]
    for (rx, a) in [(30,.1),(20,.12),(11,.16)]:           // floor spot, 3 stacked ellipses
        fill col alpha a*strength*boost: ellipse centre (tx,ty) width rx*2 height rx*1.1
    fill col alpha 0.9: circle (lamp.x, 11) radius 3     // the lamp bulb
```
(note: the beam ellipse is compressed vertically (perspective); trapezoid half-width in y is scaled 0.55.)

### d3. Colour switch `switchLights(pos, sweepBeats)` (L3572-3584)
Returns immediately if setting `lights === false`. Else: `lightRed = !lightRed`; for each pair id of lamps whose `red === lightRed` (insertion order of the Set built from LAMPS): `lamp = first lamp of that pair with x < AXIS (else first)`; `lampFrom[pair] = lamp.targets[lampState[pair]]` (the old target); then `do next = Between(0,2) while next == lampState[pair]`; `lampState[pair] = next`. Finally `sweep = {start: pos, beats: sweepBeats}`.
So at every switch the lamps of the **new** colour jump (sweepBeats 0 -> `ease` is 1 immediately) or pan (3 beats) to a new target different from their last one.

### d4. Per-frame driver `updateFrame` (L3908-3945)
```
pos  = ClubAudio.beatPosition(now)  (beats, float; music clock or fallback clock)     beat = floor(pos)
sec  = Music.section()               {kind, prog, dropId, buId, silent}
if sec.dropId >= 0 && sec.dropId != lastDropId:  lastDropId = sec.dropId; dropHit(pos)
if beat != lastBeat:  lastBeat = beat; onBeat(beat)
div = (sec.kind == buildup) ? (sec.prog > 0.8 ? 4 : sec.prog > 0.5 ? 2 : 1) : 1
sub = floor(pos*div)
if div > 1 && sub != lastSub && sub % div != 0: switchLights(pos, 0)        // extra switches between the beats (half / quarter beats)
lastSub = sub
frac = pos*div - floor(pos*div)                                              // beam strength pulses once per (sub)beat
BW strobe: bwMode re-rolled (random() < 0.33) at each new buildup id, but bwOn has a hard `false &&` -> never active. Do not implement (note in PARITY as dead).
if state in {wave, ready} or (gameover && danceParty): drawLights(frac,pos) else beams.clear()
DJ bob (bossDecor == 'dj'):  side = beat%2==0 ? 1 : -1;  boss.x = 320 + side*2*sin(frac*PI);  boss.y = 66 + (frac<0.3 ? 2 : 0);  boss.angle = side*3*sin(frac*PI)  (degrees)
barGlow (visible in intermission): alpha = 0.6 + 0.4*(1-frac)
```
`onBeat(beat)` (L3606-3618):
```
kind = sec ? sec.kind : 'normal'
if kind == breakdown: if beat%4 == 0: switchLights(beat, 3)      // slow 3-beat pan every 4 beats
else: switchLights(beat, 0)                                      // every beat (normal, buildup, drop)
live = state in {wave, intermission, ready, shop}
if SETTINGS.shake && live && kind != breakdown: camera.shake(70, amp)    // amps in section a
dark = state == 'wave' && darkTex && kind in {normal, drop} && beat >= allRedUntil && beat % 8 == 7
if dark: renderDark()
setBlackout(dark)                                                // evaluated every beat: a blackout lasts exactly one beat
```
`dropHit(pos)` (L3599-3604): `camera.flash(380, 255,255,255)`; `shake(380, 0.014)` only if setting shake; `allRedUntil = pos + 2` (two beats of all-red lamps with boost 1.6); `setBlackout(false)`.
`flashStrobe(alpha)` (L3586): kills tweens of `strobe`, sets alpha, tween alpha -> 0 in 70 ms. Caller: item Strobo-Blendung every 6 s with `0.25` (L3269). Nothing else flashes the strobe rectangle.

### d5. Blackout (L3532-3570)
`renderDark()` on the 640x360 canvas `dark`: clear; `fillStyle rgba(0,0,0,0.95)` full rect; then `globalCompositeOperation = 'destination-out'` and for every lamp with `lamp.red == lightRed` (only the active colour): target `(tx,ty) = lamp.targets[lampState[pair]]` (no pan), `ang`, normal `n`; for `(wid, a)` in `[(30, 0.45), (20, 1)]`: erase with alpha `a` the trapezoid `(lamp.x+nx*2, 13+ny*2) -> (tx+nx*wid, ty+ny*wid*0.55) -> (tx-nx*wid, ty-ny*wid*0.55) -> (lamp.x-nx*2, 13-ny*2)` and the ellipse centred `(tx,ty)` with radii `(wid+4, (wid+4)*0.55)`. Result: world is 95 % black except lit cones/spots. The overlay image has depth 8500, so it covers characters/props (all < 8500) but **not** the beams (9000), eyes (9500), floating text (15000) or crosshair (20000).
`setBlackout(on)`: toggles `dark.visible` and the glowing eyes of all vampires (`eyes.forEach(setVisible(on))`). Also forced `false` on: dropHit, enterIntermission, win, gameOver.
Eyes: per vampire a halo and a core (`px1` 1x1 texture): halo `setScale(4)` tint 0xff2234 alpha 0.35 ADD depth 9500; core tint 0xff4050 depth 9501; positions `e.x-16+ex+0.5, e.y-16+ey+0.5` with `ex` mirrored (`31-ex`) when the sprite is flipped. `EYES`: raver and raver_glow `[[13,13],[18,13]]`, raver_thrower `[[13,11],[18,11]]`, raver_tank `[]` (no eyes). Eyes are destroyed on death (killEnemy L3390).

### d6. Exit signs / spawn telegraph `flashExit(exit)` (L3076-3090)
Tween on a dummy `{t:0}` to 1 over **1000 ms**; each update (only `state == 'wave'`): `on = floor(t*10) % 2 == 0` (5 blinks, 100 ms period... = toggles every 100 ms); on the `exitFx` Graphics (ADD, depth 8600): `fillRect(sign.x-13, sign.y-5, 26, 10)` colour 0x28e66e alpha `on ? 0.55 : 0.1`, and `fillEllipse(spawn.x, spawn.y, 60, 24)` 0x28e66e alpha `on ? 0.18 : 0.04`. Vampires spawn after the 1000 ms (`delayedCall(1000)`).
EXITS (L2116): spawn/sign = (108,42)/(108,4), (532,42)/(532,4), (108,330)/(108,353), (532,330)/(532,353).
**Verify in the harness:** `exitFx.clear()` is called in `updateFrame` (L4024) *after* the tween update of the same frame, so the effect may be erased before it is rendered. Capture a frame with the Playwright harness before implementing; if invisible in the original, implement it anyway (it is the obvious intent) and mark `note`.

### d7. Other light elements
| Element | Behaviour | Line |
|---|---|---|
| House lights | rectangle 0xfff1dc alpha 0.13 depth 8400, visible exactly in `intermission` (`enterIntermission` on, `startWave` off). Also on in `shop`/`level`/`chest` since those happen inside the intermission state | L2563, L2643 |
| Bar glow | rectangle (525,90) 52x202, 0xff2234 ADD depth 8450, visible in intermission; alpha `0.6+0.4*(1-frac)` per frame (base alpha 0.12 multiplies in the shader: effective = setAlpha value, i.e. 0.6..1.0, the 0.12 in the constructor is overridden) | L2234, L3939 |
| Chest glow | see e | L4182 |
| Lights setting (`lights`, checkbox "Lichter wechseln") | false: `switchLights` is a no-op -> lamps stay red with their initial targets; beams still drawn, shake/blackout unaffected | L3573 |
| Shake setting (`shake`, "Bildschirm wackeln") | gates the drop shake and the beat shake only | L3601, L3612 |
| Beams in gameover | drawn while `danceParty` (vampires dance in front of the DJ) | L3969 |
| Intermission beams | none (cleared in `enterIntermission` L2640) | |

### d8. Which music part drives what (summary)
| Section kind | beams strength | switch rate | camera shake per beat | blackout | other |
|---|---|---|---|---|---|
| normal (Groove, Bridge-2) | 0.55+0.45(1-frac) | every beat | 70 ms @ 0.0018 | possible on beat%8==7 | |
| breakdown (Bridge) | 0.45+0.1(1-frac), slow pan | every 4th beat, 3-beat pan | none | no | |
| buildup | x(0.7+0.5*prog) | beat, then 2x (prog>0.5), 4x (prog>0.8) | 70 ms @ 0.0018*(1+2.5 prog) | no | `silent` last beat (audio only) |
| drop | 0.55+0.45(1-frac) | every beat | 70 ms @ 0.003 | possible | first beat of drop (`dropId` change): white flash 380 ms, shake 380 ms @0.014, all lamps red for 2 beats |

---

## e. Characters, projectiles, effects

### e1. Player (L2268-2273, L3989-4015)
| Aspect | Value |
|---|---|
| Sprite | physics sprite, texture `player_pistol` / `player_katana` (switched by `setTexture` on weapon switch L3687), 32x32 centred at (x,y); start (320,230) |
| Collision body | 12x6 offset (10,25) (not drawn) |
| Depth | `feetY = y + 16` each frame; sprite `depth = feetY` |
| Shadow | `ellipse(0,0,20,6, 0x0e0e12, 1)` at `(x, feetY-1)` depth `feetY-2` |
| Ring | `ellipse 26x9`, no fill, `setStrokeStyle(1, 0xc8c8d2, 0.9)` at `(x, feetY-1)` depth `feetY-1`; with König der Tanzfläche the stroke alternates every 2 s: red `0xff2234` / white `0xffffff`, alpha 1 (L3275) |
| Facing | none (single sprite, never flipped, never rotated) |
| Switch weapon | `scale` tween to (1.15, 0.9) in 60 ms, yoyo (L3689); not on silent (load) |
| Hurt | `setTint(0xff5a68)`; alpha tween 0.35, 75 ms, yoyo, repeat 3 (= 600 ms of blinking); then alpha 1 + `clearTint` (L3330-3331); camera shake 120/0.006 |
| Unkaputtbar | alpha tween 0.4, 150 ms, yoyo, repeat 9 (3 s) (L3340) |
| Dash | invulnerable; every >=25 ms a ghost: `add.image(x,y, texture)` tint 0xe61e30 alpha 0.5 depth `player.depth-1`, tween alpha 0 in 220 ms (L3974-3980). Duration 150 ms * dashDist, speed 450 |
| Dash end with Darkroom | player alpha 0.35 for 1000 ms (L3855) |
| Bats ability | alpha 0.55 + tint 0x9a6cff for 1200 ms (L4125), removed at end (alpha 1, clearTint) |
| Mist step | origin fog circle (see e8), player teleports, alpha 0.3 -> 1 over 200 ms (L4151) |
| Crowdsurf | 600 ms flight, body position lifted by `sin(k*PI)*26` px, depth `y+40` during flight; invulnerable; landing blast + shake (L4164-4177) |
| Game over | `setTint(0x777777)`, velocity 0; vampires dance (e5) |
| Pre-wave/ready | player standing at (320,230), tick still runs but no input |
| Hit by poison puddle etc. | just the hurt effect |
| "E: Bar" prompt | Text 9px bold monospace white, stroke 0xe61e30 thickness 3, depth 15000; **never visible** (`near = false` L4016). Dead code, do not build |
| Crosshair | `Graphics` depth 20000, redrawn every frame at the mouse world position: `lineStyle(1,0xffffff,1) strokeRect(x-3,y-3,6,6)`; `fillStyle(0xe61e30) fillRect(x-1,y-1,2,2)`; drawn in all states (menus too). Touch: fixed 38 px from player in aim direction (L3941-3948) |

### e2. Player attacks
| Effect | Visual | Line |
|---|---|---|
| Pistol shot | bullet image `bullet` (4x2), `setRotation(angle)`, depth 14000, speed 300 px/s, life `134*range/300` s; spawn at `(player.x ± 12, player.y+6)` (alternating hand, both with doubleShot); fan spread step 0.16 rad. Muzzle flash: `add.circle(mx+cos*3, my+sin*3, 2.5, 0xffffff)` depth 14001, tween alpha 0 + scale 1.8 in 70 ms. Kugelhagel: 8 extra bullets every 3rd volley | L3728-3761 |
| Disco bullets (Discokugel, every 5 s) | 8 bullets tinted 0xfff3a0, `dmg 8` | L3236-3241 |
| Bullet hits wall | `hitSpark(x,y,0xc4cad6)` and bullet removed (ricochet: spark + bounce) | L3763-3772 |
| Bullet hits enemy | no spark (enemy gets hit flash + number) | L3774 |
| Katana swing | `Graphics` depth 14000: for each arc `lineStyle(4,0xe61e30,0.85)` arc centre `(x, y+2)` radius `r+2`; `lineStyle(2,0xffffff,1)` arc radius `r-1`; angles `a ± width/2`; `r = 30*katanaRange`, width `PI/2` (whirl: `2*PI`, back slash: second arc at `a+PI`); tween alpha 0 in 160 ms then destroy | L3782-3797 |
| Wave shot (right click with Kick-Drum / Sägezahn-Synth) | image `waveshot` ADD depth 14000, `setRotation(angle)`, spawns 10 px in front of the player (y+2), speed 260 px/s, life 210/260 s | L3824-3833 |
| Laser (Lasershow every 3 s) | `Graphics` depth 14500: `lineStyle(3,0xff2234,0.9) lineBetween(px,py, +700 along dir)` then `lineStyle(1,0xffffff,1)` same line; tween alpha 0 in 250 ms; `px,py = (x, y+6-8)` | L3279-3299 |
| Fog (Nebelmaschine every 8 s) | `add.circle(px,py,55,0xe8e6ea,0.22)` depth 9000, tween alpha 0 + scale 1.15 in 1600 ms | L3240-3247 |
| Scherbe (every 10 s) | decor image `broken_N` (missing, see b3) at `(px, py+4)` depth `py` until an enemy steps on it (blue spark 0xbfe8ff) | L3247-3255 |
| Poppers | floatText "Poppers" #ffd628 at `(px, py-34)`; no other visual | L3257 |
| Strobo-Blendung (every 6 s) | `flashStrobe(0.25)` (white additive flash, 70 ms) | L3269 |
| Drop the Bass (every 8 s) | blast (R 80, dur 300, small) at `(x, y+4)` | L3267 |
| Stagedive end-of-dash | blast (R 40, dur 220) | L3853 |
| Zweites Leben | blast (R 90, dur 360) | L3349 |
| Druckwelle ult | blast big (R `135*ultRadius`, dur 420) + echo 1 s later R*0.8 small | L3873-3889 |

### e3. `blast(cx, cy, R, dmg, dur, big)` visual (L3637-3681) = `BlastStarted(centre, radius, duration, big, kind)`
- If `big`: shake 220/0.012, camera flash (230,30,48) 140 ms, `core = circle(cx,cy,10,0xffffff)` depth 14500 ADD, tween `scale 3, alpha 0` in 220 ms.
- Ring `Graphics` depth 14500 ADD, redrawn every 16 ms for `dur` ms: `k = min(1, elapsed/dur)`, `r = R*(1-(1-k)^2)` (ease-out). `lineStyle((big?6:3)*(1-k)+1, 0xe61e30, 0.9*(1-k)) strokeEllipse(cx,cy, r*2, r*1.3)`; `lineStyle(2, 0xff8a94, 0.8*(1-k)) strokeEllipse(cx,cy, r*1.7, r*1.1)`; `fillStyle(0xe61e30, 0.12*(1-k)) fillEllipse(cx,cy, r*2, r*1.3)`. (ellipse height factor 0.65 = top-down perspective.)
- Sparks: `big ? 32 : 14` images `px` (2x2), angle `i/n*2PI + random*0.1`, tint `i%3 ? 0xe61e30 : 0xffffff`, ADD, depth 14600; tween to `(cx+cos*R, cy+sin*R*0.65)`, alpha 0, scale 0.5, duration `dur + random*120`, ease `Quad.Out`.
- Enemies in the (0.65 squashed) radius get damaged after `dist/R*dur*0.6` ms (gameplay, sim side).
Callers with `src`: ult `'ult'`, subwoofer `'sub'`, surf `'surf'`, others `'blast'`.

### e4. Vampires (`spawnEnemy` L3092-3123, `updateEnemies` L3125-3165)
| Aspect | Value |
|---|---|
| Textures | `raver`, `raver_glow`, `raver_tank`, `raver_thrower` (32x32, centre origin). Body sizes (not drawn) `ENEMIES.*.body` |
| Spawn | position `exit.spawn + (Between(-14,14), Between(-4,4))`; `alpha 0 -> 1` linear 300 ms (`spawning` true: untouchable) |
| Shadow | `ellipse(x, y+15, w=18 (tank 28), 5, 0x0e0e12, 1)`, depth `y+14`, follows each frame at `(x, y+15)` |
| Depth | `y + 16` |
| Facing | `setFlipX(dx < 0)` (dx = target x - e.x) |
| Hit flash | `setTint(0xff5a68)` for 80 ms (`delayedCall(80, clearTint)`) |
| Knockback | pure velocity (`knockVx/Vy`, 80 ms; tank immune) – the sprite just slides |
| Burn tick (Feuerzeug) | each second `hitSpark(x, y-6, 0x7fd8ff)` + 2 dmg number (white) |
| Hypnose | `angle = sin(now/110 + e.x) * 12` degrees (wobble in place) while hypnotised (2.5 s); reset to 0 after; shadow follows |
| Zigzag (Glow) | movement only |
| Toxic death (Glow) | green puddle (e6) |
| Death `turnToDust(e)` (L3410-3430) | `setTint(0x9a9088)`; shadow alpha 0 in 400 ms; sprite tween `scaleY 0, y+12, alpha 0` in 380 ms `Quad.In`; **22** dust specks: image `px` at `(x + Between(-8,8), (y+16) - Between(2,28))`, tint `[0x8a827a,0xa89f94,0x6e6760,0xc2b8aa][i%4]`, depth `(y+16)+1`, scale `Between(1,2)`, tween `x ± Between(-10,10)`, `y - Between(6,20)`, alpha 0, delay `Between(0,200)`, duration `Between(500,900)`, `Sine.Out`; plus a pile `ellipse(x, y+15, 14, 4, 0x6e6760, 0.8)` depth `y+15`, tween alpha 0 delay 600 duration 900 |
| End-of-wave clean-up | `killEnemy(e, false)`: the same dust animation (silent=false? `sfx('dust')` still plays) |
| Elites / traits / partner (new, not in original) | see PARITY area `new` |

### e5. Dance party after death (`startDanceParty` L2708-2751, `updateDance(pos)`)
On game over all living vampires walk to a grid in front of the DJ and dance with the beat. For each vampire sorted by `y`: `cols = max(5, ceil(sqrt(n*2.5)))`, `row = floor(i/cols)`, `col = i%cols`, `n_row = min(cols, n - row*cols)`; `danceX = 320 + (col-(n_row-1)/2)*24 + (row%2 ? 12 : 0) + Between(-3,3)`, `danceY = 112 + row*18 + Between(-2,2)`, `danceStyle = Between(0,2)`; collisions off. Walking: velocity 60 px/s toward the spot, flip toward it. Arrived (`d <= 2`): `hop = |sin(frac*PI)|` and per style: 0 jump `y = danceY - hop*4`, angle 0, flipX `beat%2==0`; 1 sway `x = danceX + sin(pos*PI)*3, y = danceY - hop*1.5, angle = sin(pos*PI)*10`; 2 nod `y = danceY - (frac<0.3 ? 2 : 0)`, `angle = beat%2 ? -6 : 6`, flipX `floor(pos/2)%2==0`. Depth `y+16`, shadow `(x, danceY+15)` depth `y+14`; eyes follow. Beams are drawn during this state. Bottles and shards are cleared.

### e6. Bottle thrower, toxic puddle, marks
- **Bottle** (`throwBottle` L3185-3215): landing marker `ellipse(tx,ty,6,3)` stroke `setStrokeStyle(1,0xff2234,0.9)` depth `ty-1`, tween `scaleX/scaleY 2.4` in 950 ms; bottle image `bottle` (5x9) depth 14000 flying 950 ms from `(e.x, e.y-12)` to the target `(tx,ty)`: position `lerp(start,target,k) + (0, -sin(k*PI)*50)`, `angle = k*720`. On landing: 8 `hitSpark` at `(tx, ty-2)` alternating colours `0x6a4a2a` (odd i) / `0xd8f0e0` (even i); marker + bottle destroyed. (No puddle/shards texture is created.)
- **Toxic puddle** (`spawnToxic` L3432-3441): container at `(x, y)` depth -9000; `outer = ellipse(0,0,30,11,0x1fa64a,0.45)`; `inner = ellipse(0,0,20,7,0x6dff7a,0.5)` ADD; container scale 0.2 -> 1 in 250 ms `Back.Out`; inner alpha tween to 0.2, 400 ms, yoyo, repeat -1; lifetime 4500 ms, then fade alpha 0 in 400 ms and destroy. (x,y = foot of the dead Glow raver: `e.y+16`.)
- **Mark / Pfandmarke** (`dropMark` L3463-3467): image `mark` (7x7) at `(x,y)`, depth `y`; spawn tween `y -> y-6` 160 ms `Quad.Out` yoyo. Magnet: moves toward `(player.x, player.y+8)` at 200 px/s inside radius `42*(1+magnet)`; collected at distance < 7 (`sfx pfand`). End of wave: auto-collect (Flaschensammler) -> each mark tweens to `(player.x, player.y+8)`, alpha 0, 450 ms `Quad.In`; otherwise (no Goldene Pfandflasche) 40 % (`round(n*0.4)`, random) fade `alpha 0, y-4` in 600 ms (L3447-3453 region: L2607-2613).
- **Chest** (after bosses, `spawnChest` L4180-4186): decor `crate_0` tinted `0xffd628` at (320,210) depth 210; glow `circle(320,214,18,0xffd628,0.18)` depth 209 ADD with tween `scale 1.35, alpha 0.05` 700 ms yoyo repeat -1; floatText "TRUHE" #ffd628 at (320,190). Opens when the player is within 20 px of (320, 214) (feet). Removed on open and at next wave.
- **XP**: no visual drop; "LEVEL UP" floatText #28e66e (player.x, y-34) + sfx `second`.

### e7. Boss Count 909 (L4169-4637, `BOSS` L2169-2177)
| State (`bossDecor`) | Visual |
|---|---|
| `dj` | `boss` image origin (0.5,1) at (320,66) depth -6000; every frame bobbing on the beat (d4): `x = 320 + side*2*sin(frac PI)`, `y = 66 + (frac<0.3 ? 2 : 0)`, `angle = side*3*sin(frac PI)` |
| `coffin` | DJ image hidden (`setVisible(false)`); the coffin is part of `base` at (263,60) |
| `leaving` (wave start after a boss wave, `bossLeavesCoffin` L4245): | sfx coffin; DJ image visible alpha 0 at coffin (263,60), angle 0, tint cleared; `flashCoffin`; alpha tween 0->1 in 250 ms; tween x,y to (320,66) after 300 ms delay, 500 ms `Quad.InOut`; then `dj` |
| `fight` (`startBossFight` L4261): wave starts, 900 ms (dj) / 1700 ms (coffin) delay | DJ image hidden; **fight sprite** `physics.sprite(320, 42, 'boss')` centre origin (so feet at 66), depth -6000, body 28x34 off (10,12). Fight starts invulnerable: `bossJumpToFloor`: 650 ms `Sine.InOut` after 300 ms delay, position `lerp((320,42)->(320,150), t) - (0, sin(t PI)*40)`, depth -6000 while `t <= 0.5` else `y+24`; on landing shake 220/0.01 + `blastFx(320, 170, 50, 0x7fd8ff)`; floatText "COUNT 909" #7fd8ff at (b.x, b.y-30), shake 250/0.008 at fight start. After landing depth = `y+24`. Walks 50 px/s between random points (flipX toward target) |
| hit | `setTint(0xff5a68)` 70 ms; floatText `-dmg` / `!dmg` at `(x+Between(-10,10), y-28)` |
| Platten (`bossDiscs` L4409) | `disc` images depth 14000 at `(b.x+14, b.y-6)`; spin `angle += 900*dt` deg; fly out, return like boomerangs; styles kurz/mittel/weit/gemischt (counts 5/3/2/4 (+1 from fight 3)), see PORT_PLAN 9A for the flight numbers |
| Bass-Drop (`bossBass` L4449) | 900 ms telegraph: `Graphics` depth 14100 ADD, `lineStyle(2, 0x7fd8ff, 0.4+0.4*abs(sin(k*12))) strokeEllipse(cx, cy, 70, 30)` with `cx=b.x, cy=b.y+24`, then ring(s): `Graphics` depth 14100 ADD, over 1500 ms, `k=(t)/1500`, `rad = 420*k`: `lineStyle(8, 0x3c8cff, 0.7*(1-k)) strokeEllipse(cx,cy, rad*2, rad*1.3)` and `lineStyle(2, 0xbfdcff, 0.9*(1-k)) strokeEllipse(cx,cy, rad*1.94, rad*1.26)`; shake 300/0.012 on release; fight 4 (`i>=3`) adds a second ring after 450 ms |
| Scratch-Dash (`bossScratch` L4505) | warn line `Graphics` depth 14100: `lineStyle(3, 0xe61e30, 0.6) lineBetween(b.x, b.y+10, b.x+cos*len, b.y+10+sin*len)`, `len = 420*dashTime/1000` (dashTime 850 ms, 1000 ms from fight 3); alpha tween 0.2, 100 ms, yoyo, repeat 2; after 650 ms line removed and the boss dashes at 420 px/s |
| Crowd-Call (`bossCrowd` L4533) | floatText "CROWD CALL!" #28e66e at (b.x, b.y-34); `flashExit` on all four exits; after 1000 ms spawn `2+fight` vampires per exit |
| Phase 2 | **dead code** (`bossPhase2` never called; `b.phase` stays 1) -> banner "PHASE 2", sfx `phase2`, tint 0x7fd8ff are never shown |
| Defeat, fights 1-3 (L4600-4637) | banner "COUNT 909 FLIEHT IN SEINEN SARG"; 30 marks dropped around `(b.x ± 22, b.y+20 ± 10)`; if on floor: after 400 ms jump to (320, 42) (500 ms, arc 40 px, depth flips at t>0.5), then `runToCoffin`: sfx `flee`, depth -6000, tween to coffin (263, 36) in 380 ms `Quad.In`, `flashCoffin`, then alpha 0 + scaleX 0.6 in 200 ms and destroyed; `bossDecor='coffin'`; wave ends 700 ms later |
| Defeat, fight 4 (wave 40, L4587-4598) | `setTint(0x8a8a92)` (stone); banner "COUNT 909 IST VERSTEINERT"; sfx `petrify`; 24 grey specks: `px` tinted 0x9a9aa2 at `(b.x±16, b.y±20)` depth `b.depth+1`, tween `y+20, alpha 0`, 900 ms, delay `k*20`; after 2600 ms the sprite stays as `stoneBoss` (statue where he fell) and the win screen opens. "Endlos weiter": stone alpha -> 0 in 600 ms, `flashCoffin`, coffin state |
| `flashCoffin` (L4255) | `rectangle(263, 34, 22, 50, 0xff2234, 0.5)` ADD depth -5500, alpha -> 0 in 500 ms |
| Boss HP bar | HTML (g) |

### e8. Ability visuals (Q / Space), L4063-4177
- **Subwoofer** (Q): box image `ab_sub` (`ICONS.r_i_knock`, 16x16) at `(x, y+10)` depth `y+10`; three pulses at 0, 600, 1200 ms: box `scale 1.3` 70 ms yoyo + `blast(x, y+6, 55*ultRadius, 8*ultDmg, 260, small, 'sub')`; box destroyed at 1500 ms. Fallback if texture missing: rectangle 12x14 0x17161b. Sfx `waveshot` at placement.
- **Hypnose** (Q): `add.circle(x, y+6, 10, 0xff6ad5, 0.25)` depth 14400 with `setStrokeStyle(2, 0xff6ad5, 0.9)`, tween `radius -> 85*ultRadius`, `alpha 0` in 450 ms; sfx `ultready`.
- **Fledermausschwarm** (Space): player alpha 0.55 + tint 0x9a6cff for 1200 ms (no bat sprites exist); sfx `dash`.
- **Nebelschritt** (Space): fog circle `circle(x, y+6, 50, 0xe8e6ea, 0.25)` depth 9000 at the **start** point, alpha -> 0 + scale 1.2 in 1800 ms; player jumps to the target and fades in (alpha 0.3 -> 1, 200 ms); sfx `dash`.
- **Crowdsurf** (Space): see e1; landing `blast(tx, ty+6, 50, 10, 250, small, 'surf')` + shake 140/0.006; sfx `dash`.
- **Dash**: ghost trail (e1), sfx `dash`.

### e9. Floating texts `floatText(x, y, text, color)` (L3621-3626)
`Text` with `fontFamily:'monospace'`, `fontSize:'10px'`, `fontStyle:'bold'`, colour per call, `stroke:'#000000'`, `strokeThickness:3`, origin 0.5, depth 15000; tween `y -> y-14`, `alpha -> 0` in **600 ms**, then destroyed.
| Text | colour | position | when | Line |
|---|---|---|---|---|
| `-<dmg>` / `!<dmg>` (crit) | `#ffffff` / `#ffd628` | `(e.x, e.y-20)` | enemy damage (rounded to 1 decimal) | L3369 |
| `-<dmg>` / `!<dmg>` | same | `(b.x + Between(-10,10), b.y-28)` | boss damage | L4319 |
| `-<dmg>` | `#ff5a68` | `(player.x, player.y-22)` | player hurt | L3327 |
| `Ausgewichen` | `#c4cad6` | player y-22 | dodge | L3313 |
| `Geblockt` | `#b05cff` | player y-22 | Awareness-Team | L3319 |
| `UNKAPUTTBAR` | `#ff3040` | player y-30 | | L3337 |
| `ZWEITES LEBEN` | `#b05cff` | player y-30 | | L3348 |
| `ULT BEREIT` | `#ff5a68` | player y-26 | ult reaches full | L3870 |
| `LEVEL UP` | `#28e66e` | player y-34 | each level | L2919 |
| `Poppers` | `#ffd628` | `(px, py-34)` | | L3257 |
| `+N Pfand` | `#5aa0ff` | player y-26 | auto-collect at wave end | L2604 |
| `−N Pfand verschwunden` | `#8a8890` | player y-26 | wave end loss | L2615 |
| `+N Zinsen` | `#5aa0ff` | player y-36, 700 ms delay | interest | L2622 |
| `+N Leben` | `#28e66e` | player y-30, 400 ms delay | regeneration after wave | L2650 |
| `<desc> <name>` (e.g. "+5 % Glück") | `#ff6ad5` | player y-44, 1300 ms delay | Afterhour-Ticket | L2591 |
| `TRUHE` | `#ffd628` | (320,190) | chest spawns | L4185 |
| ability name | `#ffd628` | player y-30 | chest pick | L4212 |
| `COUNT 909` | `#7fd8ff` | `(b.x, b.y-30)` | boss fight start | L4303 |
| `CROWD CALL!` | `#28e66e` | `(b.x, b.y-34)` | | L4535 |

### e10. `hitSpark(x, y, color)` (L3628-3635)
4 images `px` (2x2) tinted `color`, depth 15000, random angle, distance `6 + random*8`, tween to that offset with alpha 0 in 200 ms. Callers: bullet hits wall (0xc4cad6), burn tick (0x7fd8ff), bottle shatter (8x), Scherbe hit (0xbfe8ff).

---

## f. Tweens and timers that affect visuals (complete list)
| What | Target / property | Duration, ease, repeat | Line |
|---|---|---|---|
| Vampire spawn fade | alpha 0->1 | 300 ms linear | L3105 |
| Vampire hit flash | tint 0xff5a68 then clear | `delayedCall 80` | L3374 |
| Boss hit flash | tint 0xff5a68 then clear | `delayedCall 70` | L4318 |
| Death dust (sprite) | scaleY 0, y+12, alpha 0 | 380 ms `Quad.In` | L3416 |
| Death shadow | alpha 0 | 400 ms | L3415 |
| Dust specks | x,y,alpha | 500-900 ms `Sine.Out`, delay 0-200 | L3422 |
| Dust pile | alpha 0 | delay 600, 900 ms | L3430 |
| Float text | y-14, alpha 0 | 600 ms | L3625 |
| Hit spark | x,y,alpha | 200 ms | L3632 |
| Muzzle flash | alpha 0, scale 1.8 | 70 ms | L3747 |
| Katana arc | alpha 0 | 160 ms | L3796 |
| Blast core | scale 3, alpha 0 | 220 ms | L3641 |
| Blast ring | per 16 ms timer | `dur` ms | L3646-3660 |
| Blast sparks | x,y,alpha,scale | `dur+rand*120`, `Quad.Out` | L3668 |
| Laser | alpha 0 | 250 ms | L3288 |
| Strobe | alpha -> 0 | 70 ms | L3589 |
| Player hurt blink | alpha 0.35 | 75 ms yoyo repeat 3 | L3331 |
| Unkaputtbar blink | alpha 0.4 | 150 ms yoyo repeat 9 | L3340 |
| Weapon switch squash | scale (1.15,0.9) | 60 ms yoyo | L3689 |
| Dash ghost | alpha 0.5 -> 0 | 220 ms | L3977 |
| Darkroom | alpha 0.35 -> `delayedCall 1000` -> 1 | | L3855 |
| Mist step | player alpha 0.3 -> 1 | 200 ms | L4151 |
| Mist fog | alpha 0, scale 1.2 | 1800 ms | L4146 |
| Nebelmaschine fog | alpha 0, scale 1.15 | 1600 ms | L3247 |
| Hypnose ring | radius, alpha | 450 ms | L4117 |
| Subwoofer pulse | box scale 1.3 | 70 ms yoyo, at 0/600/1200 ms; destroy 1500 | L4104-4109 |
| Bottle flight / marker | position arc, angle 720 / scale 2.4 | 950 ms | L3192-3214 |
| Toxic puddle | scale 0.2->1 `Back.Out`; inner alpha 0.2 yoyo repeat -1; fade out | 250 ms; 400 ms; 400 ms | L3436-3453 |
| Mark spawn hop | y-6 | 160 ms yoyo `Quad.Out` | L3466 |
| Mark auto-collect | x,y,alpha 0 | 450 ms `Quad.In` | L2606 |
| Mark loss fade | alpha 0, y-4 | 600 ms | L2613 |
| Chest glow | scale 1.35, alpha 0.05 | 700 ms yoyo repeat -1 | L4183 |
| Exit flash | dummy t 0->1, blinks every 100 ms | 1000 ms | L3079-3090 |
| Boss jump to floor | position arc | delay 300, 650 ms `Sine.InOut` | L4330 |
| Boss scratch warn | alpha 0.2 | 100 ms yoyo repeat 2 | L4519 |
| Boss bass telegraph / ring | 16 ms timer | 900 ms / 1500 ms | L4455, L4477 |
| `blastFx` | ellipse grows, alpha | 300 ms | L4547-4554 |
| Boss leaves coffin | alpha 0->1 / move | 250 ms / delay 300 + 500 ms `Quad.InOut` | L4249-4250 |
| Boss flee | jump 500 ms (delay 400), run 380 ms `Quad.In`, fade 200 ms | | L4612-4630 |
| Stone specks | y+20, alpha 0 | 900 ms, delay k*20 | L4594 |
| Coffin flash | alpha 0 | 500 ms | L4258 |
| HUD banner | CSS keyframes | 2.2 s ease-out | CSS L25-26 |
| HUD help fade | opacity | 1 s transition, hidden after 12 s | L2066, CSS L27 |

---

## g. HTML/CSS UI (overlay above the canvas)

Everything is DOM inside `#game` (the 16:9 box). **`1cqw` = 1 % of the width of `#game`** (`container-type: size`), so every size scales with the game box; the Unity UI must use the same unit (`Cqw` helper, see theme plan). Font stack of the whole page (`html, body`, L8): `ui-monospace, "Cascadia Mono", Consolas, monospace` (Unity: Cascadia Mono). Text colour `#e8e6ea`. Buttons use `font: inherit`.
Z-order = DOM order (later = on top): touch layer, `#hud-left`, `#hud-right`, `#gear`, `#boss-bar`, `#banner`, `#hud-help`, `#ov-inter` (panel), `#ov-chest`, `#ov-level`, `#ov-shop`, `#ov-over`, `#ov-win`, `#ov-pause`, `#ov-testshop`, `#start` (all `.ov` are `position:absolute; inset:0` with a 0.82-alpha dark backdrop, except `#ov-inter` which is a small centred `.panel` and does not cover the map). `.gone { display:none !important }` hides.

### g1. The CSS, verbatim (L7-166)
```css
  html, body { margin: 0; height: 100%; background: #0d0d10; color: #e8e6ea; font-family: ui-monospace, "Cascadia Mono", Consolas, monospace; overflow: hidden; }
  #stage { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; }
  #game { position: relative; width: min(100vw, 177.78vh); height: min(56.25vw, 100vh); container-type: size; }
  #game canvas { cursor: none; display: block; image-rendering: pixelated; }
  .hud { position: absolute; pointer-events: none; font-size: 1.5cqw; text-shadow: 0 0 0.3cqw #000, 0 0 0.3cqw #000; }
  #hud-left { top: 1.4cqw; left: 2.2cqw; display: flex; flex-direction: column; gap: 0.45cqw; }
  .bar { width: 14cqw; height: 0.9cqw; background: #26252b; border: 0.15cqw solid #000; }
  .bar > div { height: 100%; width: 100%; }
  #hud-hp-fill { background: #c4cad6; }
  #hud-dash-fill { background: #8c0c1a; }
  #hud-dash-fill.ready { background: #e61e30; }
  #hud-ult-fill { width: 0; background: #8c0c1a; }
  #hud-ult.ready #hud-ult-fill { background: #ff2234; box-shadow: 0 0 1cqw #ff2234; }
  #hud-ult.ready + .lbl { color: #ff5a68; font-weight: 700; }
  .lbl { color: #c9c6cd; font-size: 1.3cqw; }
  .k { color: #8a8890; }
  #hud-weapon { color: #fff; font-weight: 700; }
  #hud-right { top: 1.4cqw; right: 6.4cqw; text-align: right; display: flex; flex-direction: column; gap: 0.3cqw; }
  #hud-wave { color: #e61e30; font-weight: 700; }
  #hud-timer { color: #fff; font-size: 2.2cqw; font-weight: 700; }
  #hud-marks-row { color: #5aa0ff; }
  #hud-music { color: #8a8890; font-size: 1.2cqw; }
  #gear { position: absolute; top: 1.2cqw; right: 1.6cqw; width: 3.6cqw; height: 3.6cqw; padding: 0.5cqw; border: 0.15cqw solid #3a3940; background: rgba(13,13,16,0.7); color: #e8e6ea; cursor: pointer; display: flex; align-items: center; justify-content: center; }
  #gear:hover, #gear:focus-visible { border-color: #e61e30; outline: none; }
  #gear svg { width: 100%; height: 100%; }
  #banner { position: absolute; top: 34%; left: 0; right: 0; text-align: center; font-size: 4cqw; font-weight: 700; color: #fff; text-shadow: 0 0 1cqw #e61e30, 0 0 0.3cqw #000; opacity: 0; pointer-events: none; }
  #banner.show { animation: bannerIn 2.2s ease-out forwards; }
  @keyframes bannerIn { 0% { opacity: 0; transform: scale(1.3); } 12% { opacity: 1; transform: scale(1); } 75% { opacity: 1; } 100% { opacity: 0; } }
  #hud-help { bottom: 1.4cqw; left: 0; right: 0; text-align: center; font-size: 1.3cqw; transition: opacity 1s; }
  #hud-help.hidden { opacity: 0; }
  #touch { position: absolute; inset: 0; display: none; pointer-events: none; }
  body.touch #touch { display: block; }
  body.touch #game, body.touch #game canvas { touch-action: none; }
  .tzone { position: absolute; bottom: 0; height: 72%; pointer-events: auto; touch-action: none; }
  #tz-move { left: 0; width: 42%; }
  #tz-aim { right: 0; width: 42%; }
  .stick { position: absolute; width: 13cqw; height: 13cqw; margin: -6.5cqw 0 0 -6.5cqw; border-radius: 50%; border: 0.3cqw solid rgba(255,255,255,0.35); background: rgba(255,255,255,0.06); display: none; pointer-events: none; }
  .stick .knob { position: absolute; left: 50%; top: 50%; width: 5.5cqw; height: 5.5cqw; margin: -2.75cqw 0 0 -2.75cqw; border-radius: 50%; background: rgba(230,30,48,0.75); }
  #stick-aim .knob { background: rgba(255,255,255,0.6); }
  .tbtn { position: absolute; width: 8cqw; height: 8cqw; border-radius: 50%; border: 0.3cqw solid rgba(255,255,255,0.4); background: rgba(23,22,27,0.6); color: #fff; font: inherit; font-size: 1.4cqw; font-weight: 700; pointer-events: auto; touch-action: none; padding: 0; }
  .tbtn:active { background: rgba(230,30,48,0.6); }
  #tb-dash { right: 3cqw; top: 26%; }
  #tb-ult { right: 12.5cqw; top: 26%; border-color: #ff5a68; }
  #tb-swap { left: 3cqw; top: 26%; }
  #tb-skill { right: 22cqw; top: 26%; }
  .tbtn.small { width: 5.5cqw; height: 5.5cqw; font-size: 1.6cqw; right: 1.5cqw; top: 1.5cqw; }
  #rotate { display: none; }
  @media (orientation: portrait) { body.touch #rotate { display: block; position: fixed; left: 0; right: 0; top: 2vh; z-index: 50; pointer-events: none; color: #ffd628; font: 700 4vw monospace; text-align: center; text-shadow: 0 0 1vw #000; } }
  .ov { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 1.1cqw; background: rgba(13,13,16,0.82); text-align: center; }
  .gone { display: none !important; }
  .ov h1 { margin: 0; font-size: 4cqw; color: #fff; }
  .ov p { margin: 0; font-size: 1.6cqw; color: #c9c6cd; }
  .ov b { color: #5aa0ff; }
  .btn { padding: 0.7cqw 1.8cqw; border: 0.2cqw solid #e61e30; background: #17161b; color: #fff; font: inherit; font-size: 1.5cqw; cursor: pointer; }
  .btn:hover, .btn:focus-visible { background: #e61e30; outline: none; }
  .btn.ghost { border-color: #3a3940; }
  .set { display: flex; align-items: center; gap: 1.2cqw; font-size: 1.7cqw; color: #e8e6ea; cursor: pointer; }
  .set input { width: 2cqw; height: 2cqw; accent-color: #e61e30; cursor: pointer; }
  .set small { color: #8a8890; font-size: 1.2cqw; }
  /* Pause zwischen den Wellen: kleines Panel oben, die Map bleibt begehbar */
  .panel { position: absolute; top: 50%; left: 50%; transform: translate(-50%, -50%); padding: 1cqw 1.8cqw; background: rgba(13,13,16,0.85); border: 0.15cqw solid #e61e30; text-align: center; display: flex; flex-direction: column; gap: 0.6cqw; align-items: center; }
  .panel h2 { margin: 0; font-size: 2.2cqw; color: #fff; }
  .panel p { margin: 0; font-size: 1.3cqw; color: #c9c6cd; }
  .row { display: flex; gap: 1cqw; }
  /* Shop */
  #ov-shop { justify-content: flex-start; padding-top: 3cqw; gap: 1.2cqw; }
  #ov-shop h1 { font-size: 3cqw; color: #ff5a68; }
  #shop-top { font-size: 1.6cqw; color: #c9c6cd; }
  #shop-cards { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 1.4cqw; width: 84cqw; }
  .card { background: #17161b; border: 0.3cqw solid #a3a3ab; padding: 1.2cqw 1cqw; display: flex; flex-direction: column; align-items: center; gap: 0.5cqw; min-height: 24cqw; }
  .card.sold { opacity: 0.4; }
  #hud-xp-fill { width: 0; background: #28e66e; }
  #ov-level { gap: 1.2cqw; }
  #ov-level h1 { font-size: 3.4cqw; color: #28e66e; }
  #ov-level-sub { font-size: 1.6cqw; }
  #chest-cards { display: grid; grid-template-columns: repeat(2, 26cqw); gap: 1.4cqw; }
  #level-cards { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 1.4cqw; width: 84cqw; }
  .lvcard { font: inherit; color: inherit; cursor: pointer; min-height: 20cqw; }
  .lvcard:hover, .lvcard:focus-visible { background: #24232a; outline: none; transform: translateY(-0.3cqw); }
  #level-msg { min-height: 1.8cqw; font-size: 1.4cqw; color: #ffd628; }
  .card .icon { width: 6.4cqw; height: 6.4cqw; image-rendering: pixelated; }
  .cname { font-size: 1.6cqw; font-weight: 700; color: #fff; }
  .crar { font-size: 1.1cqw; text-transform: uppercase; letter-spacing: 0.1cqw; }
  .cdesc { font-size: 1.25cqw; color: #c9c6cd; flex: 1; line-height: 1.35; }
  .cown { font-size: 1.1cqw; color: #8a8890; }
  .cbuy { width: 100%; font-size: 1.3cqw; }
  #shop-msg { min-height: 1.8cqw; font-size: 1.4cqw; color: #ffd628; }
  #shop-owned { display: flex; flex-wrap: wrap; gap: 0.6cqw; justify-content: center; max-width: 84cqw; min-height: 3cqw; }
  .own { position: relative; display: inline-flex; align-items: flex-end; }
  .own img { width: 3cqw; height: 3cqw; image-rendering: pixelated; }
  .own b { font-size: 1cqw; color: #fff; }
  #start .row { margin-top: 1cqw; }
  #boss-bar { top: 1.4cqw; left: 50%; transform: translateX(-50%); width: 34cqw; text-align: center; }
  #boss-name { font-size: 1.6cqw; font-weight: 700; color: #7fd8ff; letter-spacing: 0.2cqw; }
  #boss-num { color: #c9c6cd; font-weight: 400; font-size: 1.2cqw; letter-spacing: 0; }
  #boss-track { height: 1.2cqw; background: #26252b; border: 0.2cqw solid #000; margin-top: 0.3cqw; }
  #boss-fill { height: 100%; width: 100%; background: linear-gradient(90deg, #3c8cff, #7fd8ff); }
  #pause-items { position: absolute; left: 2cqw; top: 2cqw; width: 22cqw; text-align: left; border: 0.15cqw solid #3a3940; background: rgba(23,22,27,0.9); padding: 1cqw; }
  #pause-items h2 { margin: 0 0 0.8cqw; font-size: 1.6cqw; color: #fff; }
  #pause-stats { position: absolute; right: 2cqw; top: 2cqw; width: 20cqw; max-height: calc(100% - 10cqw); overflow-y: auto; text-align: left; border: 0.15cqw solid #3a3940; background: rgba(23,22,27,0.9); padding: 1cqw; }
  #ov-testshop { justify-content: flex-start; padding-top: 2cqw; gap: 0.8cqw; }
  #ov-testshop h1 { font-size: 2.6cqw; color: #ff5a68; margin: 0; }
  #testshop-sub { font-size: 1.2cqw; color: #8a8890; margin: 0; }
  #testshop-scroll { width: 92cqw; max-height: 42cqw; overflow-y: auto; padding: 0.3cqw; text-align: left; }
  #testshop-scroll h2 { font-size: 1.5cqw; color: #fff; margin: 0.6cqw 0 0.5cqw; }
  #testshop-cards { display: grid; grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 0.7cqw; }
  #testshop-ups { display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 0.7cqw; }
  .ucard { background: #17161b; border: 0.2cqw dashed #3a3940; padding: 0.5cqw 0.6cqw; display: flex; flex-direction: column; gap: 0.3cqw; opacity: 0.65; }
  .ucard.on { opacity: 1; border-color: #28e66e; background: #1d2620; }
  .ucard .uhead { display: flex; align-items: center; gap: 0.5cqw; }
  .ucard img { width: 2.6cqw; height: 2.6cqw; image-rendering: pixelated; }
  .ucard .cname { font-size: 1.15cqw; font-weight: 700; color: #fff; }
  .ucard .cdesc { font-size: 1cqw; color: #c9c6cd; }
  .ucard .urow { display: flex; gap: 0.3cqw; }
  .ub { flex: 1; font: inherit; font-size: 1cqw; background: #0d0d10; color: #e8e6ea; border: 0.15cqw solid #a3a3ab; padding: 0.2cqw 0; cursor: pointer; }
  .ub:disabled { opacity: 0.3; cursor: default; }
  .ub:hover:not(:disabled) { background: #26222e; }
  .tcard { background: #17161b; border: 0.25cqw solid #a3a3ab; padding: 0.6cqw; display: flex; flex-direction: column; align-items: center; gap: 0.2cqw; cursor: pointer; font: inherit; color: #e8e6ea; text-align: center; opacity: 0.55; }
  .tcard:hover { opacity: 0.9; }
  .tcard.on { opacity: 1; background: #26222e; box-shadow: 0 0 0 0.25cqw #fff inset; }
  .tcard img { width: 3.6cqw; height: 3.6cqw; image-rendering: pixelated; }
  .tcard .cname { font-size: 1.15cqw; font-weight: 700; color: #fff; }
  .tcard .cdesc { font-size: 0.95cqw; line-height: 1.3; color: #c9c6cd; }
  .tcard .stl { font-size: 0.95cqw; }
  .tcard .town { font-size: 0.9cqw; text-transform: uppercase; letter-spacing: 0.1cqw; color: #28e66e; }
  .vol { display: grid; grid-template-columns: 9cqw 26cqw 7cqw; align-items: center; justify-content: center; column-gap: 1.2cqw; row-gap: 0.8cqw; font-size: 1.7cqw; color: #e8e6ea; margin: 0.3cqw auto; }
  .vol label { text-align: right; white-space: nowrap; }
  .vol input { width: 100%; margin: 0; }
  .vol span { text-align: left; white-space: nowrap; }
  .btn.diff { display: flex; flex-direction: column; align-items: center; gap: 0.2cqw; }
  .btn.diff small { font-size: 1cqw; opacity: 0.75; font-weight: 400; }
  .btn.diff.on { background: #e61e30; border-color: #e61e30; color: #fff; }
  #start .keys { font-size: 1.3cqw; color: #8a8890; max-width: 70cqw; line-height: 1.5; }
  #muschel { position: absolute; right: 2cqw; bottom: 2cqw; display: flex; flex-direction: column; align-items: flex-end; gap: 0.5cqw; }
  #muschel-pass { display: flex; align-items: center; gap: 0.6cqw; font-size: 1.3cqw; }
  #muschel-pass.gone { display: none; }
  #set-muschel { width: 14cqw; font: inherit; font-size: 1.4cqw; background: #17161b; color: #fff; border: 0.15cqw solid #3a3940; padding: 0.3cqw 0.6cqw; }
  #muschel-msg { color: #ff5a68; }
  #btn-muschel.on { background: #b05cff; border-color: #b05cff; color: #fff; }
  #pause-stats h2 { margin: 0 0 0.6cqw; font-size: 1.6cqw; color: #fff; }
  #pause-stats-list { list-style: none; margin: 0; padding: 0; }
  #pause-stats-list li { display: flex; justify-content: space-between; gap: 1cqw; font-size: 1.25cqw; line-height: 1.6; color: #e8e6ea; border-bottom: 0.1cqw solid #26252b; cursor: help; }
  #pause-stats-list li.up .sv { color: #28e66e; }
  #pause-stats-list li.down .sv { color: #ff4050; }
  #pause-stats-list li.sep { color: #8a8890; font-size: 1cqw; text-transform: uppercase; letter-spacing: 0.1cqw; border: 0; margin-top: 0.6cqw; cursor: default; }
  .stl { margin-top: 0.3cqw; font-size: 1.15cqw; line-height: 1.35; }
  .stl .up { color: #28e66e; }
  .stl .down { color: #ff4050; }
  #pause-list { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: repeat(5, minmax(0, 1fr)); gap: 0.6cqw; }
  #pause-list li { position: relative; aspect-ratio: 1; border: 0.2cqw solid #a3a3ab; background: #0d0d10; display: flex; align-items: center; justify-content: center; cursor: help; }
  #pause-list img { width: 80%; height: 80%; image-rendering: pixelated; }
  #pause-list .cnt { position: absolute; right: 0.1cqw; bottom: 0; font-size: 1cqw; color: #fff; text-shadow: 0 0 0.3cqw #000; }
  #pause-list .tip { display: none; position: absolute; left: 110%; top: 0; z-index: 5; width: 22cqw; padding: 0.7cqw 0.9cqw; background: #17161b; border: 0.2cqw solid #a3a3ab; text-align: left; pointer-events: none; }
  #pause-list li:hover .tip, #pause-list li:focus .tip { display: block; }
  #pause-list .tn { font-size: 1.4cqw; font-weight: 700; color: #fff; }
  #pause-list .tr { font-size: 1cqw; text-transform: uppercase; letter-spacing: 0.1cqw; }
  #pause-list .td { font-size: 1.2cqw; color: #c9c6cd; line-height: 1.35; margin-top: 0.3cqw; }
  #pause-list .empty { grid-column: 1 / -1; aspect-ratio: auto; border: 0; background: none; color: #8a8890; font-size: 1.2cqw; justify-content: flex-start; cursor: default; }
```

### g2. The DOM, verbatim (L168-354; the long SVG path of the gear icon is shortened, it is the Feather "settings" icon, 24x24 viewBox, stroke 2, `currentColor`)
```html
<div id="rotate">Tipp: Handy quer halten</div>
<div id="stage">
  <div id="game">
    <div id="touch">
      <div class="tzone" id="tz-move"></div>
      <div class="tzone" id="tz-aim"></div>
      <div class="stick" id="stick-move"><div class="knob"></div></div>
      <div class="stick" id="stick-aim"><div class="knob"></div></div>
      <button class="tbtn" id="tb-dash" type="button">Move</button>
      <button class="tbtn" id="tb-ult" type="button">Q</button>
      <button class="tbtn" id="tb-swap" type="button">Waffe</button>
      <button class="tbtn" id="tb-skill" type="button">Welle</button>
      <button class="tbtn small" id="tb-pause" type="button">II</button>
    </div>
    <div class="hud" id="hud-left">
      <div class="bar" id="hud-hp"><div id="hud-hp-fill"></div></div>
      <div class="lbl" id="hud-hp-label">Leben 100 / 100</div>
      <div><span class="k">Waffe</span> <span id="hud-weapon">Pistolen</span> <span class="k">[Q]</span></div>
      <div class="bar"><div id="hud-dash-fill" class="ready"></div></div>
      <div class="lbl" id="hud-dash-label">Dash bereit</div>
      <div class="bar" id="hud-ult"><div id="hud-ult-fill"></div></div>
      <div class="lbl" id="hud-ult-label">Ult 0 / 40</div>
      <div class="bar" id="hud-xp"><div id="hud-xp-fill"></div></div>
      <div class="lbl" id="hud-xp-label">Level 0</div>
    </div>
    <div class="hud" id="hud-right">
      <div id="hud-wave">Welle 1 / 40</div>
      <div id="hud-timer">0:30</div>
      <div id="hud-marks-row">Pfandmarken <span id="hud-marks">0</span></div>
      <div id="hud-music">Musik an [M]</div>
    </div>
    <button id="gear" type="button" aria-label="Einstellungen">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="3"/><path d="..."/></svg>
    </button>
    <div class="hud gone" id="boss-bar">
      <div id="boss-name">COUNT 909 <span id="boss-num"></span></div>
      <div id="boss-track"><div id="boss-fill"></div></div>
    </div>
    <div id="banner"></div>
    <div class="hud" id="hud-help">WASD laufen · Maus zielen · Linksklick angreifen · Rechtsklick Welle · Q Fähigkeit · Leertaste Bewegung · F / Mausrad Waffe · Esc Pause</div>

    <div class="panel gone" id="ov-inter">
      <h2 id="ov-inter-title">Welle 1 geschafft</h2>
      <p id="ov-inter-sub">E öffnet den Shop, Leertaste startet die nächste Welle.</p>
      <div class="row">
        <button class="btn ghost" id="btn-shop" type="button">Shop [E]</button>
        <button class="btn" id="btn-next" type="button">Nächste Welle [Leertaste]</button>
      </div>
    </div>
    <div class="ov gone" id="ov-chest">
      <h1>TRUHE</h1>
      <div class="k">Nimm eine neue Fähigkeit oder behalte deine</div>
      <div id="chest-cards"></div>
      <button class="btn ghost" id="btn-chest-skip" type="button">Behalten</button>
    </div>
    <div class="ov gone" id="ov-level">
      <h1 id="ov-level-title">LEVEL 1</h1>
      <div id="ov-level-sub" class="k">Wähle ein Upgrade</div>
      <div id="level-cards"></div>
      <div id="level-msg"></div>
      <button class="btn ghost" id="btn-level-reroll" type="button">Neu würfeln · 2 Pfand</button>
    </div>
    <div class="ov gone" id="ov-shop">
      <h1>BAR</h1>
      <div id="shop-top">Pfandmarken: <b id="shop-marks">0</b></div>
      <div id="shop-cards"></div>
      <div id="shop-msg"></div>
      <div class="row">
        <button class="btn ghost" id="btn-reroll" type="button">Neu würfeln · 5</button>
        <button class="btn ghost" id="btn-shop-close" type="button">Zurück [E]</button>
        <button class="btn" id="btn-shop-next" type="button">Nächste Welle</button>
      </div>
      <p class="k">Deine Items</p>
      <div id="shop-owned"></div>
    </div>
    <div class="ov gone" id="ov-over">
      <h1>Du bist zu Staub zerfallen</h1>
      <p>Erreicht: Welle <b id="ov-over-wave">1</b> · Bestleistung: Welle <b id="ov-over-best">0</b> geschafft</p>
      <button class="btn" id="btn-new" type="button">Neuer Run</button>
    </div>
    <div class="ov gone" id="ov-win">
      <h1>Run geschafft</h1>
      <p>Alle 40 Wellen überlebt · Pfandmarken: <b id="ov-win-marks">0</b></p>
      <div class="row"><button class="btn" id="btn-win-endless" type="button">Endlos weiter</button><button class="btn ghost" id="btn-win-new" type="button">Neuer Run</button></div>
    </div>
    <div class="ov gone" id="ov-pause">
      <div id="pause-items">
        <h2>Deine Items</h2>
        <ul id="pause-list"></ul>
      </div>
      <div id="pause-stats">
        <h2>Werte</h2>
        <ul id="pause-stats-list"></ul>
      </div>
      <h1>Einstellungen</h1>
      <div class="vol">
        <label for="set-musicvol">Musik</label><input type="range" id="set-musicvol" min="0" max="100" step="5" value="100"><span id="set-musicvol-out">100 %</span>
        <label for="set-sfxvol">Effekte</label><input type="range" id="set-sfxvol" min="0" max="100" step="5" value="35"><span id="set-sfxvol-out">35 %</span>
      </div>
      <div class="row" id="music-row" style="align-items:center">
        <button class="btn ghost" id="btn-folder" type="button">Songs wählen</button>
        <button class="btn ghost gone" id="btn-next-song" type="button">Nächster Song</button>
        <button class="btn ghost gone" id="btn-music-off" type="button">Eigene Musik aus</button>
        <input type="file" id="set-folder" accept=".mp3,.wav,.ogg,.m4a,.aac,.flac,.opus,audio/*" multiple class="gone">
      </div>
      <div class="row gone" id="music-info" style="align-items:center;font-size:1.4cqw;color:#e8e6ea">
        <span id="music-now" style="max-width:30cqw;overflow:hidden;text-overflow:ellipsis;white-space:nowrap"></span>
        <span>BPM</span>
        <input id="set-bpm" type="number" min="40" max="250" step="0.1" style="width:8cqw;font:inherit;font-size:1.5cqw;background:#17161b;color:#fff;border:0.15cqw solid #3a3940;padding:0.3cqw 0.6cqw">
        <button class="btn ghost" id="btn-half" type="button" title="Halbes Tempo">÷2</button>
        <button class="btn ghost" id="btn-double" type="button" title="Doppeltes Tempo">×2</button>
        <button class="btn ghost" id="btn-tap" type="button" title="Mindestens 4-mal im Takt tippen">Tap</button>
      </div>
      <div class="row gone" id="music-map-row" style="flex-direction:column;align-items:center;gap:0.4cqw">
        <canvas id="music-map" width="400" height="12" style="width:40cqw;height:1.2cqw;image-rendering:pixelated;background:#17161b"></canvas>
        <span style="font-size:1.1cqw;color:#8a8890"><b style="color:#5a5a64">■</b> normal <b style="color:#3c8cff">■</b> Breakdown <b style="color:#ffd628">■</b> Build-up <b style="color:#e61e30">■</b> Drop</span>
      </div>
      <label class="set"><input type="checkbox" id="set-shake" checked> Bildschirm wackeln</label>
      <label class="set"><input type="checkbox" id="set-lights" checked> Lichter wechseln</label>
      <div class="row" style="align-items:center">
        <button class="btn ghost" id="btn-test" type="button">Testmodus</button>
      </div>
      <div class="row gone" id="test-pass" style="align-items:center;font-size:1.4cqw;color:#e8e6ea">
        <span>Passwort</span>
        <input id="set-pass" type="password" autocomplete="off" style="width:10cqw;font:inherit;font-size:1.5cqw;background:#17161b;color:#fff;border:0.15cqw solid #3a3940;padding:0.3cqw 0.6cqw">
        <button class="btn" id="btn-pass" type="button">OK</button>
        <span id="pass-msg" style="color:#ff5a68"></span>
      </div>
      <div class="row" id="test-jump">
        <label class="set" for="set-wave">Zu Welle springen</label>
        <input id="set-wave" type="number" min="1" max="999" value="10" style="width:7cqw;font:inherit;font-size:1.6cqw;background:#17161b;color:#fff;border:0.15cqw solid #3a3940;padding:0.3cqw 0.6cqw">
        <button class="btn ghost" id="btn-jump" type="button">Springen</button>
        <button class="btn ghost" id="btn-testshop" type="button">Test-Shop</button>
      </div>
      <div class="row" id="pause-actions">
        <button class="btn" id="btn-resume" type="button">Weiter [Esc]</button>
        <button class="btn ghost" id="btn-abort" type="button">Run abbrechen</button>
      </div>
      <div id="muschel">
        <div class="gone" id="muschel-pass">
          <input id="set-muschel" type="password" autocomplete="off" placeholder="Passwort">
          <button class="btn" id="btn-muschel-ok" type="button">OK</button>
          <span id="muschel-msg"></span>
        </div>
        <button class="btn ghost" id="btn-muschel" type="button">Frau Muschel</button>
      </div>
      <div class="row gone" id="abort-confirm" style="align-items:center;font-size:1.4cqw;color:#e8e6ea">
        <span>Wirklich abbrechen? Der Run ist dann verloren.</span>
        <button class="btn" id="btn-abort-yes" type="button">Ja, abbrechen</button>
        <button class="btn ghost" id="btn-abort-no" type="button">Nein</button>
      </div>
    </div>
    <div class="ov gone" id="ov-testshop">
      <h1>Test-Shop</h1>
      <p id="testshop-sub">Alles gratis · Level-Upgrades: Seltenheit anklicken zum Hinzufügen, − entfernt eins · Items: Klick kauft oder entfernt</p>
      <div id="testshop-scroll">
        <h2>Level-Upgrades</h2>
        <div id="testshop-ups"></div>
        <h2>Pfand-Items</h2>
        <div id="testshop-cards"></div>
      </div>
      <div class="row">
        <button class="btn ghost" id="btn-testshop-all" type="button">Alle entfernen</button>
        <button class="btn" id="btn-testshop-back" type="button">Zurück</button>
      </div>
    </div>
    <div class="ov" id="start">
      <h1>AFTER HOUR</h1>
      <div class="row" id="diff-row">
        <button class="btn ghost diff" type="button" data-diff="leicht">Leicht · 130 BPM</button>
        <button class="btn ghost diff" type="button" data-diff="normal">Normal · 140 BPM</button>
        <button class="btn ghost diff" type="button" data-diff="mittel">Mittel · 150 BPM</button>
        <button class="btn ghost diff" type="button" data-diff="schwer">Schwer · 160 BPM</button>
        <button class="btn ghost diff" type="button" data-diff="orig">Original Tempo</button>
      </div>
      <div class="row" id="start-songs-row" style="align-items:center">
        <button class="btn ghost" id="btn-start-songs" type="button">Eigene Songs wählen</button>
        <span id="start-songs" style="font-size:1.3cqw;color:#8a8890"></span>
      </div>
      <div class="row">
        <button class="btn gone" id="btn-continue" type="button">Weiterspielen</button>
        <button class="btn" id="btn-start" type="button">Neuer Run</button>
      </div>
    </div>
  </div>
</div>
```

### g3. Rarities, stat names, formats (L1793-1860)
| key | German name | colour (border / text) | weights phase 0 (wave<10) / 1 (<20) / 2 | tier index |
|---|---|---|---|---|
| common | Häufig | `#a3a3ab` | 90 / 40 / 10 | 0 |
| uncommon | Ungewöhnlich | `#28e66e` | 9 / 50 / 20 | 1 |
| rare | Selten | `#3c8cff` | 1 / 9 / 30 | 2 |
| legend | Legendär | `#b05cff` | 0 / 1 / 35 | 3 |
| mythic | Mythisch | `#ff3040` | 0 / 0 / 5 | 4 |
Mythic items exist only as `c32..c35`; level-upgrades use the same colours for tiers 0..4 (value x1..x5, see PORT_PLAN 6C).
Stat names (`STATS`, L1812-1836; unit in brackets): Max. Leben, Regeneration, Lebensraub (%), Schaden (%), Katana-Schaden, Pistolen-Schaden, Angriffstempo (%), Krit-Chance (%), Reichweite (%), Rüstung, Geschwindigkeit (%), Glück, Zinsen (%) = *main stats* (always in the stat sheet); extra: Ausweichen (%), Krit-Schaden (%), Elementschaden (%), Dash-Abklingzeit (%, lower is better), Dash-Weite (%), Ult-Ladung (%), Ult-Schaden (%), Ult-Radius (%), Schaden gegen Count 909 (%), Pfand-Anziehung (%), Rückstoß (%).
`fmtStat(key, v) = sign + abs(round(v*10)/10) + unit + ' ' + name` with sign `+` for v>0, `−` (U+2212) for v<0, none for 0, e.g. `+10% Pistolen-Schaden`... (unit is glued to the number: `+5%`; the space comes before the name only). `fmtVal(key, v)` (level-upgrade description) = sign + abs(round(v*10)/10) + (unit ? ' ' + unit : ''), e.g. `+10`, `+5 %`.
`statLines(stats)` -> `<div class="stl">` with one `<div class="up|down">` per stat of the item (`up` green `#28e66e` when the change is good: `v>0`, or `v<0` for `low` stats (Dash-Abklingzeit); else `down` red `#ff4050`), text `fmtStat`.

### g4. HUD (`window.HUD`, L4640-4965): what fills which element
| Function | Element(s) | Format |
|---|---|---|
| `setWeapon(w)` | `#hud-weapon` | `Pistolen` / `Katana` (the label "Waffe", the weapon name in bold white, and `[Q]` grey; **note the hint says [Q] but weapon switching is `F` / mouse wheel; keep the original text**) |
| `setHp(hp,max)` | `#hud-hp-fill` width, `#hud-hp-label` | width `(hp/max*100).toFixed(0) + '%'`; label `Leben ` + `ceil(hp)` + ` / ` + max; fill colour `#c4cad6` on `#26252b` track, 14cqw x 0.9cqw, 0.15cqw black border |
| `setDash(rest, secs, name='Dash')` | `#hud-dash-fill`, `#hud-dash-label` | width `((1-rest)*100).toFixed(0)%`; class `ready` when `rest <= 0` (bar `#e61e30`, else `#8c0c1a`); label `<name> bereit` or `<name> <(rest*secs).toFixed(1)> s`. `name` = ability name of the Space slot: Dash / Fledermausschwarm / Nebelschritt / Crowdsurf. `rest` = remaining cooldown fraction |
| `setUlt(pts,cost)` | `#hud-ult-fill`, `#hud-ult`, `#hud-ult-label` | only while Q is the Druckwelle; width `(pts/cost*100).toFixed(0)%`; `ready` when full (fill `#ff2234` + glow `box-shadow 0 0 1cqw #ff2234`; label colour `#ff5a68`, bold); label `Druckwelle bereit [Q]` / `Druckwelle <pts> / <cost>` |
| `setQ(rest,secs,name)` | same elements | when Q is Subwoofer/Hypnose: width `(1-rest)`, `ready` at 0, label `<name> bereit [Q]` / `<name> <x.x> s` |
| `setXp(level,xp,need,pending)` | `#hud-xp-fill` (`#28e66e`), `#hud-xp-label` | width `(xp/need*100).toFixed(0)%`; label `Level <level>` + (pending ? ` · +<n> Upgrade` + (n>1 ? `s`) : '') |
| `setMarks(n)` | `#hud-marks` | number; row text `Pfandmarken <n>` in `#5aa0ff` |
| `setWave(n,total)` | `#hud-wave` | `Welle <n>` + (total ? ` / <total>` : ` · Endlos`) + ` · <round(tempo BPM)> BPM`; colour `#e61e30` bold |
| `setTimer(s)` | `#hud-timer` | `ceil(s)` as `m:ss` (`Math.floor(t/60) + ':' + pad2(t%60)`), 2.2cqw bold white |
| `setRemaining(n)` | `#hud-timer` | `Noch <n>` (after the timer ran out, until all vampires are dead) |
| boss wave | `#hud-timer` | text `BOSS` (L2576) |
| `setMuted(m)` | `#hud-music` | `Musik aus [M]` / `Musik an [M]` (`#8a8890`, 1.2cqw) |
| `showBoss(on)` / `setBossHp` | `#boss-bar` (top centre, 34cqw), `#boss-fill`, `#boss-num` | `COUNT 909` in `#7fd8ff` 1.6cqw bold, letter-spacing 0.2cqw, then `<ceil(hp)> / <max>` in `#c9c6cd` 1.2cqw; fill width `(hp/max*100).toFixed(1)%` with `linear-gradient(90deg,#3c8cff,#7fd8ff)`, track `#26252b` 1.2cqw high |
| `banner(text)` | `#banner` | sets text, removes/re-adds class `show` (restarts the CSS animation `bannerIn 2.2s ease-out forwards`: 0% opacity 0 scale 1.3; 12% opacity 1 scale 1; 75% opacity 1; 100% opacity 0); 4cqw bold white with red glow `text-shadow: 0 0 1cqw #e61e30, 0 0 0.3cqw #000`, at `top:34%`. Texts: `Welle <n>`, `Welle <n> · COUNT 909`, `Welle <n> geschafft`, `ENDLOS-MODUS`, `COUNT 909 IST VERSTEINERT`, `COUNT 909 FLIEHT IN SEINEN SARG`, (`PHASE 2` dead) |
| `#hud-help` | bottom centre | text (DOM L208): `WASD laufen · Maus zielen · Linksklick angreifen · Rechtsklick Welle · Q Fähigkeit · Leertaste Bewegung · F / Mausrad Waffe · Esc Pause`; `setTimeout 12000` (L2066) adds class `hidden` (opacity 0, `transition: opacity 1s`) after the run starts; touch devices get another text |
| `#gear` | top right button 3.6cqw square | opens/closes pause; hover/focus border `#e61e30` |
| `#hud-left` | top 1.4cqw, left 2.2cqw | column gap 0.45cqw: HP bar, HP label, weapon row, dash bar, dash label, ult bar, ult label, xp bar, xp label |
| `#hud-right` | top 1.4cqw, right 6.4cqw, right-aligned | wave, timer, marks, music |
| HUD text style | all HUD elements | `.hud { font-size:1.5cqw; text-shadow: 0 0 0.3cqw #000 twice; pointer-events:none }`, `.lbl { color:#c9c6cd; font-size:1.3cqw }`, `.k { color:#8a8890 }` |
| `hideOverlays()` | hides `ov-inter, ov-over, ov-pause, ov-win, ov-shop, ov-level` (not chest, not start, not testshop) | |

### g5. Screens and when they appear (state machine -> DOM)
| Screen | Shown by | Content / format | Buttons / keys |
|---|---|---|---|
| **Start** `#start` (`.ov`, visible at load) | page load; `abortRun` re-shows | `h1 AFTER HOUR` (4cqw white); difficulty row of 5 `.btn.ghost.diff` (`data-diff` leicht/normal/mittel/schwer/orig; label + `<small>` e.g. `Leicht · 130 BPM`, `Normal · 140 BPM`, `Mittel · 150 BPM`, `Schwer · 160 BPM`, `Original Tempo`); the selected one has class `on` (red fill); row "Eigene Songs wählen" + status span; row `Weiterspielen` (hidden unless a save exists; text `Weiterspielen (nach Welle <n>)`) and `Neuer Run` (`.btn`, red border) | click: sets `SETTINGS.diff`, `go('new' or 'continue')`: hides start, starts audio, starts run |
| **Banner** | see g4 | | |
| **Intermission panel** `#ov-inter` (`.panel`, centred over the walkable map) | `showIntermission` | `h2 Welle <n> geschafft` (2.2cqw white); `p`: `(fresh ? (healed>0 ? 'Regeneration: +<n> Leben. ' : 'Keine Regeneration. ') : '') + 'E öffnet den Shop, Leertaste startet die nächste Welle.'` (1.3cqw `#c9c6cd`) | `Shop [E]` (`.btn.ghost`), `Nächste Welle [Leertaste]` (`.btn`); Space = next wave, E = shop |
| **Level-up** `#ov-level` | `showLevelUp` (one per pending level) | `h1 LEVEL <level - pending + 1>` (3.4cqw `#28e66e`); sub `Wähle ein Upgrade` / `Noch <n> Upgrades zu wählen` (`.k`, 1.6cqw); 4 cards in `grid 4 cols, 84cqw wide, gap 1.4cqw`; `#level-msg` (`#ffd628`, `Zu wenig Pfandmarken`); button `Neu würfeln · <n> Pfand` or `Neu würfeln · gratis` (cost `2 + rerolls*2`) | card click picks; Esc disabled |
| Level card (`button.card.lvcard`) | | border colour = rarity colour (0.3cqw); `img.icon` 6.4cqw; `.cname` upgrade name (1.6cqw bold white); `.crar` rarity name uppercase (1.1cqw, rarity colour, letter-spacing 0.1cqw); `.cdesc` = `fmtVal` e.g. `+10`; hover/focus: background `#24232a`, `translateY(-0.3cqw)` | |
| **Chest** `#ov-chest` | `showChest` after walking into the chest | `h1 TRUHE`; `.k` `Nimm eine neue Fähigkeit oder behalte deine`; 2 cards (`grid 2 x 26cqw`, border `#ffd628`) each: icon 6.4cqw, name, `.crar` text `Q · ersetzt <current name>` or `Leertaste · ersetzt <current>` (default colour), `.cdesc` = ability description + (cd ? ` (<cd/1000> s)`) | `Behalten` (`.btn.ghost`) = keep |
| **Shop** `#ov-shop` | `showShop` (E in intermission / button) | `h1 BAR` (3cqw `#ff5a68`); `#shop-top` `Pfandmarken: <b>n</b>` (blue bold); 4 cards (`.card`, same grid as level cards); `#shop-msg` (`#ffd628`: `Zu wenig Pfandmarken` / `<item> gekauft`); row `Neu würfeln · <cost or gratis>`, `Zurück [E]`, `Nächste Welle`; `p.k Deine Items`; `#shop-owned` row of 3cqw icons with `×n` when >1 (or `Noch keine Items`); tooltip = `title` attribute `name: desc\n<stat lines>` | |
| Shop card | | border = rarity colour; icon, `.cname` item name, `.crar` rarity, `.cdesc` description, stat lines (`.stl`), `.cown` `Einmaliger Effekt` (1.1cqw `#8a8890`), button `.btn.cbuy` `Kaufen · <price>` / `Kaufen · gratis` / `Gekauft` (class `sold` on the card = opacity 0.4) | click buys |
| **Pause / Settings** `#ov-pause` | `showPause(true)` (Esc, gear, touch `II`) | see g6 | |
| **Game over** `#ov-over` | `showGameOver` (hp 0) | `h1 Du bist zu Staub zerfallen`; `p Erreicht: Welle <b>n</b> · Bestleistung: Welle <b>best</b> geschafft` (b blue `#5aa0ff`); `Neuer Run`. Behind it: dance party | |
| **Win** `#ov-win` | `showWin(marks)` after the wave-40 boss | `h1 Run geschafft`; `p Alle 40 Wellen überlebt · Pfandmarken: <b>n</b>`; buttons `Endlos weiter` (`.btn`), `Neuer Run` (`.btn.ghost`) | |
| **Test shop** `#ov-testshop` | button `Test-Shop` (test mode only) | see g7 | |
| Error box | `showGameError` | `#err-box` bottom-left, `rgba(80,0,10,0.92)` background, `1.1cqw monospace`, `Fehler: <first 2 lines of stack>`; not needed in Unity (use Debug.LogError) | |
Common `.ov`: `display:flex; flex-direction:column; align-items:center; justify-content:center; gap:1.1cqw; background:rgba(13,13,16,0.82); text-align:center`; `.ov h1 4cqw white`, `.ov p 1.6cqw #c9c6cd`, `.ov b #5aa0ff`. `.btn`: padding `0.7cqw 1.8cqw`, border `0.2cqw solid #e61e30`, bg `#17161b`, white, 1.5cqw, hover/focus bg `#e61e30`; `.btn.ghost` border `#3a3940`.
Button click sound `ui` plays for clicks inside `#start, #ov-pause, #ov-over, #ov-win, #ov-inter` (L2054-2056), **not** for shop, level-up, chest or test-shop buttons (those play `buy`/`reroll`/`nomoney` from the game logic).
Pause: the intermission panel hides while shop/level/chest are open and returns after (`hideShop`, `hideLevelUp`).

### g6. Pause screen (`#ov-pause`) layout
`.ov` column centred: `h1 Einstellungen`; `.vol` grid (`9cqw 26cqw 7cqw` columns): `Musik` slider 0-100 step 5 (default 100) + `<n> %`, `Effekte` slider 0-100 step 5 (default 35) + `<n> %`; music row (`Songs wählen` = own music, `Nächster Song`, `Eigene Musik aus`; **own-songs feature is out of scope for Unity**, keep the button hidden or map to "own songs" milestone 9) and info row (BPM input, `÷2`, `×2`, `Tap`) and `#music-map` (400x12 canvas strip with colours normal `#5a5a64`, Breakdown `#3c8cff`, Build-up `#ffd628`, Drop `#e61e30`, white play cursor, **test mode only**, redrawn every 200 ms); checkboxes `Bildschirm wackeln` (setting `shake`) and `Lichter wechseln` (setting `lights`); `Testmodus` button (text `Testmodus aus` when active) which opens a password row (`Passwort` field, `OK`, error `Falsches Passwort`, password `1234`); in test mode additionally `Zu Welle springen` + number input (1-999, default 10) + `Springen` + `Test-Shop`; action row `Weiter [Esc]` (`.btn`) and `Run abbrechen` (`.btn.ghost`, hidden when state `ready`); abort confirm row: `Wirklich abbrechen? Der Run ist dann verloren.` + `Ja, abbrechen` (`.btn`) + `Nein` (`.btn.ghost`) replacing the action row; `Frau Muschel` (bottom right corner `#muschel`; click opens a password field (placeholder `Passwort`, `OK`, wrong -> `Falsch`, password `ich bin ein loser` case-insensitive trimmed); when active the button reads `Frau Muschel aus` with purple fill `#b05cff` and acts as auto-aim).
Left panel `#pause-items` (absolute left 2cqw top 2cqw, 22cqw wide, border `0.15cqw #3a3940`, bg `rgba(23,22,27,0.9)`, padding 1cqw): `h2 Deine Items` + 5-column grid of square tiles (`#pause-list li`, aspect 1, border 0.2cqw in rarity colour, bg `#0d0d10`, icon 80 %, `×n` counter bottom-right 1cqw). Level-upgrades are **summed per upgrade id** and shown first as **dashed** tiles with the colour of the highest tier and tooltip `Level-Upgrade` in `#28e66e`, value `fmtVal(sum)`; then owned items sorted by rarity descending. Tooltip (`.tip`, shown on hover/focus, 22cqw wide, at `left:110%; top:0`, border in rarity colour): `.tn` name (+` ×n`), `.tr` rarity name uppercase 1cqw in rarity colour, `.td` description 1.2cqw, stat lines. Empty: `Noch keine Upgrades`.
Right panel `#pause-stats` (right 2cqw top 2cqw, 20cqw, scrollable): `h2 Werte` + list `li` (flex, name left, value right, 1.25cqw, divider `0.1cqw #26252b`, `cursor:help`, `title` = tooltip text). Value texts (`actual`): Max. Leben `<maxHp>`; Regeneration `<round> / Welle`; Lebensraub `<round(x*100)> %`; Schaden `<round(dmgMul*100)> %`; Katana-Schaden `<4+bonus>`; Pistolen-Schaden `<2+bonus>`; Angriffstempo `<x,y> Schüsse/s` (pistol) or `<x,y> Hiebe/s` (katana; decimal comma, 1 decimal); Krit-Chance `<n> %`; Reichweite `<px>`; Rüstung `<x,y>`; Geschwindigkeit `<n> %`; Glück `<x,y>`; Zinsen `<n> %`. Row colour: value green (`li.up .sv`) when the raw bonus is good, red (`.down`) when bad, white if 0 (`maxHp` never coloured). Section `Sonstiges` (grey small caps) lists non-main stats that are non-zero as `<+n><unit>`. Tooltips (German): Max. Leben `Maximales Leben`; Regeneration `Nach jeder Welle heilst du <n> Leben` / `Keine Heilung nach den Wellen`; Lebensraub `Chance pro Treffer, 1 Leben zu heilen (max. 10 pro Sekunde)`; Schaden `Erhöht jeden Schaden`; Katana-Schaden `Zusätzlicher Schaden pro Katana-Hieb`; Pistolen-Schaden `Zusätzlicher Schaden pro Kugel`; Angriffstempo `Angriffe pro Sekunde mit der Waffe, die du gerade trägst (Q wechselt)`; Krit-Chance `Chance auf doppelten Schaden`; Reichweite `Reichweite der Waffe, die du gerade trägst (Q wechselt)`; Rüstung `Du nimmst <n> % weniger/mehr Schaden`; Geschwindigkeit `Wie schnell du läufst`; Glück `Mehr Pfand-Drops und seltenere Items und Upgrades`; Zinsen `Am Wellenende bekommst du so viel Prozent deiner Pfandmarken dazu`.

### g7. Test shop (`#ov-testshop`, only in test mode)
Header `h1 Test-Shop` (2.6cqw `#ff5a68`), sub `Alles gratis · Level-Upgrades: Seltenheit anklicken zum Hinzufügen, − entfernt eins · Items: Klick kauft oder entfernt` (1.2cqw `#8a8890`); scroll area 92cqw wide, max-height 42cqw: `h2 Level-Upgrades` + grid of 5 columns of `.ucard` (dashed border, opacity 0.65; with picks: class `on`: opacity 1, border `#28e66e`, bg `#1d2620`; head = icon 2.6cqw + name; row of buttons `−` and 5 `+<value>` buttons coloured by rarity); `h2 Pfand-Items` + grid of 7 columns of `.tcard` (button; opacity 0.55, hover 0.9; owned class `on`: opacity 1, bg `#26222e`, inset white ring, `Gekauft` label green uppercase 0.9cqw); buttons `Alle entfernen` (`.btn.ghost`) and `Zurück` (`.btn`). Test mode also: all rarities 20 % each, 10x damage, prices 0, rerolls free.

### g8. Persistence / settings the UI touches
`localStorage clubSettings`: `{music:true, shake:true, sfx:true, sfxVol:35, musicVol:100, lights:true, test:false, diff:'normal', autoaim:false}`; `clubRunSave` (continue); `clubBestWave`. Difficulty -> BPM `leicht 130, normal 140, mittel 150, schwer 160, orig`.

### g9. Touch controls (NOT needed on desktop; list only)
`#touch` is `display:none` unless `body.touch` (first `touchstart`). Zones `#tz-move` (left 42 %) and `#tz-aim` (right 42 %, height 72 %); floating sticks (`.stick` 13cqw circle border `0.3cqw rgba(255,255,255,0.35)`, knob 5.5cqw red `rgba(230,30,48,0.75)` / white `rgba(255,255,255,0.6)` for aim); buttons `.tbtn` 8cqw round: `#tb-dash` `Move`, `#tb-ult` `Q`, `#tb-swap` `Waffe`, `#tb-skill` `Welle`, small `#tb-pause` `II`; portrait hint `Tipp: Handy quer halten`; touch help text `Linker Daumen laufen · rechter Daumen zielen und schießen · Knöpfe: Q-Fähigkeit, Bewegung, Waffe, Welle`; requests fullscreen + landscape lock.

### g10. Keyboard (for hint texts and behaviours)
`W A S D` move, mouse aim, left click attack, right click wave shot, `Q` ability (Druckwelle / Subwoofer / Hypnose), `Space` movement ability (Dash / ...), `F` or mouse wheel weapon switch, `M` music on/off, `Esc` pause (closes shop; disabled in level-up and chest), `E` shop (in intermission; closes shop when open), `Space` in intermission = next wave. Enter submits the password rows.

---

## h. Audio

Two independent Web-Audio contexts: **`ClubAudio`** (music, L1175-1622) and **`SFX`** (L1625-1786). All sound is synthesised in code (no sample files); the plan is to render it offline with Philipp's unchanged code (see theme plan) so Unity only plays OGGs. The synthesis code of the four tracks is L360-1172, of the SFX L1642-1770.

### h1. ClubAudio graph and levels
```
synth tracks -> synthBus (gain 1) ----\
own-song <audio> -> songBus (gain 1.4) --> master (GainNode) -> clubLp (BiquadFilter lowpass, 4800 Hz, Q 0.6) -> DynamicsCompressor (defaults) -> destination
```
- `master.gain = level()` = `muted ? 0 : (ducked ? 0.12 : 0.45) * musicVol`; changes via `setTargetAtTime(level(), now, tc)` with tc **0.2 s** for duck, **0.05 s** for mute and volume (L1182, L1600-1618).
- `musicVol` = `SETTINGS.musicVol / 100` (default **100 %**, slider step 5). `muted` = `!SETTINGS.music` (key `M` toggles; also slider > 0 un-mutes).
- `duck(true)` in intermission (`enterIntermission`), `duck(false)` in `startWave`, `newRun`, `abortRun`. So music level: wave 0.45, intermission 0.12 (x musicVol). Shop/level/chest happen inside intermission -> also ducked. Pause menu does **not** duck (music keeps playing at the wave level; the beat clock continues, `beatPosition` keeps running while paused).
- Compressor: default `DynamicsCompressorNode` values (threshold -24 dB, knee 30, ratio 12, attack 3 ms, release 250 ms).
- Scheduling: `setInterval(schedule, 25 ms)`, look-ahead 0.12 s, step = 16th note (`STEP = 60/BPM/4`). `startTime = ctx.currentTime + 0.1`.

### h2. Track selection and tempo
| BPM | Track (factory) | Key / character | L |
|---|---|---|---|
| 130 | `HardHouseTrack` | F, funky hard house, swing, donk, horns | L830 |
| 140 | `TranceTrack` | A minor, bounce bass, supersaw stabs, lead | L927 |
| 150 | `AcidTrack` (fallback for any other BPM) | Es minor, 303 acid | L364 |
| 160 | `HardTechnoTrack` | Schranz, rumble, distorted kick | L1014 |
`makeTrack()` L1194: `{130: HardHouse, 140: Trance, 160: HardTechno}[BPM] || AcidTrack`.
Difficulty -> BPM (start screen): leicht 130, normal 140, mittel 150, schwer 160 (L2036), **orig** = "Original Tempo": `pickOrigBpm()` (random of `TRACK_BPMS=[130,140,150,160]`, never the same twice in a row), and **after one full arrangement** (`step >= track.total*16`) the next random track starts (new `startTime`, `step=0`, old track disposed after 1.5 s). In fixed-tempo modes the same track loops (`n % 16`, `partAt` wraps `bar % total`).
`setTempo(bpm)` disposes the track and creates a new one; `Continue` restores `save.bpm`.
Game tempo factor (vampire speed and throw rate only): `targetTempo()`: `b = tempo()`, fold into 100..200 by x2 or /2, `clamp(1 + (b-140)/100, 0.7, 1.5)`; with Original Tempo `tempo += (target - tempo) * min(1, dt/1500)` per frame; HUD shows `round(ClubAudio.tempo())` BPM in the wave label and refreshes it when the rounded value changes.

### h3. Arrangement (identical structure for every track: `CLUB_PARTS` L817, Acid `PARTS` L368)
| # | kind | name | bars | what happens |
|---|---|---|---|---|
| 1 | normal | Groove | 16 | full groove |
| 2 | breakdown | Bridge | 8 | no kick, pad, sparse (kick missing) |
| 3 | buildup | Build-up | 8 | riser noise, kick 1/2 -> 1/32 notes, snare roll, last bar: silence after beat 3 |
| 4 | drop | Drop | 16 | crash on the first step, hardest groove |
| 5 | normal | Bridge (alt) | 8 | |
| 6 | buildup | Build-up | 4 | |
| 7 | drop | Drop (alt) | 8 | |
Total **68 bars = 272 beats**, loop duration: 130 BPM 125.5 s, 140 BPM 116.6 s, 150 BPM 108.8 s, 160 BPM 102.0 s. A bar = 4 beats = 16 steps.
`section(beats)` (TrackArrangement L802): `bar = floor(beats/4)`; returns `{kind, name, prog, dropId, buId, silent}`: `prog` (buildup only) = `(inBar + (beats/4 - bar)) / bars` clamped 0..1; `dropId` = start bar of the drop **only during the first beat of the drop** (else -1) -> `dropHit` fires when this id differs from `lastDropId`; `buId` = start bar of the build-up; `silent` = last beat of the last build-up bar.

### h4. Beat clock and callbacks to the scene
There are **no callbacks**: `ClubScene.updateFrame` polls every frame (L3908-3945): `pos = ClubAudio.beatPosition(now)` (own song: `(songTime - phase)*beatBpm/60`; synth: `(ctx.currentTime - startTime)*BPM/60`; before audio runs: `scene time ms/1000*BPM/60`), `beat = floor(pos)`, `sec = Music.section()`. New `dropId` -> `dropHit`; new beat -> `onBeat(beat)`; sub-beat switches in build-ups. `frac` of the beat drives beam strength, DJ bobbing, bar glow. The same `pos` drives the dance party. Music and visuals therefore stay phase-locked to the audio clock (not to the frame clock). Unity: `MusicClock` (Audio namespace) provides `BeatPosition`, `BeatFraction`, `CurrentSection` and raises `BeatTick`/`DropTick`.
Own music (Songs wählen, drag & drop, BPM detection, section analysis `analyzeSections`, tap tempo) is L1230-1565 and the music row in the pause menu; section kinds are detected from the audio and drive the same light logic. Out of scope until "own songs" (milestone 9).

### h5. SFX engine (`window.SFX`, L1625-1786)
- Own `AudioContext`; `master.gain = BASE(0.4) * volume`, `volume = sfxVol/100` (default 35 % -> 0.14); `master -> DynamicsCompressor (defaults) -> destination`. `setEnabled(false)` when sfxVol == 0. Volume slider test sound: `hit`.
- `init()` on first user click (start screen `go()`), resumes if suspended.
- Rate limit per id (`MIN_GAP`, ms): `hit 40, crit 40, bosshit 60, dust 50, pfand 35, shatter 60, throw 80, pistol 30` (others unlimited).
- Variants (`VAR`, L1708-1740): ids with variants and the chosen one (`CHOICE`, L1630): `pistol: 'R'` (A, B unused), `katana: 'B'` (A unused), `waveshot: 'W'` (A, B unused), `dash: 'B'` (A unused), `ultready: 'A'` (B unused), `ult: 'B'` (A unused), `shatter: 'B'` (A unused). Everything else is single (`FX`, L1742-1769).
- Noise: 1 s white-noise buffer looped with a random start offset (`Math.random()*0.5`); `shatter`, `petrify` use `Math.random()` for random grain pitches/times (so every playback differs; render several takes).
- Played via `sfx(id)` (L2195) = `SFX.play(id)`.

### h6. Every SFX, its definition line and every place it is triggered
| id | variant played | definition | Trigger (scene method, line) |
|---|---|---|---|
| `pistol` | R (8-bit zap: 1400->180 Hz square + hi-pass noise) | L1710 | `firePistol` L3731 (every shot/volley, cooldown 278 ms, min gap 30 ms); `fireLaser` L3292 |
| `katana` | B | L1716 | `swingKatana` L3790 (non-whirl) |
| `whirl` | - | L1743 | `swingKatana` L3790 (every 4th swing with Drehteller) |
| `waveshot` | W (long "vwoom") | L1719 | `fireWaveShot` L3820 (right click); `abSubwoofer` L4101 |
| `dash` | B | L1725 | `tryDash` L3842; `abBats` L4128; `abMist` L4153; `abSurf` L4162 |
| `ultready` | A | L1728 | `addUlt` L3870 (ult just became full); `abHypnose` L4115 |
| `ult` | B | L1733 | `fireUlt` L3876 |
| `shatter` | B | L1737 | `throwBottle` landing L3206 |
| `hit` | - | L1744 | `damageEnemy` L3370 (non-crit, not burn ticks) |
| `crit` | - | L1745 | `damageEnemy` L3370 (crit), `damageBoss` L4317 (crit) |
| `bosshit` | - | L1746 | `damageBoss` L4317 |
| `dust` | - | L1747 | `turnToDust` L3411 (every vampire death, also silent clean-up) |
| `hurt` | - | L1748 | `hurtPlayer` L3328 (unless the hit triggers Zweites Leben) |
| `switch` | - | L1749 | `switchWeapon` L3690 (not when silent) |
| `pfand` | - | L1750 | `updateMarks` L3481 (pickup); `endWave` L2603 (auto-collect) |
| `buy` | - | L1751 | `buy` L3009; `pickLevel` L2970; `openChest` L4195; test shop toggles L2893/L2900 |
| `reroll` | - | L1752 | `rerollLevel` L2959; `reroll` L3022 |
| `nomoney` | - | L1753 | `rerollLevel` L2958; `buy` L3008; `reroll` L3021 |
| `throw` | - | L1754 | `throwBottle` start L3192 |
| `wavestart` | - | L1755 | `startWave` L2566 |
| `waveclear` | - | L1756 | `endWave` L2632; `continueEndless` L4238 |
| `coffin` | - | L1757 | `bossLeavesCoffin` L4248 |
| `disc` | - | L1758 | `bossDiscs` L4411 |
| `bass` | - | L1759 | `bossBass` L4451 |
| `scratch` | - (function `scratch`) | L1650 | `bossScratch` L4521 (when the dash starts) |
| `crowd` | - | L1761 | `bossCrowd` L4536 |
| `phase2` | - | L1762 | `bossPhase2` L4352 – **never called** (dead) |
| `flee` | - | L1763 | `defeatBoss` runToCoffin L4607 |
| `petrify` | - | L1764 | `defeatBoss` wave 40 L4595 |
| `second` | - | L1765 | `gainXp` L2920 (each level-up!), `hurtPlayer` L3338 (Unkaputtbar), L3349 (Zweites Leben) |
| `gameover` | - | L1766 | `gameOver` L2699 |
| `win` | - | L1767 | `endWave` wave 40 L2629 |
| `ui` | - | L1768 | DOM button click handler L2054 (start, pause, game-over, win and intermission buttons) |
| `levelup` | **undefined -> silent** | - | `pickChest` L4213 (original bug: no sound) |
`pfand`, `hit`, `dust` etc. can overlap freely (new nodes per call); `MIN_GAP` only drops too-close repeats.
Sounds with **no sfx call** in the original (silent): enemy pistol bullet hits wall, bullet hits enemy (only damage sound), boss fight start, boss death big hit besides `flee/petrify`, level-up pick (`buy` plays), shop open/close, game-over button, toxic puddle spawn, exit flash/spawn, Subwoofer pulses 2 and 3, hypnose end, mark spawn, chest spawn, boss hit invulnerable, music drop (the drop is the music itself).

---

## i. Mapping: original visual/sound trigger -> Unity event (`ArenaEvents`)

Status: **OK** = an existing event carries everything needed; **partial** = event exists but misses a parameter (given in the note); **MISSING** = no event, a presentation-only event/state accessor must be added to Core (via `docs/archive/CORE_REQUESTS.md`).
Events available today (`Assets/_Project/Scripts/Core/ArenaEvents.cs`): `PhaseChanged(old,new)`, `WaveStarted(n)`, `WaveCleared(n)`, `DamageDealt(victim, DamageInfo{Amount,IsCrit,Source,Direction,Knockback}, applied)`, `EntityKilled(victim, hit)`, `EntitySpawned(e)`, `EntityRemoved(e)`, `LevelUp(lvl)`, `CurrencyChanged(delta,total)`, `ItemBought(id)`, `CueRaised(Cue, simPos)`, `ShakeRequested(intensity, seconds)`, `Message(key)`, `BossPhaseChanged(n)` (fight index+1, 0 = hide bar), `BlastStarted(centre, radius, seconds, big, kind)`, `AttackFx(id, a, b)`, `PartnerOrderGiven`, `BeatTick`, `DropTick`. Audio side: `MusicClock.CurrentSection` (kind, progress, silent, dropId), `BeatPosition`, `BeatFraction`.

### i1. Entity visuals (EntitySpawned / EntityRemoved, `VisualKey`)
VisualKeys in code today: `player`, `partner`, `vampire.<typeId>` (`raver`, `raver_glow`, `raver_tank`, `raver_thrower`), `boss`, `boss_disc`, `boss_bass_ring`, `bullet`, `waveshot`, `bullet.partner`, `bottle`, `mark`, `toxic`, `chest`, `shard`. Entities also expose `VisualColor`, `VisualScale`, `VisualHeight`, `Facing`, `Position`, `Velocity`.
| Key | Original visual | Section | Status / note |
|---|---|---|---|
| `player` | sprite by weapon, shadow, ring | e1 | OK; weapon (pistol/katana) and king-ring colour must be read from `PlayerBody`/`IPlayerInfo` (`UsingKatana`, `KingRed`) each frame (polling is allowed, only events are not required) |
| `vampire.*` | sprite, shadow, eyes (blackout), spawn fade 300 ms, flip toward player | e4, d5 | OK; flip direction from `Facing`/velocity |
| `boss` | DJ sprite on the stage (sim has no body outside fights?) / fight sprite | e7 | partial: DJ image is presentation-only (always drawn); fight sprite follows entity `boss`; visibility of the DJ depends on `BossDirector.Decor` (Dj/Coffin/Leaving/Fight/Stone) which is a public property but has **no event** (MISSING `BossDecorChanged`) |
| `boss_disc` | `disc` sprite spinning 900 deg/s, depth 14000 | e7 | OK |
| `boss_bass_ring` | two ellipse strokes (blue + white), 1500 ms, radius 420 | e7 | OK (radius/time from entity state, else from config) |
| `bullet` | `bullet` 4x2 sprite rotated by velocity, depth 14000 | e2 | OK; disco bullets tinted 0xfff3a0 -> needs `VisualColor`; ricochet wall spark needs MISSING event (see i3) |
| `waveshot` | `waveshot` crescent, ADD | e2 | OK |
| `bottle` | black-box bottle arcing 950 ms, rotating 720 deg | e6 | OK (flight param from `AttackFx "bottle_marker"` b.x) |
| `mark` | 7x7 coin, hop 160 ms, magnet | e6 | OK; fly-to-player and fade-out at wave end: MISSING (no removal reason) |
| `toxic` | green puddle, scale-in 250 ms, 4.5 s life, fade 400 ms | e6 | OK |
| `chest` | gold tinted crate + pulsing glow, "TRUHE" text | e6 | OK (+ text MISSING, see i3) |
| `shard` | `bbroken_N` decor image | e2 | OK |
| `partner`, `bullet.partner` | not in the original | - | new |

### i2. Events -> visuals / sounds
| Original trigger (line) | Unity event | Status and note |
|---|---|---|
| Vampire/boss damage number white `-n`, crit yellow `!n`, position `(x, y-20)` / boss `(x±10, y-28)` (L3369, L4319) | `DamageDealt(victim, hit.IsCrit, applied)` |OK - victim position from entity; boss jitter in presentation |
| Hit sfx `hit`/`crit`/`bosshit` (L3370, L4317) | `DamageDealt` (victim type, IsCrit) or `CueRaised(EnemyHit/KatanaHit)` |OK - `Cue.KatanaHit` is raised for crits (not katana-specific); burn ticks raise no cue (matches original: silent) |
| Enemy hit flash tint 0xff5a68 80 ms / boss 70 ms | `DamageDealt` |OK |
| Knockback slide | entity position |OK |
| Player damage number `-n` red (L3327) | `DamageDealt(player,...)` | partial: verify `HeroBody.Hurt` raises it; else add |
| Player hurt blink + tint + shake 120/0.006 + sfx `hurt` (L3328-3331) | `CueRaised(PlayerHurt)` + `ShakeRequested(0.006,0.12)` |OK |
| Dodge / block / unbreakable / second life / ult ready / poppers float texts (L3313-3348, L3870, L3257) | `Message("float.dodge" ...)` | partial: key only, **no position/colour**; presentation can anchor at the player and take colours from section e9 by key |
| Second life: blast R 90 + sfx `second` | `BlastStarted(.., "blast"?)` + Message | partial: sfx `second` has no cue (MISSING) |
| Level up: float text + sfx `second` (L2919-2920) | `LevelUp(lvl)` |OK |
| Kill: dust animation (L3410) + sfx `dust` | `EntityKilled(victim, hit)` (+ `CueRaised(EnemyDeath)`) |OK - also fires for clean-up kills; original dusts those too |
| Boss death sfx | `CueRaised(BossDeath)` |OK - original plays `flee` (fights 1-3) or `petrify` (fight 4) via `BossFlee` cue / message; map by fight index |
| Mark drop (hop) | `EntitySpawned(mark)` |OK |
| Mark pickup sfx `pfand` + HUD | `CueRaised(PickupCoin)`, `CurrencyChanged` |OK |
| Marks auto-collect tween / loss fade at wave end (L2602-2615) | `EntityRemoved(mark)` | **MISSING** reason (collected vs lost) and the "+N Pfand" / "−N Pfand verschwunden" texts |
| Interest `+N Zinsen`, regen `+N Leben`, Afterhour-Ticket text (L2591, L2620, L2652) | `CurrencyChanged`, `CueRaised(PickupHeal)` | **MISSING** float text event with text/amount/colour/position |
| Shop buy/reroll/no-money sfx | `CueRaised(ShopBuy / ShopReroll / Error)` |OK - `ItemBought(id)` for visuals |
| Level pick sfx `buy`, level reroll | `CueRaised(ShopBuy/ShopReroll/Error)` |OK |
| Chest open sfx `buy`, then cards | `CueRaised(ChestOpen)`, `PhaseChanged(Chest)` |OK - chest pick sfx `levelup` is silent in the original (no cue needed) |
| Wave start: banner `Welle n`, sfx `wavestart`, clear intermission lights | `WaveStarted(n)`, `PhaseChanged`, `CueRaised(WaveStart)` |OK - boss wave banner `Welle n · COUNT 909`: `IWaveInfo.IsBossWave` |
| Wave end: sfx `waveclear`, banner `Welle n geschafft`, house lights, bar glow, panel | `WaveCleared(n)`, `PhaseChanged(Intermission)`, `CueRaised(WaveClear)` |OK |
| Win: sfx `win`, win screen | `PhaseChanged(Win)` |OK - no cue `Win`; map by phase |
| Game over: sfx `gameover`, player tint 0x777777, dance party | `PhaseChanged(GameOver)`, `CueRaised(PlayerDeath)` |OK - dance party is presentation-only (uses roster vampires); original keeps all alive vampires |
| Pistol shot: sfx `pistol`, muzzle flash circle at `(x±12, y+6)` along aim | `CueRaised(PistolShot, pos)` | partial: muzzle flash position/angle/side **MISSING** (`AttackFx "muzzle"` needed) |
| Pistol bullet hits wall: grey spark (L3763) | `EntityRemoved(bullet)` | **MISSING** reason/position of wall hit |
| Katana swing: red/white arc 160 ms, sfx `katana` / `whirl` | `AttackFx("katana" or "katana_whirl", centre, dir)` + `CueRaised(KatanaSlash)` | partial: radius (`30*katanaRange`) and arc width not in the event (presentation reads stats); back slash = second `"katana"` with `-dir` OK; `whirl` sfx distinct from `katana` only via the fx id |
| Wave shot (right click): sfx `waveshot`, crescent sprite | `EntitySpawned(waveshot)` + `CueRaised(Subwoofer)` (from `PlayerBody.Weapons.cs:117`) | partial: cue name reused; map `Cue.Subwoofer` -> sfx `waveshot` in both uses |
| Weapon switch squash + sfx `switch` (L3689-3690) | - | **MISSING** (`Cue.WeaponSwitch`) |
| Dash: sfx `dash`, red ghost trail every 25 ms for 150 ms | `CueRaised(Dash)` | partial: ghost trail needs dash start/end (**MISSING** `DashEnded` or `PlayerBody.IsDashing` state poll) |
| Darkroom (alpha 0.35 for 1 s), Bats (tint 0x9a6cff, alpha 0.55 for 1.2 s), Mist fade-in, Surf lift/depth, Unkaputtbar blink | `CueRaised(Bats/Mist/Surf)` | **MISSING** timed player visual state (id + duration) for darkroom/unkaputtbar; surf lift can use `VisualHeight` |
| Ult: sfx `ult`, big blast (shake 220/0.012, flash 140 ms red, core circle, 32 sparks) | `CueRaised(Ult)`, `BlastStarted(c, R, 0.42, big=true, "ult")`, `ShakeRequested(0.012,0.22)` |OK - camera flash derived from `big` |
| Ult ready: text + sfx `ultready` | `Message("float.ultReady")` | partial: no cue for the sfx; use the message key |
| Other blasts: Drop the Bass R80/0.3 s, Stagedive R40/0.22, Echo R*0.8/0.42 (small), surf R50/0.25, subwoofer R55/0.26 | `BlastStarted(c, R, dur, false, kind)` |OK - `kind`: `blast`, `ult`, `sub`, `surf` (and `boss_land`, `hypnose`, `fog` used for other fx) |
| Subwoofer: box sprite with 3 pulses, sfx `waveshot` | `CueRaised(Subwoofer, at)` | partial: box entity/pulse visual **MISSING** (`AttackFx "subwoofer_box"`) |
| Hypnose: pink ring 450 ms + sfx `ultready`; vampire wobble 2.5 s | `CueRaised(Hypnose)`, `BlastStarted(.., "hypnose")` | partial: per-vampire dance state **MISSING** (accessor on `VampireBody`) |
| Fog circle (Nebelschritt start point 50 px/1.8 s; Nebelmaschine 55 px/1.6 s) | `BlastStarted(c, R, 1.6-1.8, false, "fog")` |OK |
| Strobe flash 0.25 for 70 ms | `AttackFx("strobe", pos, pos)` |OK |
| Laser line 250 ms | `AttackFx("laser", from, to)` + `CueRaised(PistolShot)` |OK |
| Scherbe pickup spark / burn tick spark (0x7fd8ff) / bottle spark | `EntityRemoved(shard)`; `CueRaised(BottleShatter)` | partial: burn tick spark **MISSING** (no event for burn damage; `DamageInfo.Source` has no burn) |
| Bottle throw: marker ellipse 950 ms, bottle flight, sfx `throw`/`shatter`, 8 sparks | `CueRaised(BottleThrow/BottleShatter)`, `AttackFx("bottle_marker", target, (flight,0))`, `EntitySpawned(bottle)` |OK |
| Exit flash (green sign + spawn glow, 1 s, blinks every 100 ms) | `AttackFx("exit_flash", spawn, sign)` (wave director and crowd call) |OK |
| Elite spawn | `CueRaised(EliteSpawn)` | new |
| Boss intro: shake 250/0.008, "COUNT 909" text, bar shown | `BossPhaseChanged(fight+1)`, `CueRaised(BossIntro)`, `ShakeRequested`, `Message("boss.intro")` |OK - text anchor at boss |
| Boss lands (jump): shake 220/0.01, blastFx R50 0x7fd8ff 300 ms | `ShakeRequested`, `BlastStarted(pos+(0,20), 50, 0.3, false, "boss_land")` |OK - jump arc: entity `VisualHeight`/position tween (or presentation-owned) |
| Boss disc throw sfx `disc` | `CueRaised(BossDisc)` |OK |
| Boss bass: telegraph ellipse 900 ms, rings, sfx `bass`, shake 300/0.012 | `AttackFx("bass_warn", c, c)`, `CueRaised(BossBass)`, `EntitySpawned(boss_bass_ring)`, `ShakeRequested` |OK |
| Boss scratch: warn line 650 ms, sfx `scratch` at dash start | `AttackFx("scratch_line", from, to)`, `CueRaised(BossScratch)` |OK |
| Boss crowd: text + sfx `crowd` + exit flashes | `Message("boss.crowd")`, `CueRaised(BossCrowd)`, `AttackFx("exit_flash")` |OK |
| Boss leaves coffin (alpha fade, flashCoffin, sfx `coffin`) / flees (jump, run, flash, sfx `flee`) / petrify (stone, specks, sfx `petrify`) | `CueRaised(BossCoffin/BossFlee)`, `Message("boss.flees"/"boss.petrified")`, `BossPhaseChanged(0)` | partial: the choreography (DJ visible/hidden, jump to coffin, stone statue) needs **MISSING** `BossDecorChanged(Dj/Leaving/Fight/Fleeing/Coffin/Stone)` or a poll of `BossDirector.Decor` |
| Endless mode banner | `Message("endless")` |OK |
| Banner texts / float texts | `Message(key)` | OK for keys listed in `Localization/strings.csv` |
| Camera beat shake / drop flash+shake / beat lights | `BeatTick`, `DropTick` + `MusicClock.CurrentSection` |OK - `ShakeRequested` is not used for these (presentation-derived) |
| Lights `lights` and `shake` settings | UI preferences |OK - local settings, no event |
| Intermission house lights / bar glow | `PhaseChanged(Intermission)` |OK |
| Pause | `PhaseChanged(Paused)` |OK - tweens/timers of presentation must also pause |
| Blackout (periodic, every 8th beat, 1 beat) | `BeatTick` + section | OK (presentation-derived, **not** the new wave event `blackout`, which is Unity-only: `IWaveInfo.Blackout`) |
| HUD values (HP, dash cd, ult, XP, marks, wave, timer, boss HP) | polling of `IPlayerInfo`, `RunState`, `IWaveInfo`, `BossBody.Hp` |OK - no event needed; `BossPhaseChanged` toggles the bar |
| Pause stats / item lists | `RunState`, `PlayerStats` |OK |

### i3. Original effects with NO matching Unity event today (to request in Core)
1. Pistol muzzle flash (position, angle, hand side).
2. Bullet-hits-wall spark and burn-tick / Scherbe-hit sparks (no "hit spark" event, no burn damage source).
3. Weapon-switch squash + `switch` sound (no cue).
4. Dash end / ghost trail timing (only `Dash` start cue).
5. Timed player visual states: Bats (tint/alpha), Darkroom (alpha), Unkaputtbar blink, Mist fade-in, König-der-Tanzfläche ring colour (poll `KingRed` possible).
6. Free-form floating text (text/amount, colour, position): `+N Pfand`, `−N Pfand verschwunden`, `+N Zinsen`, `+N Leben`, Afterhour-Ticket text, ability name after chest pick, `TRUHE`, `COUNT 909`, positioned `LEVEL UP`.
7. Mark removal reason (collected at wave end / lost) for the fly-to-player and fade-out tweens.
8. Hypnose: per-vampire dancing state.
9. Subwoofer box entity and its three pulses.
10. Boss choreography state changes (`BossDecorChanged`): DJ idle/leaving coffin/jump to floor/flee/coffin/stone.
11. Cues without a Cue enum entry: `second` (second life/unkaputtbar/level-up) sound, `ultready` sound, `switch`, `win`, `gameover` (map from phases), `levelup` (silent in the original).
12. Disco-bullet tint (needs `VisualColor` on `bullet`) and bullet ricochet.
13. Player damage number: confirm `HeroBody.Hurt` raises `DamageDealt`.

### i4. Presentation-derived effects (no event needed, listed so nobody searches for one)
Beam rendering and colour switches (from `BeatTick` + `MusicClock`), DJ bobbing, bar glow pulse, blackout, crosshair, depth sorting, shadows/rings, eyes in blackout, dance party after death, decor scatter/decorate (own RNG), HUD values, dust/pile particles, hit flash, spawn fade, camera shake from beats.

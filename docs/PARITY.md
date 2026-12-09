# PARITY – Original presentation vs Unity

One line per visual, UI and audio item of `reference/After_Hour.html` (Philipp's web game). Details and exact numbers: `docs/ORIGINAL_PRESENTATION.md`
(section letters a-i). `original (line)` = line(s) in `reference/After_Hour.html`. `Unity status`: `todo` -> `wip` -> `done` -> `verified` (pixel/ear check against the web capture).
Areas: render, club, decor, light, player, vampire, boss, fx, pickup, hud, ui-start, ui-shop, ui-level, ui-chest, ui-inter, ui-pause, ui-settings, ui-win, ui-over, ui-test, music, sfx, new.

| id | area | item | original (line) | Unity status | note |
|---|---|---|---|---|---|
| R01 | render | 640x360 render target (RenderTexture, point filter, no MSAA) | L5209-5218 | verified | Phaser FIT scale; letterbox like CENTER_BOTH; parity 16 scenarios |
| R02 | render | Letterbox: largest 16:9 box, bars colour #0d0d10 | L8-10 | verified | parity 16 scenarios |
| R03 | render | Pixel-perfect: roundPixels, NEAREST, PPU 20 | L5213-5214 | verified | sprites snapped to whole game pixels; parity 16 scenarios |
| R04 | render | Depth sorting = Phaser depth (y*1e-4 world height) | L2209-2246 | verified | OriginalDepth.Set helper; parity 16 scenarios |
| R05 | render | Camera shake (hurt, drop, beat, blasts, boss) with intensity*W/H offsets | L3329,3601,3613,3639,4175,4302,4341,4468,4589 | todo | table in spec a; shake setting gates drop+beat |
| R06 | render | Camera flash white 380 ms (drop) | L3600 | todo | full-screen rect alpha 1 -> 0 linear |
| R07 | render | Camera flash red (230,30,48) 140 ms (big blast) | L3640 | todo |  |
| R08 | render | System cursor hidden, crosshair drawn (6x6 white frame + 2x2 red dot, depth 20000) | L10,3941-3948 | todo | also in menus |
| R09 | render | Additive blend (beams, blasts, glows, strobe) | L2213,2220,2233,2234 | verified | parity 16 scenarios |
| R10 | render | Multiplicative tint (hit flash, dust, bats, stone) | L3371 | todo |  |
| R11 | render | Missing-texture box for Scherben (original bug) | L3249 | todo | decision: use bbroken_N |
| R12 | render | Spritesheets/animations: none (static frames only) | L2200 | todo | no anim clips needed |
| R13 | render | Text rendering in-world: monospace bold 10px, black stroke 3 | L3621-3626 | todo | Cascadia Mono |
| R14 | render | Fonts: HUD stack ui-monospace/Cascadia Mono | L8 | verified | parity 16 scenarios |
| R15 | render | Pause freezes tweens and timers of presentation | L2830-2850 | todo |  |
| C01 | club | Base floor image 640x360 at (0,0), depth -10000 | L2209 | verified | contains bar, coffin, speakers, EXIT signs, stage |
| C02 | club | DJ booth image (236,56) depth -5000 | L2211 | verified |  |
| C03 | club | Four pillars (41x120) at (px-4,py-68), depth py+46 | L2240-2243 | verified | PILLARS order 135/108,135/210,472/108,472/210 |
| C04 | club | Sofa (13,150) depth 240 | L2245 | verified |  |
| C05 | club | Armchair (45,114) depth 148 | L2246 | verified | theme plan: armchair +1 tile gameplay alignment |
| C06 | club | Bar counter, stools, bottles behind bar (baked in base) | L2138 | verified | no separate objects |
| C07 | club | Coffin (baked in base, centre 263,60) | L2169 | verified |  |
| C08 | club | Speakers and wall lamp housings (baked in base) | L2154-2164 | verified |  |
| C09 | club | EXIT signs (baked in base) at EXITS[].sign | L2116-2121 | verified |  |
| C10 | club | Light beams Graphics layer depth 9000 ADD | L2213 | verified |  |
| C11 | club | Strobe rectangle depth 19000 ADD | L2220 | todo |  |
| C12 | club | Dark overlay canvas depth 8500 | L2229-2230 | verified | blackout scenario: dark layer + cones match; blackout pinned in both |
| C13 | club | House lights rect 0xfff1dc a0.13 depth 8400 (intermission) | L2232 | verified |  |
| C14 | club | Bar glow rect (525,90) 52x202 0xff2234 ADD depth 8450 (intermission) | L2234,3939 | verified | alpha 0.6+0.4*(1-frac) |
| C15 | club | Exit glow Graphics depth 8600 ADD | L2233 | todo |  |
| C16 | club | Static collider rectangles invisible | L2503-2512 | todo |  |
| C17 | club | Beer crates drawn depth y+h with collision rect | L2476-2488 | verified | sim already owns the collider |
| D01 | decor | Decor atlas 256x106 with 113 frames from DECOR_FRAMES | L2077,2250 | verified | asset tool extracts frames |
| D02 | decor | decorateRun: wall tags 5..8 (count re-rolled each loop test) | L2389-2402 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | tag_0..15, depth -9200, 200 tries |
| D03 | decor | decorateRun: wall stickers 20..32 | L2403-2411 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | sticker_0..39, depth -9199 |
| D04 | decor | decorateRun: pillar posters 1..3 per pillar with overlap/offset rules | L2415-2428 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | poster_0..15, depth py+46+0.1(k+1) |
| D05 | decor | decorateRun: pillar stickers 0..3 per pillar | L2429-2434 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | depth py+46.5 |
| D06 | decor | decorateRun RNG order identical to JS (Between(a,b)) | L2389-2436 | todo | presentation RNG, not arena RNG |
| D07 | decor | scatterDecor: puddles 1..3 (gap 4, depth -9600) | L2477 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | never flipped |
| D08 | decor | scatterDecor: dirt 6..9 (gap 2, depth -9590) | L2478 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence |  |
| D09 | decor | scatterDecor: cans 3..5 | L2479 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence |  |
| D10 | decor | scatterDecor: bottles 2..4 with 10 % -> bbroken | L2457,2480 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence |  |
| D11 | decor | scatterDecor: baggies 0..2, caps 0..2 | L2481-2482 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence |  |
| D12 | decor | scatterDecor: briefs/handbag/totebag each 25 % | L2483 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | gap 10 |
| D13 | decor | scatterDecor: free() rules (bounds, FLOOR_BLOCK, exit distance 34, gap) | L2446-2454 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence |  |
| D14 | decor | scatterDecor: random flipX 50 % | L2463 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence | consumed for puddles too |
| D15 | decor | scatterDecor: beer crates 1..2 left or bottom edge, not on player | L2485-2501 | differs: same asset set/counts, positions differ: decor scatter uses the Unity arena RNG, not the web Math.random sequence |  |
| D16 | decor | scatterDecor: bar mats at 30 %/70 % (574,144),(574,208) depth -9400 | L2494 | todo |  |
| D17 | decor | scatterDecor: bar glasses random spacing depth -9300 | L2495-2500 | todo |  |
| D18 | decor | Decor regenerated at every wave start | L2567 | verified |  |
| D19 | decor | Run decor (tags/posters/stickers) kept until new run | L2247-2248 | verified |  |
| L01 | light | 9 lamps with pair ids and 3 targets each | L2154-2164 | differs: lamp targets/colour per beat differ: random + beat clock (the capture has no music clock) |  |
| L02 | light | Initial lampState random per pair | L2214-2215 | differs: lamp targets/colour per beat differ: random + beat clock (the capture has no music clock) |  |
| L03 | light | drawLights: red/white colour, boost 1.6 for red | L3490-3497 | verified |  |
| L04 | light | Beam strength per section (normal/breakdown/buildup) | L3498-3500 | todo |  |
| L05 | light | Beam trapezoids 3 layers (26/.07, 18/.08, 10/.1) | L3514-3522 | verified |  |
| L06 | light | Floor spot ellipses 3 layers (30/.1, 20/.12, 11/.16) | L3523-3527 | verified |  |
| L07 | light | Lamp bulb circle r3 at (x,11) alpha .9 | L3528 | verified |  |
| L08 | light | Breakdown slow pan (smoothstep, lampFrom, mirrored) | L3501-3512 | differs: lamp targets/colour per beat differ: random + beat clock (the capture has no music clock) |  |
| L09 | light | switchLights: toggle colour, new targets != old, pair order | L3572-3584 | differs: lamp targets/colour per beat differ: random + beat clock (the capture has no music clock) |  |
| L10 | light | Lights only drawn in wave/ready/gameover dance party | L3932 | differs: lamp targets/colour per beat differ: random + beat clock (the capture has no music clock) | none in intermission/pause |
| L11 | light | onBeat: switch every beat (breakdown: every 4th with 3-beat pan) | L3606-3610 | differs: lamp targets/colour per beat differ: random + beat clock (the capture has no music clock) |  |
| L12 | light | Build-up extra switches at 2x/4x | L3909-3918 | todo |  |
| L13 | light | Drop: flash + shake + all lamps red 2 beats | L3599-3604 | todo |  |
| L14 | light | Blackout every 8th beat (beat%8==7) in normal/drop, 1 beat | L3615-3618 | verified | blackout scenario: dark layer + cones match; blackout pinned in both |
| L15 | light | renderDark canvas: 95 % black minus lit cones (destination-out) | L3532-3561 | verified | blackout scenario: dark layer + cones match; blackout pinned in both |
| L16 | light | Vampire glowing eyes (halo + core) only in blackout | L3112-3122,3563-3570 | verified | blackout scenario: dark layer + cones match; blackout pinned in both |
| L17 | light | Strobe flash item (0.25, 70 ms) | L3269,3586 | todo |  |
| L18 | light | B/W strobe (dead code: false &&) | L3924 | todo | do not implement |
| L19 | light | Exit flash: sign rect + spawn ellipse, 1 s, 100 ms blink | L3076-3090 | todo | verify visibility in harness (clear order) |
| L20 | light | House lights + bar glow in intermission | L2560,2642 | verified |  |
| L21 | light | Setting: Lichter wechseln | L3573,5170 | todo |  |
| L22 | light | Setting: Bildschirm wackeln | L3601,3612,5168 | todo |  |
| L23 | light | DJ bobbing on the beat (x,y,angle) | L3933-3937 | todo |  |
| L24 | light | Beam strength pulse per (sub)beat frac | L3909-3932 | todo |  |
| P01 | player | Player sprite pistol (32x32) | L2268 | verified |  |
| P02 | player | Player sprite katana (texture swap) | L3689 | todo |  |
| P03 | player | Depth = feet y (y+16) | L4007 | verified |  |
| P04 | player | Shadow ellipse 20x6 0x0e0e12 | L2266 | verified |  |
| P05 | player | Ring ellipse 26x9 stroke 0xc8c8d2 a.9 | L2267 | verified |  |
| P06 | player | Dance-king ring red/white every 2 s | L3274-3276 | todo |  |
| P07 | player | No flip, no walk animation (static) | L2268 | todo |  |
| P08 | player | Weapon switch squash tween | L3689-3691 | todo | Unity event missing |
| P09 | player | Hurt: tint 0xff5a68 + alpha blink 75 ms x8 | L3329-3331 | todo |  |
| P10 | player | Hurt: shake 120/0.006 | L3329 | todo |  |
| P11 | player | Hurt: damage number red | L3327 | todo |  |
| P12 | player | Dodge / Geblockt texts | L3313,3319 | todo |  |
| P13 | player | Unkaputtbar blink + text | L3337-3340 | todo |  |
| P14 | player | Zweites Leben text + blast | L3348-3349 | todo |  |
| P15 | player | Dash ghost trail (tint 0xe61e30 a.5, every 25 ms, 220 ms fade) | L3974-3980 | todo | needs dash state |
| P16 | player | Darkroom alpha 0.35 for 1 s | L3855-3857 | todo |  |
| P17 | player | Bats: tint 0x9a6cff alpha .55 1.2 s | L4125-4141 | todo |  |
| P18 | player | Mist step: fog circle + alpha fade-in | L4144-4154 | todo |  |
| P19 | player | Crowdsurf lift arc 26 px, depth y+40 | L4164-4177 | todo |  |
| P20 | player | Game over tint 0x777777 | L2698 | todo |  |
| P21 | player | Pistol bullets 4x2 depth 14000 | L3750-3761 | todo |  |
| P22 | player | Muzzle flash circle r2.5 70 ms | L3739-3747 | todo | event missing |
| P23 | player | Fan / hail / double shot visuals | L3735-3746 | todo |  |
| P24 | player | Katana arc (red 4px + white 2px), 160 ms | L3782-3797 | todo |  |
| P25 | player | Katana whirl full circle, back slash | L3787-3790 | todo |  |
| P26 | player | Wave shot crescent ADD | L3824-3833 | todo |  |
| P27 | player | Disco beams 8 bullets tint 0xfff3a0 | L3236-3241 | todo |  |
| P28 | player | Laser line 250 ms | L3279-3299 | todo |  |
| P29 | player | Fog cloud (Nebelmaschine) | L3240-3247 | todo |  |
| P30 | player | Scherbe shard + spark | L3247-3255 | todo | texture bug decision |
| P31 | player | Poppers text | L3257 | todo |  |
| P32 | player | Subwoofer box with 3 pulses | L4099-4111 | todo | event missing |
| P33 | player | Hypnose ring | L4113-4121 | todo |  |
| P34 | player | Crosshair | L3941-3948 | differs: crosshair is drawn at the mouse; the built app gets no pointer in the capture so it sits at the screen corner |  |
| P35 | player | "E: Bar" prompt (never visible) | L2296,4016 | todo | dead code |
| P36 | player | Bullet wall spark / ricochet | L3763-3772 | todo | event missing |
| V01 | vampire | Raver sprite | L2095 | verified |  |
| V02 | vampire | Glowstick raver sprite + zigzag | L2096 | todo |  |
| V03 | vampire | Tank sprite (sunglasses) | L2097 | todo |  |
| V04 | vampire | Thrower sprite | L2098 | todo |  |
| V05 | vampire | Shadow ellipse 18x5 (tank 28x5) | L3107 | verified |  |
| V06 | vampire | Depth y+16, shadow y+14 | L3150 | verified |  |
| V07 | vampire | Flip toward player | L3154 | todo |  |
| V08 | vampire | Spawn fade-in 300 ms | L3104-3106 | todo |  |
| V09 | vampire | Hit flash 80 ms tint 0xff5a68 | L3371-3372 | todo |  |
| V10 | vampire | Knockback slide | L3376-3379 | todo |  |
| V11 | vampire | Burn tick spark 0x7fd8ff | L3160-3162 | todo | event missing |
| V12 | vampire | Hypnose wobble sin(now/110)*12 deg | L3132-3135 | todo | event missing |
| V13 | vampire | Eyes halo+core placement with flip mirror | L3112-3122,3167-3173 | todo |  |
| V14 | vampire | Death: tint 0x9a9088, squash tween 380 ms | L3410-3416 | todo |  |
| V15 | vampire | Death: 22 dust specks (colours, ranges) | L3417-3426 | todo |  |
| V16 | vampire | Death: dust pile ellipse 14x4 | L3427-3428 | todo |  |
| V17 | vampire | Death shadow fade 400 ms | L3415 | todo |  |
| V18 | vampire | Toxic puddle on Glow raver kill (green, 4.5 s) | L3432-3455 | todo |  |
| V19 | vampire | Bottle throw: marker ellipse + flight arc + 720 deg spin | L3185-3215 | todo |  |
| V20 | vampire | Bottle landing sparks (8) | L3207 | todo |  |
| V21 | vampire | Bottle sprite = black 5x9 box with brown bottle | L2365-2370 | todo |  |
| V22 | vampire | Dance party grid + 3 dance styles | L2708-2751 | done |  |
| V23 | vampire | Damage number white / crit yellow | L3369 | todo |  |
| V24 | vampire | Mark drop + hop tween | L3463-3467 | todo |  |
| V25 | vampire | Spawn position jitter and exit telegraph | L3043-3057 | todo |  |
| B01 | boss | DJ idle sprite at (320,66) with beat bob | L2210,3933-3937 | verified |  |
| B02 | boss | Booth in front of DJ | L2211 | verified |  |
| B03 | boss | Leaving coffin: fade + move 500 ms + coffin flash | L4245-4254 | done |  |
| B04 | boss | flashCoffin rectangle ADD | L4255-4259 | done |  |
| B05 | boss | Fight sprite spawn (320,42), invulnerable jump to floor | L4261-4345 | done |  |
| B06 | boss | Jump arc 40 px, depth switch at t>0.5 | L4326-4345 | done |  |
| B07 | boss | Landing shake + blastFx R50 0x7fd8ff | L4341-4343 | done |  |
| B08 | boss | Boss hit flash 70 ms + number with jitter | L4317-4320 | done |  |
| B09 | boss | Boss walks 50 px/s with flip | L4376-4390 | done |  |
| B10 | boss | Intro text COUNT 909 + shake 250 | L4302-4303 | done |  |
| B11 | boss | Disc throw: spinning vinyl boomerangs | L4409-4447 | done |  |
| B12 | boss | Bass-Drop telegraph ellipse (900 ms) | L4449-4465 | done |  |
| B13 | boss | Bass rings (blue 8px + white 2px, 420 px, 1.5 s) | L4476-4492 | done |  |
| B14 | boss | Fight 4 second ring after 450 ms | L4469 | done |  |
| B15 | boss | Scratch-Dash warning line | L4505-4519 | done |  |
| B16 | boss | Crowd-Call text + exit flashes | L4533-4545 | done |  |
| B17 | boss | Boss HP bar (HTML) | L4718-4722 | verified | see hud |
| B18 | boss | Defeat fights 1-3: jump back, run to coffin, flash, fade | L4600-4637 | done |  |
| B19 | boss | Defeat wave 40: stone tint + 24 specks + statue stays | L4587-4599 | done |  |
| B20 | boss | Endless: statue fades, coffin flash | L4228-4241 | done |  |
| B21 | boss | 30 marks dropped at defeat | L4587 | done |  |
| B22 | boss | Phase 2 visuals (dead code) | L4346-4358 | todo | do not implement |
| B23 | boss | Chest after boss: gold crate + glow + TRUHE text | L4180-4186 | verified |  |
| B24 | boss | Chest open on walk-in (within 20 px) | L4015 | differs: chest opens ~12 px earlier: RunFlow.SimTick measures from the body position, the original from y+12 (CORE request in docs/CORE_REQUESTS.md); the capture nudges the hero |  |
| F01 | fx | Blast ring (ellipse stroke x2 + fill) over dur | L3646-3660 | todo |  |
| F02 | fx | Blast sparks 14 / 32 with colours and Quad.Out | L3662-3672 | todo |  |
| F03 | fx | Big blast core circle + flash + shake | L3637-3645 | todo |  |
| F04 | fx | floatText style (10px bold, stroke 3, 600 ms rise 14) | L3621-3626 | todo |  |
| F05 | fx | Float text list (19 variants, colours) | L2919-4535 | todo | spec e9 |
| F06 | fx | hitSpark 4 particles 200 ms | L3628-3635 | todo |  |
| F07 | fx | Ult echo blast after 1 s | L3883-3889 | todo |  |
| F08 | fx | Drop the Bass / Stagedive / Zweites Leben blasts | L3267,3853,3349 | todo |  |
| F09 | fx | Hypnose ring and fog circles | L4113-4147 | todo |  |
| F10 | fx | Chest glow pulse | L4182-4184 | todo |  |
| F11 | fx | Mark auto-collect tween 450 ms | L2605-2608 | todo | event missing |
| F12 | fx | Mark loss fade 600 ms + text | L2610-2615 | todo | event missing |
| F13 | fx | Interest / regen / Afterhour texts | L2591,2620,2652 | todo | event missing |
| F14 | fx | Level-up text | L2919 | todo |  |
| F15 | fx | Banner animation (DOM) | L25-26 | done | see hud |
| K01 | pickup | Mark coin 7x7 pixel art (generated) | L2360-2364 | todo |  |
| K02 | pickup | Mark spawn hop (160 ms yoyo) | L3466 | todo |  |
| K03 | pickup | Mark magnet radius 42*(1+magnet), 200 px/s | L3469-3478 | todo |  |
| K04 | pickup | Mark pickup at distance < 7 | L3479-3486 | todo |  |
| K05 | pickup | Toxic puddle (outer + inner ADD) | L3432-3441 | todo |  |
| K06 | pickup | Toxic puddle pulse and fade | L3438-3455 | todo |  |
| K07 | pickup | Chest crate + glow | L4180-4186 | todo |  |
| K08 | pickup | Shard on floor | L3247-3255 | todo |  |
| K09 | pickup | XP: no pickup, bar only | L4668-4671 | todo |  |
| K10 | pickup | Bullet sprite 4x2 | L2349-2352 | todo |  |
| K11 | pickup | Bottle sprite 5x9 | L2365-2370 | todo |  |
| K12 | pickup | Wave shot sprite 14x24 | L2371-2377 | todo |  |
| K13 | pickup | Disc sprite 11x11 | L2378-2383 | todo |  |
| K14 | pickup | Spark pixels px (2x2) / px1 (1x1) | L2353-2358 | todo |  |
| H01 | hud | HP bar + label "Leben n / max" | L4642-4645 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H02 | hud | Weapon row "Waffe Pistolen [Q]" | L4641,L183-192 | differs: key label shows [R] (Unity weapon key) instead of the original's fixed [Q] text |  |
| H03 | hud | Dash bar + label ("<name> bereit" / "x.x s") | L4668-4673 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H04 | hud | Ult/Q bar + label (ready glow) | L4646-4650,4674-4681 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H05 | hud | XP bar + label "Level n · +n Upgrades" | L4683-4687 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H06 | hud | Wave label "Welle n / 40 · 140 BPM" / Endlos | L4712 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H07 | hud | Timer m:ss, "Noch n", "BOSS" | L4713-4717,2576 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H08 | hud | Marks row "Pfandmarken n" blue | L4682 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H09 | hud | Music hint "Musik an [M]" | L4723 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H10 | hud | Gear button (SVG) top right | L200-202 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H11 | hud | Boss bar (name, hp text, gradient fill) | L4718-4722,203-206 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H12 | hud | Banner (4cqw, red glow, 2.2 s keyframes) | L4724-4730,25-26 | differs: same keyframes; screenshots differ only because the web capture's CSS animation runs on real time under the fake clock |  |
| H13 | hud | Help line + fade after 12 s | L208,2066 | verified | fixed: no 'F G H Partner' in solo/Classic |
| H14 | hud | HUD text shadow, fonts, cqw sizes | L11-33 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H15 | hud | Dash/ult bar colours (ready states) | L16-22 | verified | fixed: gear = sampled SVG outline; timer keeps BOSS / last value; boss bar hidden outside the wave |
| H16 | hud | Touch HUD (not needed on desktop) | L34-53,172-182 | n/a (placeholder / not needed) | mark out of scope |
| H17 | hud | Error box (not needed) | L4971-4986 | n/a (placeholder / not needed) | Debug.LogError |
| S01 | ui-start | Title "AFTER HOUR" | L335-336 | verified | extra rows (language, rules, settings) are new elements; title centred higher |
| S02 | ui-start | Difficulty row 5 buttons with BPM subtitle | L337-343,2038-2046 | verified | extra rows (language, rules, settings) are new elements; title centred higher |
| S03 | ui-start | Selected difficulty highlight (.on) | L108-109 | verified | extra rows (language, rules, settings) are new elements; title centred higher |
| S04 | ui-start | Own songs row + status | L344-348 | n/a (placeholder / not needed) | milestone 9 |
| S05 | ui-start | Weiterspielen button with wave number | L2030-2036 | verified | if save exists; extra rows (language, rules, settings) are new elements; title centred higher |
| S06 | ui-start | Neuer Run button | L349-351 | verified | extra rows (language, rules, settings) are new elements; title centred higher |
| S07 | ui-start | Start overlay backdrop and button styles | L56-69 | verified | extra rows (language, rules, settings) are new elements; title centred higher |
| S08 | ui-start | Click sound ui | L2054-2056 | done |  |
| I01 | ui-inter | Intermission panel "Welle n geschafft" | L4732-4736,210-217 | verified |  |
| I02 | ui-inter | Regeneration sentence variants | L4734 | verified |  |
| I03 | ui-inter | Buttons Shop [E] / Nächste Welle [Leertaste] | L212-216 | verified |  |
| I04 | ui-inter | Panel style (centred, red border) | L68-75 | verified |  |
| U01 | ui-level | Level overlay title "LEVEL n" | L4688-4689 | verified |  |
| U02 | ui-level | Subtitle "Wähle ein Upgrade" / "Noch n Upgrades zu wählen" | L4690 | verified |  |
| U03 | ui-level | Upgrade cards: 4-column grid 84cqw | L84-92 | verified |  |
| U04 | ui-level | Card: icon, name, rarity (colour), value | L4693-4706 | verified |  |
| U05 | ui-level | Card hover lift | L88-90 | done |  |
| U06 | ui-level | Reroll button "Neu würfeln · n Pfand / gratis" | L4707-4708 | verified |  |
| U07 | ui-level | Message "Zu wenig Pfandmarken" | L4993 | done |  |
| U08 | ui-level | Rarity colours table | L1793-1799 | verified |  |
| X01 | ui-shop | Shop title BAR + marks line | L231-235 | verified |  |
| X02 | ui-shop | 4 item cards grid | L76-80,4921-4950 | verified |  |
| X03 | ui-shop | Card content: icon, name, rarity, desc, stat lines, "Einmaliger Effekt" | L4930-4940 | verified |  |
| X04 | ui-shop | Buy button: Kaufen · price / gratis / Gekauft | L4941-4950 | verified |  |
| X05 | ui-shop | Sold card opacity 0.4 | L78 | done |  |
| X06 | ui-shop | Message line (poor / bought) | L4952 | done |  |
| X07 | ui-shop | Reroll button cost | L4953-4954 | verified |  |
| X08 | ui-shop | Zurück [E] / Nächste Welle buttons | L236-241 | verified |  |
| X09 | ui-shop | Owned items strip with x n and title tooltip | L4955-4972 | done |  |
| X10 | ui-shop | Stat lines green/red | L4745-4754 | verified |  |
| T01 | ui-chest | Chest overlay title TRUHE + hint | L218-220,4651-4652 | verified |  |
| T02 | ui-chest | 2 ability cards (gold border, "Q · ersetzt X") | L4651-4666 | verified |  |
| T03 | ui-chest | Behalten button | L222 | verified |  |
| T04 | ui-chest | Ability descriptions and cooldown suffix | L2180-2193 | verified |  |
| Q01 | ui-pause | Pause overlay layout + title "Einstellungen" | L275-281 | verified |  |
| Q02 | ui-pause | Items panel (left) with 5-col tiles, dashed level-upgrade tiles | L4820-4868 | differs: left items panel verified empty; dashed tile borders are solid in Unity test-shop upgrade cards (dashes not drawn) |  |
| Q03 | ui-pause | Item tooltip (name, rarity, desc, stat lines) | L4850-4866 | done |  |
| Q04 | ui-pause | Level-upgrade tooltip "Level-Upgrade" | L4830-4846 | done |  |
| Q05 | ui-pause | Empty list "Noch keine Upgrades" | L4867 | done |  |
| Q06 | ui-pause | Stat sheet (right) values formatting | L4755-4810 | verified |  |
| Q07 | ui-pause | Stat sheet colouring up/down | L4777-4782 | verified |  |
| Q08 | ui-pause | Stat tooltips (German texts) | L4786-4802 | done |  |
| Q09 | ui-pause | Sonstiges section for extra stats | L4803-4810 | done |  |
| Q10 | ui-pause | Weiter [Esc] / Run abbrechen buttons | L303-306 | verified |  |
| Q11 | ui-pause | Abort confirm row | L315-320 | verified |  |
| Q12 | ui-pause | Run abbrechen hidden before start | L4814 | done |  |
| G01 | ui-settings | Music volume slider (0-100 step 5, default 100) | L255-259 | verified |  |
| G02 | ui-settings | Effects volume slider (default 35) | L255-259 | differs: effects slider shows the user's saved volume (Unity default 100 %, the original 35 %) |  |
| G03 | ui-settings | Checkbox Bildschirm wackeln | L286 | verified |  |
| G04 | ui-settings | Checkbox Lichter wechseln | L287 | verified |  |
| G05 | ui-settings | Songs wählen / Nächster Song / Eigene Musik aus | L268-274 | done | own songs, milestone 9 |
| G06 | ui-settings | BPM input, ÷2, ×2, Tap | L275-281 | done |  |
| G07 | ui-settings | Music map strip (test mode) | L282-285 | done |  |
| G08 | ui-settings | Testmodus button + password row (1234) | L288-296 | verified |  |
| G09 | ui-settings | Zu Welle springen + Springen + Test-Shop | L297-302 | done |  |
| G10 | ui-settings | Frau Muschel button + password (ich bin ein loser) | L307-314 | verified |  |
| G11 | ui-settings | Muschel active state purple | L141-148 | done |  |
| G12 | ui-settings | Language option (new, DE/EN) | - | done | area new |
| W01 | ui-win | Win overlay "Run geschafft" | L249-253 | verified |  |
| W02 | ui-win | Marks count and buttons Endlos weiter / Neuer Run | L250-253 | verified |  |
| W03 | ui-win | ENDLOS-MODUS banner | L4234 | done |  |
| O01 | ui-over | Game over title "Du bist zu Staub zerfallen" | L245 | verified |  |
| O02 | ui-over | Reached/best line | L246 | verified |  |
| O03 | ui-over | Neuer Run button | L247 | verified |  |
| O04 | ui-over | Dance party behind overlay | L2708 | verified |  |
| Z01 | ui-test | Test shop overlay title + subtitle | L321-326 | verified |  |
| Z02 | ui-test | Level-upgrade grid (ucard, -, +values coloured) | L4874-4896 | differs: dashed card border is drawn solid; layout width/order fixed to match |  |
| Z03 | ui-test | Item grid (tcard, 7 columns, owned ring) | L4897-4918 | verified |  |
| Z04 | ui-test | Alle entfernen / Zurück buttons | L331-334 | verified |  |
| Z05 | ui-test | Test mode effects (10x damage, free, equal rarities) | L2863,2868 | done |  |
| M01 | music | Hard House 130 BPM track (render) | L830-925 | done | offline render |
| M02 | music | Trance 140 BPM track | L927-1012 | done |  |
| M03 | music | Acid 150 BPM track | L364-607 | done |  |
| M04 | music | Schranz 160 BPM track | L1014-1172 | done |  |
| M05 | music | Arrangement 68 bars (16/8/8/16/8/4/8) | L817-825 | done |  |
| M06 | music | Section query kind/prog/dropId/silent | L802-814 | done |  |
| M07 | music | Difficulty -> BPM and Original Tempo random track per pass | L1186-1192,1215-1222 | done |  |
| M08 | music | Music level 0.45, duck 0.12, time constants | L1182,1600-1618 | done |  |
| M09 | music | Club low-pass 4800 Hz + compressor | L1573-1580 | done |  |
| M10 | music | Music volume setting | L5160-5170 | done |  |
| M11 | music | Mute key M + HUD hint | L3890,2853 | done |  |
| M12 | music | Beat clock (beatPosition) incl. pause behaviour | L1624 | done |  |
| M13 | music | Beat -> lights/shake | L3908-3945 | done |  |
| M14 | music | Drop -> flash/shake/all-red | L3599 | done |  |
| M15 | music | Tempo factor for vampire speed | L2540-2553 | done |  |
| M16 | music | Own songs + analysis | L1230-1565 | todo | later |
| N01 | sfx | pistol (variant R) | L1710 | done |  |
| N02 | sfx | katana (B) | L1716 | done |  |
| N03 | sfx | whirl | L1743 | done |  |
| N04 | sfx | waveshot (W) | L1719 | done |  |
| N05 | sfx | dash (B) | L1725 | done |  |
| N06 | sfx | ultready (A) | L1728 | done |  |
| N07 | sfx | ult (B) | L1733 | done |  |
| N08 | sfx | shatter (B, randomised) | L1737 | done |  |
| N09 | sfx | hit | L1744 | done |  |
| N10 | sfx | crit | L1745 | done |  |
| N11 | sfx | bosshit | L1746 | done |  |
| N12 | sfx | dust | L1747 | done |  |
| N13 | sfx | hurt | L1748 | done |  |
| N14 | sfx | switch | L1749 | done |  |
| N15 | sfx | pfand | L1750 | done |  |
| N16 | sfx | buy | L1751 | done |  |
| N17 | sfx | reroll | L1752 | done |  |
| N18 | sfx | nomoney | L1753 | done |  |
| N19 | sfx | throw | L1754 | done |  |
| N20 | sfx | wavestart | L1755 | done |  |
| N21 | sfx | waveclear | L1756 | done |  |
| N22 | sfx | coffin | L1757 | done |  |
| N23 | sfx | disc | L1758 | done |  |
| N24 | sfx | bass | L1759 | done |  |
| N25 | sfx | scratch | L1650 | done |  |
| N26 | sfx | crowd | L1761 | done |  |
| N27 | sfx | phase2 (dead, never triggered) | L1762 | done | silent like the original (never called) |
| N28 | sfx | flee | L1763 | done |  |
| N29 | sfx | petrify (randomised) | L1764 | done |  |
| N30 | sfx | second | L1765 | done |  |
| N31 | sfx | gameover | L1766 | done |  |
| N32 | sfx | win | L1767 | done |  |
| N33 | sfx | ui click | L1768 | done |  |
| N34 | sfx | levelup (undefined in original = silent) | L4213 | done | silent, no sound file |
| N35 | sfx | SFX master gain 0.4*vol (default 35 %), compressor | L1627,1637-1641 | done |  |
| N36 | sfx | SFX rate limits (MIN_GAP) | L1629 | done |  |
| N37 | sfx | SFX volume slider test sound hit | L5177 | done |  |
| N38 | sfx | Trigger map: every sfx call site (spec h6) | L2566-4607 | done |  |
| Y01 | new | Partner sprite/body (Unity-only), shadow + ring in the same style | - | todo | placeholder first |
| Y02 | new | Partner bullets (bullet.partner) in the original bullet look | - | todo |  |
| Y03 | new | Partner HUD (HP, status) in HUD style | - | todo | left column under XP |
| Y04 | new | Partner orders F/G/H (Follow/Hold/Focus) UI hint + toast | - | todo | PartnerOrderGiven |
| Y05 | new | Partner down / respawn effects and sounds | - | todo | Cue.PartnerDown/PartnerRespawn |
| Y06 | new | Wave modifier chips on intermission panel | - | todo | IWaveInfo.ModifierKeys |
| Y07 | new | Wave event banners (blackout, rush, tankwave, glowparty) | - | todo | IWaveInfo.ActiveEvents |
| Y08 | new | Wave event blackout visual (reuse renderDark) | - | todo | not the periodic beat blackout |
| Y09 | new | Elite vampire look (scale, tint/outline) | - | todo | EliteSpawn cue |
| Y10 | new | Trait: armoured look | - | todo |  |
| Y11 | new | Trait: fast look | - | todo |  |
| Y12 | new | Trait: shielded look + ShieldBreak cue | - | todo |  |
| Y13 | new | Trait: regenerating look | - | todo |  |
| Y14 | new | Trait: splitter look + Split cue | - | todo |  |
| Y15 | new | Trait: bloodlink look | - | todo |  |
| Y16 | new | Trait labels / icons in HUD or above vampires | - | todo |  |
| Y17 | new | Language option DE/EN in settings | - | todo | strings.csv |
| Y18 | new | Enemy damage scaling endless indicator | - | todo |  |
| Y19 | new | Boss name Count 909 (alignment) | - | todo | milestone 7 |

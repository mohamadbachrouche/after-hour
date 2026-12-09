# Art wishlist for Philipp (new elements that do not exist in the web game)

Everything below is currently drawn with **placeholders made only from his existing sprites / effects** (marked in the code with "NEW"). Each item can be replaced by a real sprite **without any code change**: save the PNG as `Assets/_Project/Art/Original/Sprites/<key>.png`, then run the menu `Tools > AfterHour > Build Original Sprite Library` (batch: `-executeMethod AfterHour.Art.Editor.OriginalSpriteLibraryBuilder.Build`). The factory looks the key up in the sprite library first and uses the placeholder only when it is missing.
Style rules (same as his sprites): 32x32 canvas, transparent background, hard pixel edges, no anti-aliasing, character faces front like `player_pistol`, feet at the bottom (the sprite is drawn centred at the body, feet at y+16), same dark outline and palette family.

## 1. AI partner (needed first)
Today: a cyan palette swap of `player_pistol` plus a small "AI" text tag over the head (the tag disappears automatically as soon as `partner_pistol` exists).

| File (`Sprites/`) | Size | Frames | Use |
|---|---|---|---|
| `partner_pistol.png` | 32x32 | 1 (static, like the player) | partner holding pistols (the only weapon the partner uses today) |
| `partner_katana.png` | 32x32 | 1 | optional, for a future melee partner (picked up automatically when the code asks for it) |

Hints: same pose and pistol position as `player_pistol` so the muzzle flashes line up; a clearly different silhouette/colour (e.g. light hair or a different jacket). The shadow ellipse (20x6) and the ring (26x9, cyan 0x7fd8ff) are drawn by code. Not needed: death / respawn frames (the partner fades in after respawn).

## 2. Elites (optional polish)
Today: the normal vampire sprite scaled 1.35 with a 1 px gold (0xffd628) outline made from four offset copies.

| File | Size | Frames | Use |
|---|---|---|---|
| `raver_elite.png`, `raver_glow_elite.png`, `raver_tank_elite.png`, `raver_thrower_elite.png` | 32x32 (draw them at the final size; the code then stops scaling) | 1 each | own elite look (crown, spikes, bigger pauldrons ...) |

## 3. Trait overlays (optional polish)
Today: tints (armoured = steel, fast = warm + red/blue after-images like the dash ghost, regenerating = green sparks, splitter = violet + violet sparks, bloodlink = red pulsing floor ring, shielded = cyan bubble ring).

| File | Size | Frames | Use |
|---|---|---|---|
| `trait_shield.png` | 32x32 | 1 (or 2 for a flicker: `trait_shield_1.png`, `trait_shield_2.png`) | bubble around a shielded vampire (additive-looking light blue) |
| `trait_armoured.png` | 32x32 | 1 | metal plates drawn over the body |
| `trait_bloodlink.png` | 64x20 | 1 | red link/aura on the floor under the vampire |
| `px_green.png`, `px_violet.png` | 2x2 | 1 | rising particles for regenerating / splitter (optional; today `px` is tinted) |

Overlay sprites are drawn centred on the vampire, same depth + 0.1, so they can be semi-transparent.

## 4. Other small things
| Item | File | Size | Note |
|---|---|---|---|
| Partner bullet | `bullet_partner.png` | 4x2 | today: his `bullet` tinted cyan at 0.8 scale |
| Elite spawn spark | `px_gold.png` | 2x2 | today: `px` tinted 0xffd628 |

## How the code finds them
`OriginalVisualFactory` (Scripts/Art/Original/OriginalCharacters.cs) and the visuals in `OriginalHeroVisuals.cs` / `OriginalEnemyVisuals.cs` ask `OriginalSprites.Has(key)`. Only `partner_pistol` is wired today (`PartnerVisual.BodySprite`); the other keys are the agreed names - the code lines to prefer them are one `if (OriginalSprites.Has(key))` each and will be added when the art exists.

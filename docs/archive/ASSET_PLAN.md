# Asset plan (graphics pass, milestone 7)

Tools: `tools/assets/ppsearch.sh "<query>" [n]` lists Poly Pizza models (id | title+author | licence | animated | direct .glb URL).
`python3 tools/assets/glbinfo.py file.glb` prints meshes, materials and animation clip names. Import GLB with glTFast (installed).
Only **CC0** or **CC-BY** (then credit in CREDITS.md). Prefer CC0.

## Characters (all Quaternius, CC0, animated)
Shared rig "CharacterArmature" (clips: Idle, Idle_Gun, Run, Walk, Gun_Shoot, Run_Shoot, Sword_Slash, Roll, HitRecieve, Death, Wave, Punch_*):
| Role | Model | GLB |
|---|---|---|
| Player (vampire hunter, black coat + sunglasses) | Business Man (tinted black, add sunglasses mesh) | https://static.poly.pizza/e599abbe-7d73-488c-9d7e-3ead281e705c.glb |
| AI partner | SWAT | https://static.poly.pizza/713f6535-f4f3-4367-a4c6-ced126ae0936.glb |
| Raver vampire | Hoodie Character (purple, pale skin, red eyes) | https://static.poly.pizza/bcd66ec5-5e81-4901-a222-47abc875fe2a.glb |
| Glowstick raver | Punk (neon green, emissive glowsticks) | https://static.poly.pizza/e56f23b5-3270-406f-8924-f77cad980c43.glb |
| Thrower | Adventurer (orange, bottle in hand) | https://static.poly.pizza/bbe369ee-a686-42c7-adad-14356f5f2f15.glb |
Other rigs:
| Tank vampire | Zombie (EnemyArmature: Idle/Walk/Run/Attack/HitRecieve/Death), scaled 1.5, red, sunglasses | https://static.poly.pizza/af74108f-e770-4ed0-9d17-83576afece78.glb |
| Boss Bvici (vampire DJ) | Man in Suit (HumanArmature: Man_Idle/Run/Punch/SwordSlash/Clapping/Death), dark purple + cape | https://static.poly.pizza/66b57880-bcb0-479a-8d72-5c3e88afaa39.glb |

Dance for idle/hypnotised vampires: procedural (bounce/sway on the beat) unless Mixamo clips are present in the git-ignored `Assets/_Project/ThirdParty/Mixamo/` (see docs/archive/MIXAMO.md).

## Club environment (to source)
bar counter, bottles, bar stools, DJ booth/decks/speakers, sofa + armchair, pillars, posters, EXIT signs, disco floor (procedural emissive tiles), disco ball, fog machine, crates — Kenney Furniture Kit / Poly Pizza CC0, or simple stylised procedural meshes when nothing fits.

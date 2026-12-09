# Report screenshot shot list (`docs/shots/report2/`)

29 images, all 1920x1080, referenced by `docs/REPORT.md`. Pairs are captured once per style (`neon_...`, `bunker_...`). Language is English unless stated.

## Prerequisites

- Built app `Builds/Mac/AfterHour.app`; helper `tools/run_app.sh <max-seconds> <args...>` (starts the app 1920x1080 windowed, stops it after the time).
- Keep the window in front and the screen on (macOS throttles background windows).
- The language is stored in PlayerPrefs. Every UI tour sets it (`-afterhourLang en|de`). Run an English tour first, otherwise autoplay shots use whatever language was set last.
- `-afterhourTheme neon|bunker` overrides the stored club style for that run.
- Autoplay shots (`-afterhourShots dir -afterhourShotEvery s`) are named `NNN_wWW_<Phase>.png` (counter, wave, phase); first shot after 2 s. Pick the frame and rename it.
- UI tour (`-afterhourUiTour -afterhourShots dir`) writes `00_title`, `01_title_de` (only with `-afterhourLang en`), `02_settings`, `03_hud_wave1`, `04_pause`, `05_levelup`, `06_intermission`, `07_shop`, `08_shop_bought`, `09_hud_boss`, `10_pause_items`, `11_chest`, `12_gameover`, `13_win` (as `NN_name.png`) and quits itself.

## Commands

```bash
# 1. UI tours, EN, one per style; tourWave 24 makes the intermission show the modifiers of wave 25
tools/run_app.sh 90 -afterhourTheme neon   -afterhourUiTour -afterhourLang en -afterhourTourWave 24 -afterhourShots /tmp/tour_neon
tools/run_app.sh 90 -afterhourTheme bunker -afterhourUiTour -afterhourLang en -afterhourTourWave 24 -afterhourShots /tmp/tour_bunker
# 2. German tour (Bunker only)
tools/run_app.sh 90 -afterhourTheme bunker -afterhourUiTour -afterhourLang de -afterhourTourWave 24 -afterhourShots /tmp/tour_bunker_de
# 3. Gameplay: early, late, blackout (per style)
tools/run_app.sh 30 -afterhourTheme bunker -afterhourAutoplay -afterhourGod -afterhourStartWave 3  -afterhourShotEvery 4 -afterhourShots /tmp/g_bunker_w3
tools/run_app.sh 40 -afterhourTheme bunker -afterhourAutoplay -afterhourGod -afterhourStartWave 33 -afterhourShotEvery 4 -afterhourShots /tmp/g_bunker_w33
tools/run_app.sh 40 -afterhourTheme bunker -afterhourAutoplay -afterhourGod -afterhourStartWave 27 -afterhourShotEvery 2 -afterhourShots /tmp/g_bunker_w27
# 4. Vampire showcase
tools/run_app.sh 20 -afterhourTheme bunker -afterhourAutoplay -afterhourShowcase -afterhourShotEvery 3 -afterhourShots /tmp/g_bunker_show
# 5. Boss (wave 10 is the first boss wave)
tools/run_app.sh 40 -afterhourTheme bunker -afterhourAutoplay -afterhourGod -afterhourStartWave 10 -afterhourShotEvery 2 -afterhourShots /tmp/g_bunker_boss
```

Repeat 3-5 with `-afterhourTheme neon` and other output folders.

## Shots

| File (in docs/shots/report2/) | Theme | Lang | Must be visible | How to capture |
|---|---|---|---|---|
| neon_title.png | neon | en | title screen, logo, menu buttons, Neon club behind | tour neon, 00_title |
| bunker_title.png | bunker | en | same, Bunker club behind | tour bunker, 00_title |
| bunker_title_de.png | bunker | de | German title screen | German tour 00_title (or 01_title_de of the EN tour) |
| neon_settings.png | neon | en | Settings: Club style "Neon (original)", Neon track list (Trance / Hard house / Acid), volume, language, difficulty, Play solo | tour neon, 02_settings |
| bunker_settings.png | bunker | en | Settings: Club style "Bunker (techno)", Bunker track list (Warehouse / Deep / Industrial) | tour bunker, 02_settings |
| bunker_settings_de.png | bunker | de | German Settings with club style and track | German tour, 02_settings |
| neon_hud_wave1.png | neon | en | full HUD (life, level/XP, weapon, partner + orders, wave, timer, Pfand, Space/Q buttons), player and partner in the club | tour neon, 03_hud_wave1 |
| bunker_hud_wave1.png | bunker | en | same HUD, Bunker club | tour bunker, 03_hud_wave1 |
| neon_hud_early_wave3.png | neon | en | wave 3: player, AI partner, several ravers, club lights, no menu open | command 3 (w3), frame `*_w03_Playing.png` |
| bunker_hud_early_wave3.png | bunker | en | same moment in Bunker | command 3 (w3) |
| neon_hud_late_wave33.png | neon | en | wave 33: crowded floor, all four types, at least one elite (gold outline), HUD | command 3 (w33), frame with many enemies |
| bunker_hud_late_wave33.png | bunker | en | same; capes, glowing eyes and an elite readable | command 3 (w33) |
| neon_blackout_wave27.png | neon | en | blackout moment: club dark except strobe and the vampires' eyes | command 3 (w27); lights go out every 8th beat, shot every 2 s, pick a dark frame, retry if none |
| bunker_blackout_wave27.png | bunker | en | same in Bunker | command 3 (w27) |
| neon_vampire_types.png | neon | en | front row raver, glowstick raver, tank (red), thrower; back row the four elites; hypnotised, dancing | command 4 (-afterhourShowcase), frame after ~4 s |
| bunker_vampire_types.png | bunker | en | same rows in Bunker: chalk skin, capes, bouncer tank, readable fangs/eyes | command 4 |
| neon_boss_bvici.png | neon | en | boss Bvici with boss bar, discs in the air, boss HUD | command 5, frame from the fight (or 09_hud_boss of the tour) |
| bunker_boss_bvici.png | bunker | en | same in Bunker | command 5 |
| neon_levelup.png | neon | en | 4 upgrade cards in different rarity colours, reroll | tour neon, 05_levelup |
| bunker_levelup.png | bunker | en | same | tour bunker, 05_levelup |
| neon_shop.png | neon | en | the bar: 4 item cards with rarity, stats, price, reroll, token total | tour neon, 07_shop |
| bunker_shop.png | bunker | en | same | tour bunker, 07_shop |
| bunker_shop_de.png | bunker | de | German shop with original item names | German tour, 07_shop |
| bunker_intermission_modifiers.png | bunker | en | intermission chips: band, events, unlocks of wave 25 | tour bunker with -afterhourTourWave 24, 06_intermission |
| bunker_chest.png | bunker | en | chest screen after a boss: swap Q / Space ability or keep | tour bunker, 11_chest |
| bunker_pause_stats.png | bunker | en | pause menu with the stats sheet | tour bunker, 04_pause |
| neon_gameover.png | neon | en | game over: wave reached, best wave, buttons New run / Settings / Main menu | tour neon, 12_gameover |
| bunker_gameover.png | bunker | en | same | tour bunker, 12_gameover |
| bunker_win.png | bunker | en | win screen after wave 40 with the endless option | tour bunker, 13_win |

## Notes

- If the game-over shot does not show the three post-run buttons, wait longer (the tour waits 1.4 s) or capture by hand: run with `-afterhourAutoplay` without `-afterhourGod`, let the bot die, take the screenshot of the post-run screen.
- The chest shot needs a boss wave; the tour jumps to the first boss wave itself.
- Check each Neon/Bunker pair for similar framing; retry if the player is off-screen.

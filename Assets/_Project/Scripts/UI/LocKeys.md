# Localisation keys (Loc.T)

Single editable source: `Assets/_Project/Config/Localization/strings.csv` (UTF-8, columns `key,en,de`).
After editing it run `Tools > AfterHour > Build Localization` (batch: `-executeMethod AfterHour.Editor.LocalizationBuilder.BuildAll`);
that regenerates the Unity string table collection `AfterHour` (`Assets/_Project/Localization/`) and the runtime CSV fallback copy
(`Assets/_Project/Resources/Localization/strings.txt`). `LocalizationTests` fails if code, config or tables drift from the CSV.

`Loc.T(key)` / `Loc.T(key, args)` (`{0}` placeholders). Language = `Settings.Language` ("de"/"en", default = system language).
Unknown keys return the key and log once.

Key families
- `ui.*`, `hud.*`, `banner.*`, `inter.*`, `shop.*`, `level.*`, `chest.*`, `pause.*`, `over.*`, `win.*`, `set.*` – screens
- `hint.*` – tutorial/controls hints (`hint.controls` = one-line first-wave hint)
- `boss.*`, `float.*`, `endless` – messages raised via `Events.RaiseMessage(key)` (toasts / floaters)
- `mod.*`, `event.<id>`, `event.<id>.desc`, `mod.unlock.<enemyId>`, `enemy.<id>` – wave modifiers (`WaveMath.ModifierKeys`)
- `item.<id>.name`, `item.<id>.desc` (72 items), `upgrade.<stat>`, `stat.<stat>` (24 stats), `ability.<id>`, `ability.<id>.name`, `ability.<id>.desc`, `rarity.<0-4>`

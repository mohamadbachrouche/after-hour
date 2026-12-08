# Core change requests (workers → orchestrator)

Workers must not edit `Assets/_Project/Scripts/Core/` or shared interfaces. Append a request here (who, what, why); the orchestrator applies it and marks it done.

| # | From | Request | Status |
|---|---|---|---|
| 1 | items (RunFlow) | After a chest pick the original resets that slot cooldown (`qReady = spaceReady = 0`). RunFlow only changes `Run.AbilityQ/AbilitySpace`; please add e.g. `IPlayerInfo.ResetAbilityCooldowns()` or have the player body reset the slot cooldown when the id changes. Also RunState has no hero HP, so a continued run restores full HP. | done (IPlayerInfo.ResetAbilityCooldown); hero HP save: accepted limitation |
| S1 | Shell/UI | Move the read-only offers view `AfterHour.UI.IShopView` (+ `ShopOffer`, `UpgradeOffer`, `ChestOffer`, see `Scripts/UI/ShopView.cs`) into `Core/Services.cs`; the Items worker's RunFlow implements it and registers it with `arena.Register<IShopView>(this)`. Until then the UI shows "—" for shop/level-up/chest cards. | open |
| S2 | Shell/UI | Plug the Player worker's `HumanInputBrain` into `GameRoot.HumanBrainFactory = (arena, cam) => new HumanInputBrain(...)`. GameRoot assigns it to the player body's `Brain` member (property or field of type IPlayerBrain, found by reflection once per body); if the body exposes it differently, adapt `GameRoot.AssignBrain`. | open |
| S3 | Shell/UI | Info: the shell sets `Config.Partner.enabledByDefault = !Settings.PlaySolo` and `Arena.Tempo` / `Run.BpmPreset` from `Settings.Bpm` before `IRunFlow.StartNewRun()`; the run flow should respect them (and set PlayerPrefs int `afterhour.hasSave`=1 if a saved run exists, to show "Continue"). `Events.Message` keys are shown as toasts via `Loc.T(key)`; wave banners are built from WaveStarted/WaveCleared. | info |

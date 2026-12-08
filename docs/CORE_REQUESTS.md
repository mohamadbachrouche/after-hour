# Core change requests (workers → orchestrator)

Workers must not edit `Assets/_Project/Scripts/Core/` or shared interfaces. Append a request here (who, what, why); the orchestrator applies it and marks it done.

| # | From | Request | Status |
|---|---|---|---|
| 1 | items (RunFlow) | After a chest pick the original resets that slot cooldown (`qReady = spaceReady = 0`). RunFlow only changes `Run.AbilityQ/AbilitySpace`; please add e.g. `IPlayerInfo.ResetAbilityCooldowns()` or have the player body reset the slot cooldown when the id changes. Also RunState has no hero HP, so a continued run restores full HP. | done (IPlayerInfo.ResetAbilityCooldown); hero HP save: accepted limitation |

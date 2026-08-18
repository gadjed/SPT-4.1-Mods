# Changelog

## 1.0.1
- Fix defibrillator revive in Fika without an EFT party (`ObservedPlayer` humans count as allies)
- Find Fika downed ragdolls via `ReviveInteractable` on registered players (not only `AllAlivePlayersList`)
- Call Fika `GetActions` before `StartRevive` so the revive channel starts

## 1.0.0
- Initial unified release for SPT 4.0.13 (Auto Med Hotkeys + Defib Ally Revive + Med Rebalance)

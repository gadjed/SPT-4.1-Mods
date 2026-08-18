# Changelog

## 1.0.2
- Fix Fika revive without an EFT party: treat `ObservedPlayer` humans as allies
- Find Fika `ReviveInteractable` on registered (downed/ragdoll) players, not only `AllAlivePlayersList`
- Call Fika `GetActions` before `StartRevive` so the channel actually starts

## 1.0.1
- Fix defibrillator hotkey / inventory showing **0/0 uses** (vanilla barter `MaxResource=0`)
- Client: quick-slot (and grid) UI shows a single revive charge
- Server: set defibrillator template resource to **1/1**

## 1.0.0
- Initial release for SPT 4.0.13
- Downed state for GroupId allies instead of instant death
- Revive via Portable defibrillator on quick slots
- Unlock quick-slot binding for the defibrillator barter item
- Soft Fika `ReviveInteractable` hotkey trigger
- BepInEx config: range, channel time, bleedout, consume, heal mode

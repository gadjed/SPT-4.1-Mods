# Changelog

## 1.3.0
- Revive Safety → **Full Restore On Revive** (default on): ~1.5 s after a Fika revive the revived player gets full health on every body part (including blacked ones), negative effects removed, energy and hydration filled to max. Only after a real down

## 1.2.0
- Removed MedSuite's own handling of human Fika teammates: they are no longer treated as allies for MedSuite's downed state, and the defibrillator no longer starts Fika's revive. Fika's built-in revive (`fika.jsonc` → `reviveConfig.enabled`) does this without any item
- Defib Ally Revive is now AI allies only
- Revive Safety (incl. Ctrl+End) and FullHealOnRevive are unchanged
- README: how to enable and use Fika's revive

## 1.1.0
- Port to SPT 4.1.6 (`net10.0` server, `SPTushonka.*` 4.1.6 packages, deobfuscated 4.1.6 client)
- Revive Safety for Fika co-op: post-revive repair of invulnerability (damage coeff 0), movement/look locks and empty hands; manual repair hotkey (Ctrl+End)
- Cancel-on-damage now runs after the hit and only closes the heal when the hit downs the player (no weapon re-equip racing Fika's empty hands)
- Continuous healing stops while Fika has the player downed
- Docs: Fika human teammates are revived by Fika itself; the defibrillator is not involved

## 1.0.1
- Fix defibrillator revive in Fika without an EFT party (`ObservedPlayer` humans count as allies)
- Find Fika downed ragdolls via `ReviveInteractable` on registered players (not only `AllAlivePlayersList`)
- Call Fika `GetActions` before `StartRevive` so the revive channel starts

## 1.0.0
- Initial unified release for SPT 4.0.13 (Auto Med Hotkeys + Defib Ally Revive + Med Rebalance)

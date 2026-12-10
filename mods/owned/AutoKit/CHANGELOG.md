# Changelog

## 0.3.0
- **Redesign: a fixed kit for a fixed price (200 000 ₽)** instead of planning, buying and assembling
  from what the player owns. The kit is a snapshot of a worn loadout in `config.json` (`Kit`):
  every item with its slot or grid cell, stack size, fire mode and NVG state; it is handed out new
  (full durability and med resource). Default: the user's MDR / Zhuk 6a / MPPV / Bastion + GPNVG-18
  loadout
- One inventory operation (`AutoKitPreset`): everything worn (except the pockets item, the special
  slots and the secure container) and the pocket contents go to the stash with their ids,
  insurance and found-in-raid status kept; the money is taken; the kit is put on. The client
  applies it like a trader purchase, then moves the kit's pocket items from the stash into their
  pocket cells (the game cannot create new items inside the pockets)
- Money and stash space for everything taken off are checked first; if something does not fit,
  the error names it and nothing is changed or charged
- Confirmation window with price and contents (F12 `Confirm`)
- The 0.2.0 planner is kept outside the repo for reference

## 0.2.0
- Fix: items in the stash or on the sorting table were reported "not found" (the game's
  `InventoryController.TryFindItem` only searches the equipment), so Auto Kit stopped right after
  planning whenever it picked a weapon or gear from the stash
- Logging as a setting: client F12 `Logging` = Off / Steps / Verbose (replaces `Debug`), server
  `config.json` `Logging` = Off / Plan / Verbose; on a stop the last server plan is logged

- Fix: spare magazines that did not fit the rig or pockets (e.g. 2x2 drums with a belt rig) were
  silently moved to a container in the stash while the step reported success; the next run then
  stopped with "no room". Items are now placed only where a free spot was found (rig → pockets →
  backpack), and the ammo pack only into the backpack
- Magazines: compact ones (`MaxMagazineCells`) are preferred for owned magazines too: owned compact
  → bought compact → owned oversized → bought oversized; the magazine already in the weapon stays

## 0.1.0
- Initial version for SPT 4.1.6 (untested in game)
- "Автосбор" stash button next to Insurance Control's "insure all" (or above the vest slot)
- Server planner: weapon, best armor (body armor + rig or armored rig), 4 magazines, best ammo with penetration ≥ 10, ammo pack, 2 grenades, surgical kit / hemostatic / bandage, backpack
- Buys what is missing from traders and the flea market (cheapest first), money checked per currency before the first purchase
- Repairs weapon, armor, plates and helmet at the trader with the best repair quality
- Stops at the first error with the failed step named

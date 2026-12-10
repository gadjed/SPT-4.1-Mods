# Auto Kit

**SPT 4.1.x only** (built against 4.1.6)

Server + client mod: an **Auto Kit** button in the stash that gets the character ready for a raid in one click.

[License: MIT](LICENSE) · [Українською](README.uk.md)

> **Status: 0.1.0, untested in game.** Try it on a profile you can afford to experiment with.

## What the button does

1. **Weapon.** Uses the primary weapon in the character's hands. With empty hands it takes a stash weapon (detachable magazines, fully assembled) that is missing the fewest magazines and rounds. Weapons are never bought.
2. **Armor.** The best available protection: owned, from traders or from the flea market. Higher class wins; owned gear wins ties. A body armor gets a non-armored chest rig; an armored rig is used alone when its class is higher than the best body armor.
3. **Magazines.** 4 magazines for the weapon (the one already in it counts). Owned ones first, the rest are bought (largest that fit 1×2 first).
4. **Ammo.** Only rounds with penetration ≥ 10. Owned rounds win; otherwise the highest-penetration round that can be bought. All magazines are loaded with it, magazines holding other rounds are emptied into the stash first, and a pack of 60 loose rounds goes into the backpack.
5. **Grenades.** 2 from the stash, otherwise the cheapest ones on offer.
6. **Meds.** A surgical kit, a heavy-bleeding hemostatic and a bandage: the best owned one in each group, otherwise the best one that can be bought.
7. **Backpack.** The equipped one, else an empty one from the stash, else the cheapest on offer.
8. **Repair.** Weapon, armor (plates and inserts included) and the equipped helmet below 95% of their current maximum are repaired by the trader with the best repair quality, then the cheapest.
9. Everything missing is bought from traders or the flea market, whichever is cheaper.

### Safety

- The server only **plans**; every purchase, move and repair is a normal game operation sent by the client, so the inventory screen stays in sync.
- Before anything is bought, the plan checks the money for all purchases and repairs together (per currency).
- After buying, the server plans again and everything must now be in the stash.
- **The first error stops the run** and shows which step failed. There is no rollback: anything already bought stays in the stash.
- Not available in raid.

## Install

```text
BepInEx/plugins/AutoKit.Client.dll
SPT_Runtime/user/mods/AutoKit/AutoKit.dll
SPT_Runtime/user/mods/AutoKit/config.json
```

Both parts are required. Restart the server and the game.

## Server config (`config.json`)

| Key | Default | Meaning |
|-----|---------|---------|
| `Magazines` | `4` | Magazines including the one in the weapon |
| `MinPenetration` | `10` | Rounds below this penetration are never used |
| `AmmoPackSize` | `60` | Loose rounds put in the backpack |
| `Grenades` | `2` | Grenades |
| `MaxMagazineCells` | `2` | Bought magazines bigger than this are a last resort |
| `UseFlea` | `true` | Buy on the flea market as well as from traders |
| `RepairThreshold` | `0.95` | Repair below this share of current max durability |
| `ExcludedTraders` | `[]` | Trader ids never used |
| `Locale` | `ru` | Language of item names in messages |
| `Debug` | `false` | Log every plan to the server console |

Fence is never used.

## Client config (F12)

`BepInEx/config/gadjed.autokit.cfg`

| Section | Key | Default |
|---------|-----|---------|
| 1. General | Enabled | `true` |
| 1. General | ButtonLabel | `Автосбор` |
| 2. Button | Placement | `RightOfInsureAll` (`BelowInsureAll`, `LeftOfInsureAll`) |
| 2. Button | Width / Height / FontSize | `140` / `24` / `14` |
| 2. Button | Gap | `6` |
| 3. Debug | Debug | `false` |

The button sits next to [Insurance Control](https://github.com/gadjed/Insurance-refund-SPT-mod)'s "insure all" button; without that mod it goes above the tactical vest slot.

## Build

Copy the reference DLLs listed in `Client/References/README.md`, then:

```bash
dotnet build Server/AutoKit.csproj -c Release
dotnet build Client/AutoKit.Client.csproj -c Release
```

Output goes to `Build/`.

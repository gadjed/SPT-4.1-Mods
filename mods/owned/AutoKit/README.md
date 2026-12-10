# Auto Kit

**SPT 4.1.x only** (built against 4.1.6)

Server + client mod: an **Auto Kit** button in the stash that hands out a fixed raid kit for a fixed price in one click.

[License: MIT](LICENSE) · [Українською](README.uk.md)

> **Status: 0.3.0, fixed kit; being tested in game.**

## The kit (default, 200 000 ₽)

A snapshot of a worn loadout, handed out new (full durability, full med resource):

| Part | Item |
|------|------|
| Weapon | Desert Tech MDR 5.56 (ALX 16 handguard, 20" barrel, ADAR muzzle), Razor HD Gen.2 on an NF 30mm mount, X400U light, PMAG D60 with M995 |
| Body armor | BNTI Zhuk (EMR), 6a: four class 6 plates |
| Rig | Velocity Systems MPPV: 4× PMAG D60 with M995, 2× RGO, 2× 100 M995 |
| Helmet | DA Bastion + GPNVG-18 (flipped up) |
| Headset | Peltor ComTac VI |
| Backpack | Camelbak Tri-Zip (empty) |
| Armband | Alpha |
| Pockets | army bandage, Salewa, CALOK-B |

Special slots and the secure container are never touched.

## What the button does

1. Asks the server for the kit's price and contents and checks that you have the roubles.
2. Shows a confirmation with the price and the contents (can be turned off).
3. Sends **one inventory operation**. In it the server:
   - takes off **everything worn** (weapons, helmet, headset, face cover, eyewear, armor, rig,
     backpack, armband) and **the pocket contents** into the stash. The items keep their ids,
     insurance and found-in-raid status. Special slots and the secure container stay as they are;
   - takes the money;
   - puts the kit on, exactly as laid out in the config.
   
   The game applies the response itself, like a trader purchase.
4. Moves the kit's pocket items into their pocket cells (the game cannot create new items inside
   the pockets, so they arrive in the stash first).

Before anything changes the server checks the money and the stash space for everything that is
taken off. If something does not fit, the error names it and nothing is changed or charged.
Not available in raid.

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
| `Price` | `200000` | Price in roubles |
| `Kit` | the loadout above | One entry per item (see below) |
| `Logging` | `Kit` | `Off`, `Kit` (one line per kit handed out or refused), `Verbose` (every item of the kit) |

A `Kit` entry:

| Field | Meaning |
|-------|---------|
| `Id` | Local label, unique in the list (the kit gets fresh item ids every time) |
| `Tpl` | Template id from `SPT_Data/database/templates/items.json` |
| `Parent` | `equipment` (an equipment slot), `pockets` (a pocket cell) or the `Id` of another entry |
| `Slot` | Equipment slot, mod slot, grid name (`pocket1`…`pocket4` for pockets), or `cartridges` for rounds in a magazine |
| `X`, `Y`, `R` | Position in a grid; `R` is `Horizontal` or `Vertical` |
| `Count` | Stack size (rounds in a magazine, loose rounds) |
| `FireMode` | e.g. `single`, `fullauto` |
| `On` | Togglable state, e.g. night vision down (`true`) or up (`false`) |

Supported equipment slots: FirstPrimaryWeapon, SecondPrimaryWeapon, Holster, Scabbard, Headwear,
Earpiece, FaceCover, Eyewear, ArmorVest, TacticalVest, Backpack, ArmBand.

At start the server builds the kit once and logs it (`[AutoKit] Loaded: fixed kit for …`). Every
child is checked against its parent's slot filter or grid list; a broken config is logged as an
error and the button reports it instead of charging.

## Client config (F12)

`BepInEx/config/gadjed.autokit.cfg`

| Section | Key | Default |
|---------|-----|---------|
| 1. General | Enabled | `true` |
| 1. General | ButtonLabel | `Автосбор` |
| 1. General | Confirm | `true` — ask before buying |
| 2. Button | Placement | `RightOfInsureAll` (`BelowInsureAll`, `LeftOfInsureAll`) |
| 2. Button | Width / Height / FontSize | `140` / `24` / `14` |
| 2. Button | Gap | `6` |
| 3. Logging | Logging | `Steps` (`Off`, `Verbose`) |

The button sits next to [Insurance Control](https://github.com/gadjed/Insurance-refund-SPT-mod)'s "insure all" button; without that mod it goes above the tactical vest slot.

## Logging

- **Client** (F12 → Auto Kit → *3. Logging*), written to `BepInEx/LogOutput.log`: `Off` (errors
  only), `Steps` (default: request, confirmation, operation, result), `Verbose` (also the kit's
  price and contents as the server sent them).
- **Server** (`config.json` → `Logging`), written to the SPT server console/log: `Off`, `Kit`
  (default), `Verbose`.

For a bug report send both `BepInEx/LogOutput.log` and the server log
(`SPT_Runtime/user/logs/spt/`), with `Verbose` on both sides.

## Build

Copy the reference DLLs listed in `Client/References/README.md`, then:

```bash
dotnet build Server/AutoKit.csproj -c Release
dotnet build Client/AutoKit.Client.csproj -c Release
```

Output goes to `Build/`.

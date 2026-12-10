# Med Suite

Unified medical toolkit for **SPT 4.1.6** — merges Auto Med Hotkeys, Defib Ally Revive, and Med Rebalance into one client+server mod with **F12** (ConfigurationManager) controls.

**GUID:** `gadjed.medsuite` · **Version:** 1.3.0 · **Author:** gadjed

## Features

| Module | What it does |
|--------|----------------|
| **Auto Med Hotkeys** | Auto-binds medkits / bleed-stoppers / bandages to quick slots **4 / 5 / 6** |
| **Defib Ally Revive** | Downs GroupId **AI** allies instead of killing them; revive with a Portable defibrillator on a quick slot |
| **Revive Safety** | Fika co-op: after a revive, repairs leftover invulnerability, movement locks and empty hands; manual repair hotkey |

Reviving a **human** teammate in Fika co-op is done by Fika itself, not by this mod. See
[Reviving a friend in Fika co-op](#reviving-a-friend-in-fika-co-op).
| **Continuous Healing** | Multi-limb heal continue, scratch top-ups, cancel-on-damage |
| **Server rebalance** | Shortens surgery/splint `MedUseTime`; sets defibrillator resource to 1/1 for UI |

## Install

Extract into the SPT **game root** (no extra wrapper folder):

```text
BepInEx/plugins/MedSuite.Client.dll
SPT_Runtime/user/mods/MedSuite/MedSuite.dll
SPT_Runtime/user/mods/MedSuite/config.json
```

Remove the old standalone mods if present:

- `AutoMedHotkeys`
- `DefibAllyRevive` (client + server)
- `MedRebalance` / `MedRebalance.Client`

Incompatible with Lacyway Continuous Healing (`com.lacyway.ch`).

## Config (F12)

Press **F12** (ConfigurationManager) → **Med Suite**. Each module has an **Enabled** toggle.

### 1. Auto Med Hotkeys

| Key | Default | Description |
|-----|---------|-------------|
| Enabled | true | Bind meds to slots 4/5/6 |
| OverwriteExisting | true | Replace non-matching items on those slots |
| Debug | false | Verbose bind logs |

### 2. Defib Ally Revive

| Key | Default | Description |
|-----|---------|-------------|
| Enabled | true | AI ally downed + defibrillator revive |
| ReviveRange | 3.5 | Max revive distance (m) |
| ReviveTime | 5 | Channel time (s) |
| BleedoutTime | 90 | Seconds until permanent death (`0` = no timer) |
| RequireSameGroup | true | Same `GroupId` only |
| AllowSameSide | false | Also same USEC/BEAR |
| ConsumeDefibrillator | true | Spend 1/1 charge and remove defib after success |
| FullHealOnRevive | true | Full heal vs minimal vital restore (AI ally revive) |
| Debug | false | Verbose logs |

> This module only handles **AI** allies. Human Fika teammates are never downed or revived by
> MedSuite; that is Fika's own revive (below).

### 3–5. Continuous Healing / Interrupt / Scratch Heal

| Key | Default | Description |
|-----|---------|-------------|
| Continuous Healing → Enabled | true | Continue across limbs |
| Heal Limbs | true | Also surgery/splints |
| Heal Delay | 0 | Seconds between limbs |
| Reset Animations | true | Fresh anim between limbs |
| Cancel On Damage | true | Abort heal + restore weapon |
| Scratch Heal → Enabled | true | Top up lightly damaged limbs |
| Heal Amount | 2.5 | HP per scratch limb |
| Max Missing HP | 8 | Scratch threshold |

### 6. Revive Safety (Fika)

| Key | Default | Description |
|-----|---------|-------------|
| Enabled | true | After a Fika revive, re-check (≈1.5 / 3.5 / 5.5 s) and repair invulnerability, movement/look locks and empty hands |
| Repair Hotkey | Ctrl+End | Manual full repair, including a hands reset to the last weapon |
| Full Restore On Revive | true | After a Fika revive: all body parts restored (blacked ones too), bleeds/fractures/other negative effects removed, energy and hydration filled to max |

While Fika keeps you downed, MedSuite stops any running heal and no longer re-equips a weapon on
damage, so it cannot fight Fika's switch to empty hands.

Settings are also in `BepInEx/config/gadjed.medsuite.cfg`.

## Reviving a friend in Fika co-op

Fika 4.1 has its own revive system for human players. It needs **no item** (no defibrillator)
and it is the only way human teammates are revived; MedSuite does not duplicate it.

### Turn it on (host server)

The setting lives on the host, in
`SPT_Runtime/user/mods/fika-server/assets/configs/fika.jsonc`, and is sent to every client.
It is **off by default**:

```jsonc
"reviveConfig": {
  "enabled": true,        // false = players die as usual
  "headshotKills": false, // true = a headshot kills instantly
  "grenadesKills": false, // true = a grenade kills instantly
  "allowLooting": false,  // true = a downed player can be searched
  "maxRevives": 0,        // downs per raid; 0 = unlimited
  "bleedoutTime": 60,     // seconds before a downed player dies
  "reviveTime": 5         // seconds the reviver must stand still
}
```

Restart the SPT server after editing; the file is read only at start.

### In the raid

- **Lethal damage downs you** instead of killing you: prone, cannot move or shoot, hands empty,
  no further damage, bleeds removed, head and thorax restored. A bleed-out timer is shown.
- **To revive**, look at the downed friend and choose **Revive** (Fika's interaction). Stand still
  until the bar finishes (`reviveTime`). The friend gets up. Fika alone only raises energy and
  hydration to 20 and leaves other wounds; with MedSuite's **Full Restore On Revive** (on by
  default) the revived player is fully healed and gets full energy and hydration ~1.5 s later.
- **Give up** while downed: hold **End** (F12 → Fika → *Coop | Revival*).
- You are only downed when **at least two humans** are in the raid and not all of them are down.
  Solo, or when everyone is down, death is normal. **Bots** are never downed by Fika.

### What MedSuite adds

- **Full Restore On Revive:** ~1.5 s after a Fika revive, full health on every body part, no
  negative effects, energy and hydration at maximum. Runs on the revived player's own client
  (both players need MedSuite), only after a real down.
- **Revive Safety:** after a Fika revive it re-checks that you are not left invulnerable, frozen
  or with empty hands, and fixes it. **Ctrl+End** repairs it manually.
- While you are downed, MedSuite stops any running heal so it does not fight Fika.

## Server config (`config.json`)

Requires a **server restart** (not F12):

```json
{
  "UseTimeSeconds": 5,
  "FixDefibrillatorResource": true,
  "Items": {
    "Immobilizing splint": true,
    "Aluminum splint": true,
    "CMS surgical kit": true,
    "Surv12 field surgical kit": true
  }
}
```

## Build

```bash
dotnet build Server/MedSuite.csproj -c Release
dotnet build Client/MedSuite.Client.csproj -c Release
bash scripts/package-release.sh
```

Forge-ready zip layout: `BepInEx/...` + `SPT_Runtime/...` at archive root.

## License

MIT

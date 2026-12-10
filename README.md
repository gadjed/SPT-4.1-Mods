# SPT 4.1 Mods

Source monorepo for gadjed's SPT mods. **Target: SPT 4.1.x only** (built and tested against **SPT 4.1.6**).
SPT 4.0.x and the old 4.0.13 ModPack / installer are no longer supported; their history is kept in git
and in the old GitHub releases.

## Layout

```
mods/
├── owned/   # original mods (each also has a standalone repo)
└── forks/   # maintained forks of upstream mods (not yet ported to 4.1)
mods_files/forks/  # last 4.0.13 release zips of the forks
```

## Owned mods (`mods/owned/`)

| Folder | What it does | Side | Standalone repo |
|--------|--------------|------|-----------------|
| `AutoKit` | "Автосбор" stash button: best armor, 4 loaded magazines, ammo pen ≥ 10, grenades, meds, backpack; buys what is missing (traders + flea) and repairs worn gear | server + client | [gadjed/Auto-kit-SPT-mod](https://github.com/gadjed/Auto-kit-SPT-mod) |
| `FastTaxi` | Shorter paid car/taxi extract wait | server | [gadjed/FastTaxi-SPT-mod](https://github.com/gadjed/FastTaxi-SPT-mod) |
| `IcebreakerTweaks` | Free crossing to Icebreaker (no 500,000-rouble / Sudak-Tudak fare) | client | — (monorepo only) |
| `InsuranceControl` | Insurance return time / chance, full magazine & container returns + "Insure All" stash button | server + client | [gadjed/Insurance-refund-SPT-mod](https://github.com/gadjed/Insurance-refund-SPT-mod) |
| `MedSuite` | Auto med hotkeys, continuous healing, cancel-on-damage, defib revive for AI allies, Fika revive safety, surgery/splint rebalance | server + client | [gadjed/MedSuite-SPT-mod](https://github.com/gadjed/MedSuite-SPT-mod) |
| `ModInventory` | Co-op mod sync: host API + one-file friend updater `SPT-CoopUpdater.cmd` (progress bars, launcher setup) | server + friend script | [gadjed/ModInventory-SPT-mod](https://github.com/gadjed/ModInventory-SPT-mod) |
| `PackItems` | Stash context menu: pack matching loose items into a case | client | [gadjed/Pack-items-SPT-mod](https://github.com/gadjed/Pack-items-SPT-mod) |
| `QuickSearch` | Faster container / corpse search | client | [gadjed/Quick-search-SPT-mod](https://github.com/gadjed/Quick-search-SPT-mod) |
| `ScavPopulation` | Scav reinforcement waves and PMC squads (1–4) across the whole raid; skips Icebreaker, Terminal, Labyrinth, Labs; optional in-raid "PMC / Bots" counter | server + client | [gadjed/Scav-population-SPT-mod](https://github.com/gadjed/Scav-population-SPT-mod) |

### Mod pack for SPT 4.1.6

GitHub releases `v2.x` of this repo contain **SPT-4.1.6-ModPack-<version>.zip**: every owned mod
above except `AutoKit` (not yet tested in game), built against SPT 4.1.6. Extract it into the SPT
game root (the folder with `SPT_Runtime/` and `BepInEx/`) and restart the server.

This is the set tested together on a Fika co-op server (with Fika revive enabled in
`fika.jsonc`). Each owned mod with a standalone repo also has its own release there.

### SPT 4.1 install paths

- Server mods: `SPT_Runtime/user/mods/<Mod>/` (in 4.1 the server lives in `SPT_Runtime`, not `SPT`)
- Client plugins: `BepInEx/plugins/`

### Building

- Server projects: `net10.0`, NuGet `SPTushonka.Common` / `.DI` / `.Server.Core` (+ `.Server.Web`, `.Reflection` where used) **4.1.6**.
  Namespaces stay `SPTarkov.*`.
- Client projects: `netstandard2.1` against the **deobfuscated** 4.1.6 `Assembly-CSharp.dll` (no hollowed / publicized stand-in).
  Copy the DLLs listed in each mod's `References/README.md` from an SPT 4.1.6 install.
- `dotnet build -c Release` writes ready-to-copy files to the mod's `Build/` folder.

## Forks (`mods/forks/`)

Not ported yet — still the 4.0.13 sources.

| Folder | Notes | Source |
|--------|-------|--------|
| `SAIN` | SAIN StealthEngage | [gadjed/SAIN-StealthEngage-SPT-mod](https://github.com/gadjed/SAIN-StealthEngage-SPT-mod) |
| `SPTQuestingBots` | QuestingBots Continuous. Its population part is replaced on 4.1 by `ScavPopulation` | [gadjed/QuestingBots-Continuous-SPT-mod](https://github.com/gadjed/QuestingBots-Continuous-SPT-mod) |
| `Saria-4.x.x` | Saria Trader 2.0 | [gadjed/SariaTrader2.0-SPT-mod](https://github.com/gadjed/SariaTrader2.0-SPT-mod) |
| `SPT-Waypoints` | Waypoints local fork base | [DrakiaXYZ/SPT-Waypoints](https://github.com/DrakiaXYZ/SPT-Waypoints) |

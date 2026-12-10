# Scav Population

**SPT 4.1.6** · server mod + optional client overlay · Fika co-op safe (the host server decides the waves)

Keeps raids populated after the early wave dump: scav reinforcement waves and PMC squads (1–4)
are added across the whole raid, not only the first 10–15 minutes.

**GUID:** `gadjed.scavpopulation` · **Version:** 1.1.0 · **Author:** gadjed · [License: MIT](LICENSE)

## Features

- Adds scav reinforcement waves on a repeating pulse until shortly before extract time
- Adds **PMC squads of 1–4** (BEAR/USEC) on the same pulse
- Additive to the map's own waves (does not wipe the original spawn table)
- Optional client overlay: **"PMC: X  |  Bots: Y"** (alive PMC bots / all alive AI) in the
  top-left corner during a raid. Works on Fika clients too (counts the host's bots)
- Leaves story/scripted maps alone: **Icebreaker, Terminal, Labyrinth** (and Labs, Hideout) are
  skipped by default, so their authored waves, cutscenes and triggers stay exactly as the map mod
  made them

## Install

Copy into the SPT **game root** and restart the SPT server:

```text
SPT_Runtime/user/mods/ScavPopulation/ScavPopulation.dll
SPT_Runtime/user/mods/ScavPopulation/config.json
```

For the in-raid counter, also copy the client plugin (every player who wants to see it):

```text
BepInEx/plugins/ScavPopulation.Client.dll
```

The population itself needs nothing on the clients.

The server log shows a line per map and a summary:

```text
[ScavPopulation] bigmap: +N scav wave(s), +M PMC squad(s) across X pulse(s) (raid Ns).
[ScavPopulation] Ready on N map(s): ...
```

With `"Debug": true` the log also lists every skipped map.

## Config

Edit `SPT_Runtime/user/mods/ScavPopulation/config.json` (server restart required):

```json
{
  "Enabled": true,
  "Debug": false,
  "StartAfterSeconds": 180,
  "ReinforcementIntervalSeconds": 180,
  "ScavEnabled": true,
  "ScavSlotsMin": 2,
  "ScavSlotsMax": 4,
  "ScavWavesPerInterval": 2,
  "ScavDifficulty": "normal",
  "PmcEnabled": true,
  "PmcSquadMinSize": 1,
  "PmcSquadMaxSize": 4,
  "PmcSquadsPerInterval": 1,
  "PmcDifficulty": "normal",
  "ExtendBotStop": true,
  "SkipMaps": ["laboratory", "labyrinth", "hideout", "icebreaker", "terminal"]
}
```

| Key | Description |
|-----|-------------|
| `StartAfterSeconds` | Delay before reinforcement pulses begin (default `180`) |
| `ReinforcementIntervalSeconds` | Time between pulses (default `180`) |
| `ScavSlotsMin` / `ScavSlotsMax` | Scavs per reinforcement wave |
| `ScavWavesPerInterval` | How many scav waves each pulse adds |
| `PmcSquadMinSize` / `PmcSquadMaxSize` | PMC squad size (clamped 1–4) |
| `PmcSquadsPerInterval` | PMC squads added each pulse |
| `ExtendBotStop` | Extends the map bot-stop window toward raid end |
| `SkipMaps` | Maps to leave untouched. Matched against the location key, its `Id` and its `Name`, so modded maps (e.g. `icebreaker`) work |

The mod runs after every other mod has loaded (`OnLoadOrder.PostLoad + 1`), so maps added by
other mods are already registered when `SkipMaps` is checked.

## Overlay (F12 → Scav Population Overlay)

| Setting | Default | Description |
|---|---|---|
| Show Bot Population Overlay | true | Show `PMC: X  \|  Bots: Y` in the top-left corner during a raid |
| Font Size | 16 | Text size (10–36) |

PMC = alive AI on the USEC/BEAR side; Bots = every alive AI (scavs, PMCs, bosses, raiders...).
Human players are not counted.

## Compatibility

- Additive with vanilla SPT waves; the server's alive-bot cap still applies
- Other spawn overhauls (ABPS, Pulse, Questing Bots spawning, MoreBots, etc.) may **stack**
  population: lower this mod's intervals / slots if raids get too crowded
- The 4.0.13 version had an optional client plugin that teleported AFK bots near the player. It
  is not part of the 4.1 version (the 4.1 client plugin is only the counter overlay)

## Build from source

Requires the **.NET 10** SDK.

```bash
dotnet build Server/ScavPopulation.csproj -c Release
dotnet build Client/ScavPopulation.Client.csproj -c Release
```

The client needs two game DLLs in `Client/References/` (see the README there). Output lands in
`Build/SPT_Runtime/user/mods/ScavPopulation/` and `Build/BepInEx/plugins/`.

## License

MIT — see [LICENSE](LICENSE).

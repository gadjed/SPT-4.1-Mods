# Changelog

## 1.1.0
- Ported to SPT 4.1.6 (.NET 10, `IModMetadata`, `LocationTable`)
- The AFK-bot relocator client plugin is dropped
- New client plugin `ScavPopulation.Client.dll`: in-raid "PMC: X  |  Bots: Y" overlay (from the QuestingBots Continuous fork), Fika-aware
- Runs at `OnLoadOrder.PostLoad + 1`, after map mods have registered their locations
- `SkipMaps` also matches a location's `Id` and `Name`; Icebreaker and Terminal added to the default list (with Labyrinth, Labs, Hideout)

## 1.0.0
- SPT 4.0.13: scav reinforcement waves and PMC squads across the whole raid; optional AFK-bot relocator client

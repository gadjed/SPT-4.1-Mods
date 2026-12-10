# Icebreaker Tweaks

**SPT 4.1.6** · client-only (BepInEx) · small fixes on top of
[Manimal's Icebreaker](https://forge.sp-tarkov.com/mod/2866/manimals-icebreaker-backportbeta).

**GUID:** `gadjed.icebreakertweaks` · **Version:** 1.0.0 · **Author:** gadjed · [License: MIT](LICENSE)

## Features

| Setting (F12 → Icebreaker Tweaks) | Default | What it does |
|---|---|---|
| 1. Crossing → Free Crossing | true | Travel to Icebreaker without paying the smugglers. Icebreaker 4.1 hard-codes the fare (500,000 roubles, 250,000 after its quest, or a Sudak-Tudak kit) with no config option; with this on, the raid can start without money and nothing is taken — neither roubles nor the kit |

Icebreaker itself is still required. The plugin patches Icebreaker by type name: if Icebreaker
is missing or renamed its classes, the log says so and nothing is changed.

### Related Icebreaker setting

The helicopter exfil fare is a normal Icebreaker setting, no plugin needed:
`BepInEx/config/com.manimal.icebreaker.cfg` → `HeliExfilCost = 0` for a free ride.

## Install

Copy `BepInEx/plugins/IcebreakerTweaks.dll` into the game folder. In Fika co-op every player
pays their own fare, so every player needs the plugin.

## Build

```bash
dotnet build Client/IcebreakerTweaks.csproj -c Release
```

Output: `Build/BepInEx/plugins/IcebreakerTweaks.dll`.

## License

MIT — see [LICENSE](LICENSE).

# SPT 4.1 Mods

Монорепозиторій з вихідним кодом модів gadjed для SPT. **Ціль: лише SPT 4.1.x** (зібрано й перевірено на **SPT 4.1.6**).
SPT 4.0.x і старий ModPack / інсталятор 4.0.13 більше не підтримуються; їхня історія лишається в git
і в старих релізах на GitHub.

## Структура

```
mods/
├── owned/   # власні моди (у кожного є й окремий репозиторій)
└── forks/   # форки сторонніх модів (ще не перенесені на 4.1)
mods_files/forks/  # останні архіви форків для 4.0.13
```

## Власні моди (`mods/owned/`)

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

### Збірка модів для SPT 4.1.6

У GitHub-релізах `v2.x` цього репозиторію лежить **SPT-4.1.6-ModPack-<версія>.zip**: усі власні
моди з таблиці вище, крім `AutoKit` (ще не перевірений у грі), зібрані під SPT 4.1.6. Розпакуйте
його в корінь SPT (папка з `SPT_Runtime/` і `BepInEx/`) і перезапустіть сервер.

Це набір, перевірений разом на кооп-сервері Fika (з увімкненим воскресінням Fika в `fika.jsonc`).
Кожен власний мод з окремим репозиторієм має там і власний реліз.

### Шляхи встановлення в SPT 4.1

- Серверні моди: `SPT_Runtime/user/mods/<Mod>/` (у 4.1 сервер лежить у `SPT_Runtime`, а не в `SPT`)
- Клієнтські плагіни: `BepInEx/plugins/`

### Збірка

- Серверні проєкти: `net10.0`, NuGet `SPTushonka.Common` / `.DI` / `.Server.Core` (+ `.Server.Web`, `.Reflection`, де потрібно) **4.1.6**.
  Простори імен лишаються `SPTarkov.*`.
- Клієнтські проєкти: `netstandard2.1` проти **деобфускованого** `Assembly-CSharp.dll` 4.1.6 (hollowed / publicized не потрібен).
  DLL зі списку в `References/README.md` кожного мода беруться з встановленої SPT 4.1.6.
- `dotnet build -c Release` складає готові файли в папку `Build/` мода.

## Форки (`mods/forks/`)

Ще не перенесені — це досі код для 4.0.13.

| Folder | Notes | Source |
|--------|-------|--------|
| `SAIN` | SAIN StealthEngage | [gadjed/SAIN-StealthEngage-SPT-mod](https://github.com/gadjed/SAIN-StealthEngage-SPT-mod) |
| `SPTQuestingBots` | QuestingBots Continuous. Its population part is replaced on 4.1 by `ScavPopulation` | [gadjed/QuestingBots-Continuous-SPT-mod](https://github.com/gadjed/QuestingBots-Continuous-SPT-mod) |
| `Saria-4.x.x` | Saria Trader 2.0 | [gadjed/SariaTrader2.0-SPT-mod](https://github.com/gadjed/SariaTrader2.0-SPT-mod) |
| `SPT-Waypoints` | Waypoints local fork base | [DrakiaXYZ/SPT-Waypoints](https://github.com/DrakiaXYZ/SPT-Waypoints) |

# Insurance Control

**Сумісність: лише SPT 4.1.x** (зібрано під 4.1.6)

Об’єднаний **server + client** мод: правила повернення страховки на сервері + кнопка **«Застраховать все»** на клієнті (колишній Insure All Prapor).

## Встановлення

```text
SPT_Runtime/user/mods/InsuranceControl/InsuranceControl.dll
SPT_Runtime/user/mods/InsuranceControl/config.json
BepInEx/plugins/InsuranceControl.Client.dll
```

Видаліть старий `BepInEx/plugins/InsureAllPrapor.dll`, якщо був.

## F12 (клієнт)

Увімкнення кнопки, текст, страховщик (Прапор / Терапевт), розмір і позиція кнопки, debug-лог.

## Сервер

`config.json` біля DLL — час повернення, шанс втрати, вміст магазинів/сумок (не в F12).

Деталі англійською: [README.md](README.md).

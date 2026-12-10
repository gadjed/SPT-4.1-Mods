# References

Copy these DLLs from an **SPT 4.1.6** install into this folder before building.
The 4.1 client `Assembly-CSharp.dll` is deobfuscated, so the game's own file is used directly
(no hollowed / publicized stand-in is needed).

| File | Source (SPT root) |
|------|--------|
| `Assembly-CSharp.dll` | `EscapeFromTarkov_Data/Managed/` |
| `Comfort.dll` | `EscapeFromTarkov_Data/Managed/` |
| `spt-reflection.dll` | `BepInEx/plugins/spt/` |
| `spt-common.dll` | `BepInEx/plugins/spt/` |
| `Sirenix.Serialization.dll` | `EscapeFromTarkov_Data/Managed/` |
| `ItemComponent.Types.dll` | `EscapeFromTarkov_Data/Managed/` |

BepInEx / Harmony / UnityEngine come from NuGet (`BepInEx.Core`, `UnityEngine.Modules`).

This folder is gitignored except for this README.

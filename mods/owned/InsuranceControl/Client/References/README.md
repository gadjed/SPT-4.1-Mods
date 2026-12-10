# References

Copy these DLLs from an **SPT 4.1.6** install into this folder before building.
The 4.1 client `Assembly-CSharp.dll` is deobfuscated, so the game's own file is used directly
(no hollowed / publicized stand-in is needed).

| File | Source (SPT root) |
|------|--------|
| `0Harmony.dll` | `BepInEx/core/` |
| `BepInEx.dll` | `BepInEx/core/` |
| `Assembly-CSharp.dll` | `EscapeFromTarkov_Data/Managed/` |
| `Comfort.dll` | `EscapeFromTarkov_Data/Managed/` |
| `Sirenix.Serialization.dll` | `EscapeFromTarkov_Data/Managed/` |
| `spt-reflection.dll` | `BepInEx/plugins/spt/` |
| `UnityEngine.dll` | `EscapeFromTarkov_Data/Managed/` |
| `UnityEngine.CoreModule.dll` | `EscapeFromTarkov_Data/Managed/` |
| `UnityEngine.UI.dll` | `EscapeFromTarkov_Data/Managed/` |

This folder is gitignored except for this README.

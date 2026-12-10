# Changelog

## 0.2.0

- SPT 4.1.x only (built against 4.1.6, `net10.0`, `SPTushonka.*` packages)
- Game root resolved from the 4.1 `SPT_Runtime/user/mods` layout (`SPT.Server.exe` lives in `SPT_Runtime`)
- Default scan roots: `BepInEx/plugins`, `BepInEx/patchers`, `SPT_Runtime/user/mods`

## 0.1.0 — 2026-08-03

- Initial release for **SPT 4.0.13**
- `GET /modinventory/api/manifest` — host mod inventory with per-file `sha256` / size
- `GET /modinventory/api/file?path=` — download allowlisted files from the host game root
- Configurable scan roots; profiles / logs / `.pdb` never served

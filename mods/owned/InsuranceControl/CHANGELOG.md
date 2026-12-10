# Changelog

## 1.2.0

- SPT 4.1.x only (built against 4.1.6): server on `net10.0` / `SPTushonka.*` 4.1.6, client on the deobfuscated 4.1.6 game assembly
- Server patches are enabled directly from the mod assembly — in 4.1.6 `PatchManager` silently skipped them, so magazines/containers came back empty
- Pre-raid snapshot now hooks `LocationLifecycleService.HandlePreRaidInventoryChecks` (also used by Fika)
- Log lines show which method each patch attached to and how many lost insured items the client reported

## 1.1.0

- Merged **Insure All (Prapor)** into Insurance Control as a client+server package
- Client plugin `InsuranceControl.Client.dll` with F12 settings:
  - Enable / label / insurer (Prapor or Therapist)
  - Button offset, gap, size, font size
  - Verbose logging
- Shared GUID `gadjed.insurancerefund` for client + server; marks `gadjed.insureallprapor` incompatible
- Server `config.json`: default `DebugReturnSeconds` set to `0`

## 1.0.2

- Insurance Refund server: content enrichment + pre-raid snapshot

## 1.0.1 / 1.0.0

- Initial Insurance Refund releases

# Rotation One 1.5.09

## Build fix

- Opgelost: `NETSDK1022 Duplicate Content items` bij `RotationOne.Server`.
- `serverconfig.json` gebruikt nu `<Content Update=...>` in plaats van `<Content Include=...>`.
- Dit behoudt `CopyToOutputDirectory` en `CopyToPublishDirectory` zonder het bestand dubbel in het Web SDK-project op te nemen.
- Client en server versie opgehoogd naar 1.5.09.
- EXE-buildscripts verwijzen naar de 1.5.09 handleidingen.
- Bestaande serverconfig, gebruikers, centrale VMP, muziek, traffic en exportdata wijzigen niet.

# Rotation One 1.5.08 — Build Fix

## Opgelost
- `RotationOne.csproj` compileert de broncode onder `RotationOne.Server\` niet langer mee in de WPF-client.
- Daardoor verdwijnen de foutieve client-errors rond `WebApplication`, `HttpContext` en de dubbele `ServerAudioPathMapping1506`.
- `TryAreaEither` op de server gebruikt het `out user`-argument niet langer rechtstreeks in een lambda (CS1628 opgelost).
- Client en server hebben versie 1.5.08.
- De EXE-buildscripts verwijzen naar v1.5.08.

## Build
Gebruik `MAAK_BEIDE_EXE.cmd`. De output komt in `EXE_Publish\Client` en `EXE_Publish\Server`.

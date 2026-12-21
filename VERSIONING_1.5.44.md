# Rotation One 1.5.44 — versiebeheer

De actuele releaseversie wordt voortaan beheerd vanuit de projectbestanden, met `RotationOne.csproj` als bron voor de releasebuilder.

## Nieuwe release maken

1. Pas de versies van `RotationOne.csproj`, `RotationOne.Server/RotationOne.Server.csproj` en `RotationOne.ServerConsole/RotationOne.ServerConsole.csproj` samen aan.
2. Start `CONTROLEER_BUILD_EERST.cmd`.
3. Start `MAAK_RELEASE_SETUP.cmd`.

De CMD/releasebuilder leest de releaseversie uit `RotationOne.csproj`. Een afwijkende handmatige `-Version` wordt geweigerd, zodat installer en binaries niet ongemerkt een ander versienummer kunnen krijgen.

## Niet verwarren met formaat-/protocolversies

`SaveFormatVersion 1.5.29` is een projectformaatcompatibiliteitsmarker. Die hoeft niet bij elke apprelease omhoog. Hetzelfde geldt voor de `X-RotationOne-FastSync` en `X-RotationOne-FastPlaylist` protocolmarkers. Alleen verhogen wanneer het betreffende formaat/protocol zelf incompatibel wijzigt.

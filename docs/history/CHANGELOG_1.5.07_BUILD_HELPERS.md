# Rotation One 1.5.07 - EXE Build Helpers

Toegevoegd:
- `MAAK_CLIENT_EXE.cmd`
- `MAAK_SERVER_EXE.cmd`
- `MAAK_BEIDE_EXE.cmd`
- `EXE_BUILD_HANDLEIDING_1.5.07.txt`

De scripts publiceren Windows x64 self-contained builds. Daardoor hoeft op de doel-pc geen losse .NET 8 Runtime te zijn geinstalleerd. De volledige publishmap moet wel worden gekopieerd omdat de client native BASS-DLL's gebruikt en de server configuratie/Tools naast de EXE nodig heeft.

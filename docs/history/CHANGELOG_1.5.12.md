# Rotation One 1.5.12 – Server Console compile fix

## Opgelost
- `RotationOne.ServerConsole/MainWindow.xaml.cs` importeert nu `System.IO`.
- Hiermee zijn `Path`, `File`, `Directory` en `FileNotFoundException` beschikbaar in de Server Console.
- Versies/buildscripts bijgewerkt naar 1.5.12.
- `MAAK_ALLE_EXE.cmd` blijft Client, Server en Server Console afzonderlijk publiceren en controleert alle drie EXE-bestanden.

## Verwachte build-output
- `EXE_Publish\Client\RotationOne.exe`
- `EXE_Publish\Server\RotationOne.Server.exe`
- `EXE_Publish\Server\Console\RotationOne.ServerConsole.exe`

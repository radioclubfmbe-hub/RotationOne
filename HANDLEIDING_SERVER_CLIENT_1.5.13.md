# Rotation One 1.5.13 – server/client

## Poorten
- **5500**: Rotation One desktopclients / API.
- **5501**: browseromgeving.

Windows Firewall: voer als administrator `Server\Tools\OPEN_ROTATION_ONE_FIREWALL.cmd` uit. Bij een router/cloud-firewall moeten de poorten daar apart worden toegelaten.

## Server Console
Na `MAAK_BEIDE_EXE.cmd` staat de GUI in:
`EXE_Publish\Server\Console\RotationOne.ServerConsole.exe`

De console bewerkt de `serverconfig.json` één map hoger en kan de server starten, stoppen, herstarten, de API testen en de webomgeving openen.

## Fysiek exportpad versus Playout One-pad
`ExportRoot` is waar Rotation One de bestanden werkelijk op de server opslaat.
`PlayoutPathRoot` is wat Rotation One in TPI/M3U schrijft.

Als Playout One op dezelfde server draait:
- ExportRoot = `C:\Rotation One\Export`
- PlayoutPathRoot = `C:\Rotation One\Export`

Als Playout One op een andere LAN/VPN-pc draait, deel de map en gebruik bv.:
- ExportRoot = `C:\Rotation One\Export`
- PlayoutPathRoot = `\\ROTATION-SERVER\RotationOneExport`

Voor andere server-audiomappen gebruik `PlayoutPathMappings`, bv.:
`C:\Rotation One\Music\Uploads => \\ROTATION-SERVER\RotationOneMusic\Uploads`

Een Rotation One-client buiten het netwerk schrijft nooit zijn eigen lokale C:-pad in de playlist.

## Lokale profielen
Iedere combinatie van server + gebruiker krijgt op iedere pc een lokaal profiel onder `%LOCALAPPDATA%\VersuzMusicPlanner\Profiles`.
Daarin staan o.a. cachemap, vensterinstellingen en lokale audio/PFL-profielwaarden. Dit gaat niet in de centrale `.vmp`.

## Sneller laden
Bij het openen vraagt de client eerst de projectrevision. Als de lokale profielcache dezelfde revision heeft, wordt de `.vmp` niet opnieuw gedownload. Alleen een gewijzigd project wordt opnieuw opgehaald.

## Meegeleverde serverconfig voor deze installatie
De package start met:

```json
{
  "Port": 5500,
  "WebPort": 5501,
  "WebUiEnabled": true,
  "BindAddress": "0.0.0.0",
  "ProjectPath": "C:\\Users\\Administrator\\Desktop\\testttt22.vmp",
  "DataFolder": "C:\\Rotation One\\ServerData",
  "BackupFolder": "C:\\Rotation One\\ServerData\\Backups",
  "AllowedAudioRoots": [
    "C:\\RotationOne\\export\\songs",
    "C:\\Rotation One\\Music\\Uploads"
  ],
  "AudioPathMappings": [],
  "FileNameRecoveryEnabled": true,
  "AllowedDatabaseRoots": ["C:\\Rotation One\\Data"],
  "LockTimeoutSeconds": 600,
  "TokenLifetimeHours": 12,
  "UploadAudioRoot": "C:\\Rotation One\\Music\\Uploads",
  "TrafficRoot": "C:\\Rotation One\\Traffic",
  "ExportRoot": "C:\\Rotation One\\Export",
  "PlayoutPathRoot": "C:\\Rotation One\\Export",
  "PlayoutPathMappings": [],
  "MaxUploadBytes": 2147483648
}
```

Bij serverstart voegt Rotation One `ExportRoot` automatisch toe als toegestane audioroot. Daardoor zijn ook `Export\\songs` en `Export\\hooks` bereikbaar, zelfs wanneer een ouder/rootpad zonder spatie nog in `AllowedAudioRoots` staat.


## Duidelijke mappenlogica in Server Console (1.5.13)

De console onderscheidt nu vier soorten paden:

1. **Fysieke audiomappen op de server** (`AllowedAudioRoots`): mappen die daadwerkelijk op de server bestaan en door de server mogen worden gelezen.
2. **Locatie van het mAirList .mldb-bestand** (`AllowedDatabaseRoots`): alleen een beveiligingslijst voor het databasebestand zelf. Dit bepaalt **niet** welke muziekmappen/folders uit mAirList worden ingelezen.
3. **Algemene/bronmappen -> servermappen** (`AudioPathMappings`): links staat het pad zoals mAirList/Rotation One het kent, rechts de fysieke map op de server. Deze mapping kopieert niets; hij vertaalt paden.
4. **Serverpad -> Playout One-pad** (`PlayoutPathMappings`): alleen nodig wanneer Playout One dezelfde bestanden via een ander pad (bijvoorbeeld een UNC-share) ziet.

Voorbeeld:

```text
D:\Muziek => C:\RotationOne\export\songs
C:\RotationOne\export\songs => \\RADIO-PC\RotationOneExport\songs
```

De JSON-savefout van de Server Console is in 1.5.13 opgelost.

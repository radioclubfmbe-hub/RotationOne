# Rotation One 1.5.14 – Server Console, automatische mappen en gebruikers

## Moet ik alles opnieuw maken?
Nee. Je centrale data blijft staan:
- `serverconfig.json`
- centrale `.vmp`
- `ServerData` en `users.json`
- muziek/audio
- Traffic/TPI
- Export
- Backups

Voor de wijzigingen van 1.5.14 aan de Server Console kun je alleen uitvoeren:

`MAAK_ALLEEN_CONSOLE_EXE.cmd`

Daarna vervang je op de server alleen de volledige map:

`EXE_Publish\Server\Console\`

De bestaande `RotationOne.Server.exe` en de Client hoeven voor deze Console-update niet vervangen te worden. Als je alles op hetzelfde versienummer wilt hebben, gebruik je later gewoon `MAAK_ALLE_EXE.cmd`.

## Projectmappen automatisch herkennen
Open `RotationOne.ServerConsole.exe` en klik **Projectmappen automatisch herkennen**.

De wizard leest het centrale `.vmp` uit `ProjectPath` en gebruikt echte paden uit het project. Hij leest onder andere:
- de originele `FileName` van songs;
- de reeds gevonden `ServerFileName` wanneer die beschikbaar is;
- bronpaden van relevante externe audio-items;
- `LocalFolders` voor de logische bibliotheekstructuur.

### Geen 500 koppelingen
Een mapping is recursief.

Bijvoorbeeld:

`D:\Muziek => C:\RotationOne\Music`

neemt automatisch mee:
- `D:\Muziek\Hits`
- `D:\Muziek\Hits\2026`
- `D:\Muziek\Recurrent`
- `D:\Muziek\Ibiza\Recurrent`
- alle verdere submappen.

Je koppelt dus alleen de algemene hoofdmap.

### Automatisch afleiden
Als een song bijvoorbeeld bevat:

Origineel:
`D:\Muziek\Hits\2026\song.mp3`

ServerFileName:
`C:\RotationOne\Music\Hits\2026\song.mp3`

kan de wizard automatisch voorstellen:

`D:\Muziek => C:\RotationOne\Music`

### Logische mAirList-folders
Folders zoals `Hits`, `Recurrent`, `IBIZA HIT` enz. uit de mAirList/Rotation One bibliotheek worden apart getoond als logische folders. Ze worden uit `LocalFolders` in het `.vmp` gelezen en hebben geen aparte Windows-padmapping nodig.

## Centrale gebruikers beheren
Klik in de Server Console op **Centrale gebruikers beheren**.

Je kunt:
- gebruikers aanmaken;
- wachtwoorden wijzigen;
- accounts uitschakelen;
- administratorrechten geven;
- rechten per onderdeel instellen;
- gebruikers verwijderen.

De accounts staan centraal in:

`<DataFolder>\users.json`

Bij jouw standaardconfig is dat:

`C:\Rotation One\ServerData\users.json`

Er blijft altijd minstens één actieve administrator verplicht.

## Poorten
- Desktop Client/API: `5500`
- Webomgeving: `5501`

Deze blijven ongewijzigd.

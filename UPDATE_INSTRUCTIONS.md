# Rotation One 1.5.36 – UPDATE SOURCE toepassen

Dit bronupdatepakket is bedoeld voor een bestaande **Rotation One 1.5.35 FULL SOURCE** map.

## Broncode bijwerken

1. Maak eerst een kopie van je huidige 1.5.35 bronmap.
2. Kopieer de inhoud van `RotationOne_v1.5.36_UPDATE_SOURCE` over de root van je 1.5.35 bronmap.
3. Laat bestaande projectdata, runtime-data, muziek, databases, licenties, presets en `serverconfig.json` ongemoeid.
4. Start daarna op de Windows build-pc:

```bat
MAAK_RELEASE_SETUP.cmd 1.5.36
```

De builder doet zelf `dotnet restore`, `dotnet build`, self-contained publish en daarna de Inno Setup-compilatie.

## Eerste installatie van het nieuwe updatesysteem

1.5.36 is de bootstraprelease. De huidige 1.5.35-clients kennen de centrale updater nog niet en kunnen dus niet vanzelf een 1.5.36-popup krijgen.

Gebruik daarom **één keer** de nieuwe:

```text
RotationOne_Setup_1.5.36.exe
```

op de bestaande client-/server-pc's. Kies bij een bestaande handmatige installatie als installatiemap de bestaande hoofdmap waarin `Client` en/of `Server` al staan. Een bestaande `Server\serverconfig.json` wordt niet overschreven. Daarna is de installatiemap geregistreerd en zit de updateclient lokaal.

Vanaf 1.5.37 gebruik je in normale omstandigheden alleen:

```text
RotationOne_Update_1.5.37.exe
```

via **Rotation One Web > Updates**. De server meldt die release vervolgens automatisch aan alle ingelogde clients.

## Wat de 1.5.36 updater nooit als programmaupdate behandelt

- `.vmp` projecten;
- `.mldb` databases;
- muziek- en audiomappen;
- `serverconfig.json`;
- `appsettings*.json`;
- licentie-/keybestanden;
- logs en backups;
- station-/gebruikersdata in de serverdatamap.

Zie `UPDATE_SYSTEM_1.5.36.md` voor de volledige beheerflow.

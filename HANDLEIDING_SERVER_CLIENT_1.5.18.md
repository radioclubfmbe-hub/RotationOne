# Rotation One 1.5.18 — installatie en gebruik

> **Compile-fix 1.5.18:** `MainWindow.ExternalItems1504.cs` gebruikte de server/client-services `RemoteClientService1505` en `ServerClientMode1516` zonder `using VersuzMusicPlanner.Services;`. Daardoor gaf de echte Windows-build 15× CS0103. Deze namespace is nu toegevoegd. De statische buildcontrole bevat bovendien een expliciete scan die service-types in alle niet-Service-bestanden controleert op een geldige import of volledig gekwalificeerde naam.

> **Eerdere build-fix 1.5.17 (behouden):** de planning-job DTO was in 1.5.16 ten onrechte `sealed`, terwijl de jobklasse ervan erft. Dit gaf CS0509 tijdens de client-build. Dit is in zowel de desktopbron als de serverbron gecorrigeerd. `MAAK_ALLE_EXE.cmd` voert nu vóór het publiceren eerst een volledige `dotnet build RotationOne.sln -c Release` uit, zodat compilefouten meteen worden gevonden vóór vier zware publish-stappen starten.

Je kunt desgewenst eerst `CONTROLEER_BUILD_EERST.cmd` uitvoeren. Die doet alleen restore + volledige compilecontrole en maakt nog geen EXE-publish.

## 1. EXE's bouwen
Voer op de ontwikkel-pc uit:

`MAAK_ALLE_EXE.cmd`

Output:

```text
EXE_Publish\
├── Client\RotationOne.exe
└── Server\
    ├── RotationOne.Server.exe
    ├── ServerClient\RotationOne.ServerClient.exe
    └── Console\RotationOne.ServerConsole.exe
```

## 2. Update van de Windows Server
Stop eerst `RotationOne.Server.exe` en de Server Client.

Vervang de programmabestanden uit `EXE_Publish\Server`, maar bewaar jouw productiegegevens:
- `serverconfig.json`
- `ServerData\` / `users.json`
- centrale `.vmp`
- mAirList `.mldb`
- bestaande muziek, nieuws, shows, traffic, exports en backups.

## 3. Server Client
Gebruik `Server\ServerClient\RotationOne.ServerClient.exe` op de Windows Server voor fysiek serverbeheer binnen de volledige Rotation One-interface.

Gebruik hem onder andere voor:
- echte mAirList `.mldb` op de server;
- originele server-audiopaden;
- nieuwsbestand;
- show-/externe bronmappen;
- controles waarbij Windows lokaal bij de bronbestanden moet kunnen.

## 4. Nieuws
Aanbevolen:

```text
C:\RADIOCNO\NEWS\news.mp3
```

Het nieuwssysteem overschrijft ieder uur exact hetzelfde bestand. Rotation One plant dezelfde bestandsnaam opnieuw; er is geen uurkopie nodig.

## 5. Planning
Op een gewone remote client worden de zware planneracties als serverjob uitgevoerd:
- Plan uur
- Plan dag
- Plan geselecteerde uren
- Plan periode
- Plan meerdere stations

De client blijft bruikbaar. De job blijft op de server doorwerken wanneer de client sluit.

## 6. Web Client
Open in een browser:

`http://SERVER:5501`

Meld aan met een centraal Rotation One-account.

### Playlists
Je kunt, afhankelijk van rechten:
- station/datum/uur kiezen;
- playlist bekijken;
- item slepen naar andere positie;
- item verwijderen;
- centraal bibliotheekitem zoeken en toevoegen;
- DJ-notitie/presentatietekst schrijven;
- uurnotitie bewaren;
- beperkte mixwaarden aanpassen;
- geselecteerd uur opnieuw laten plannen;
- wijzigingshistoriek bekijken.

### Conflictbeveiliging
Elke webplaylist wordt met een projectrevision geladen. Als iemand anders ondertussen wijzigt, weigert de server de oude websave en wordt het uur opnieuw geladen.

### Planning bezig
Tijdens een serverplanningjob zijn handmatige webplaylist-edits bewust geblokkeerd. Zo schrijven planner en browser nooit tegelijk hetzelfde projectbestand.

## 7. Rechten
Voor een DJ kun je bijvoorbeeld alleen toestaan:
- PLAYLISTS
- DJ STUDIO
- MIX EDITOR

Zonder SETTINGS / GEBRUIKERS / RULES kan die persoon technische serverinstellingen niet wijzigen.

## 8. Poorten
Standaard:
- API / desktop clients: 5500
- Web Client: 5501

## 9. Belangrijk bij publieke internettoegang
Poort 5501 gebruikt in deze build gewone HTTP. Voor directe internettoegang is een VPN of HTTPS reverse proxy aanbevolen.
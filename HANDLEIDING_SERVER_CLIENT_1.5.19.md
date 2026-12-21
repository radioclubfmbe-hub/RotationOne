# Rotation One 1.5.19 — korte server/client handleiding

## 1. Bouwen
Pak de ZIP uit in een **nieuwe lege map**.

1. Start `CONTROLEER_BUILD_EERST.cmd`.
2. Alleen als die `COMPILECONTROLE GESLAAGD` meldt, start `MAAK_ALLE_EXE.cmd`.

Verwachte output:

```text
EXE_Publish\
├── Client\
│   └── RotationOne.exe
└── Server\
    ├── RotationOne.Server.exe
    ├── serverconfig.json
    ├── ServerClient\
    │   └── RotationOne.ServerClient.exe
    └── Console\
        └── RotationOne.ServerConsole.exe
```

## 2. Updaten zonder project opnieuw te maken
Behoud op de productieserver altijd je bestaande:
- `serverconfig.json`;
- `ServerData` en `users.json`;
- centrale `.vmp`;
- mAirList `.mldb`;
- muziek/audio;
- Traffic;
- Export;
- Backups.

Vervang alleen de nieuwe programmabestanden uit `EXE_Publish\Server`.

## 3. Rollen
### RotationOne.Server.exe
- API/client: poort 5500.
- Web: poort 5501.
- start de warme plannerhost;
- bewaart de centrale data;
- voert planningjobs uit.

### RotationOne.ServerClient.exe
Volledige Rotation One op de Windows Server zelf.
- logt lokaal in via `127.0.0.1:5500`;
- opent `ProjectPath` rechtstreeks vanaf de serverdisk;
- gebruikt lokale serveraudio en de lokale mAirList-database;
- zware planning gaat naar de serverqueue en blokkeert de UI niet.

### RotationOne.exe
Remote client. Zware planning gebeurt op de server. Na planning ontvangt de client alleen de gewijzigde uren in plaats van opnieuw het volledige project te laden.

### RotationOne.ServerConsole.exe
Technisch beheer van serverconfig, paden, gebruikers en serverprocessen.

## 4. Warme planner
Bij serverstart wordt `ServerClient\RotationOne.ServerClient.exe --planning-host` onzichtbaar gestart. Die laadt het centrale VMP één keer in RAM.

Daarna:

```text
Web / Client / Server Client
        ↓ planningopdracht
RotationOne.Server
        ↓
warme plannerhost (project al in RAM)
        ↓
centrale VMP-save
        ↓
compacte hour-refresh naar clients
```

De eerste load na een serverstart kan nog tijd kosten bij een zeer groot project. De bedoeling is juist dat volgende planningjobs die load niet herhalen.

## 5. Webomgeving
Open:

```text
http://SERVER-IP:5501
```

Na login kun je playlists bekijken en aanpassen, items toevoegen/verplaatsen/verwijderen, DJ-/presentatietekst schrijven, serverplanning starten en de queue volgen.

### Planning
`Station` is een dropdown uit de centrale stationlijst.

Planningstype:
- 1 uur;
- Volledige dag;
- Urenrange;
- Periode.

## 6. Web Mix / Segue Editor
Selecteer in de playlist het uitgaande item A en klik **Mix laden**.

De editor zoekt automatisch:
- A = geselecteerd item;
- S = een sweeper direct na A, indien aanwezig;
- B = het volgende muzikale/item-event.

Functies:
- A/B/S waveforms;
- Start Next slepen;
- sweeperpositie slepen;
- zoom / fit / muiswiel;
- preview overgang;
- Fade In / Fade Out / Overlap;
- Gain;
- curve;
- sweeper offset / duck;
- mute / solo;
- cue-, intro-, outro-, hook- en loopmarkers bekijken;
- centraal opslaan.

De browser krijgt de audio via een beveiligde serverroute. Fysieke `C:\...` serverpaden worden niet aan de browser blootgesteld als browsepad.

## 7. mAirList op dezelfde server
Als mAirList en Rotation One op dezelfde server staan, gebruik de echte bestaande database/audio rechtstreeks. Bijvoorbeeld:

```text
C:\RADIOCNO\radiocnodata.mldb
C:\RADIOCNO\HITS\song.mp3
C:\RADIOCNO\NEWS\news.mp3
```

Er is geen verplichte tweede Rotation One Music-map nodig wanneer die originele serverpaden werkelijk bestaan.

## 8. Nieuws
Een nieuwsbron mag één vaste MP3 zijn die ieder uur extern overschreven wordt, bijvoorbeeld:

```text
C:\RADIOCNO\NEWS\news.mp3
```

Rotation One hoeft daarvoor niet ieder uur een nieuw bestandsnaam/pad aan te maken.

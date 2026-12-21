# Rotation One 1.5.15 – Server/Client handleiding

## 1. Wat is nieuw?
Rotation One 1.5.15 is vooral gemaakt voor grote projecten en voor een server waarop mAirList zelf ook draait.

De kern is:

- sneller opnieuw openen van de desktopclient;
- geen volledige netwerk-/schijfscan meer bij elke projectstart;
- geen volledige projectsave meer bij afsluiten als er niets gewijzigd is;
- lokale instellingen echt per pc/gebruiker;
- de Windows Server heeft via de Server Console zijn eigen lokale mAirList-instellingen;
- de server kan de originele mAirList `.mldb` en audiobestanden rechtstreeks gebruiken.

## 2. Moet ik mijn project of gebruikers opnieuw maken?
**Nee.**

Bij een update blijven je productiegegevens staan. Maak vóór een update wel een backup van:

- `serverconfig.json`;
- `C:\Rotation One\ServerData\`;
- je centrale `.vmp`;
- muziek/jingles/reclame/shows;
- traffic/exportmappen.

Je hoeft geen nieuwe Rotation One-database, regels, templates, playlists of gebruikers aan te maken.

## 3. EXE's maken
Gebruik in de bronmap:

```text
MAAK_ALLE_EXE.cmd
```

Daarna krijg je:

```text
EXE_Publish\Client\RotationOne.exe
EXE_Publish\Server\RotationOne.Server.exe
EXE_Publish\Server\Console\RotationOne.ServerConsole.exe
```

Kopieer naar de server de **volledige** map `EXE_Publish\Server`, niet alleen de EXE.

Kopieer naar een client-pc de **volledige** map `EXE_Publish\Client`.

## 4. Serverinstellingen voor jouw situatie
De API/clientpoort is standaard:

```text
5500
```

De webomgeving gebruikt:

```text
5501
```

Open op de server:

```text
Console\RotationOne.ServerConsole.exe
```

### LOKALE INSTELLINGEN VAN DEZE SERVER-PC
Als mAirList op dezelfde server draait:

1. kies bij **mAirList .mldb op DEZE server** het echte bestaande `.mldb`-bestand;
2. laat **mAirList-database altijd alleen-lezen gebruiken** aan;
3. laat **Originele mAirList-audiopaden rechtstreeks gebruiken als ze op deze server bestaan** aan.

Voorbeeld:

```text
mAirList kent een song als:
C:\RADIOCNO\MUSIC\song.mp3

Dat bestand bestaat ook werkelijk op de server als:
C:\RADIOCNO\MUSIC\song.mp3
```

Dan gebruikt Rotation One exact dat bestand. Er hoeft dus géén kopie te worden gemaakt naar bijvoorbeeld `C:\Rotation One\Music`.

## 5. Wanneer is een mapping nodig?
Alleen als hetzelfde bestand op de server op een **ander fysiek pad** staat.

Voorbeeld:

```text
Bronpad in project/mAirList:
D:\Muziek\Dance\song.mp3

Werkelijk serverpad:
C:\RADIOCNO\Dance\song.mp3
```

Dan is één mapping voldoende:

```text
D:\Muziek => C:\RADIOCNO
```

Alle onderliggende mappen worden automatisch meegenomen:

```text
D:\Muziek\Hits\...
D:\Muziek\Recurrent\...
D:\Muziek\Ibiza\...
```

Je hoeft dus geen honderden submappen afzonderlijk te koppelen.

Gebruik daarvoor in de Server Console **Projectmappen automatisch herkennen**.

## 6. Wat is lokaal op een client-pc?
In Rotation One open je de lokale profielinstellingen. Deze gelden alleen voor de huidige combinatie van:

```text
server + gebruiker + computer
```

Lokaal zijn onder andere:

- lokale `.mldb`;
- lokale audiopadvertalingen;
- read-only voorkeur;
- lokale cache;
- venster-/workspaceinstellingen.

Bij remote gebruik kun je **Gebruik de mAirList-database van de server** aanzetten. Dan hoeft de thuis-/studio-pc geen eigen `.mldb` te beheren.

Een mapping zoals:

```text
C:\RADIOCNO => G:\Andere computers\My PC\RADIOCNO
```

is alleen voor die client-pc en mag nooit het centrale Playout One-pad worden.

## 7. Wat blijft centraal?
Centraal op de Rotation One Server blijven onder andere:

- stations;
- regels en separation;
- templates en muziekblokken;
- playlists/planning;
- uurgrens;
- NEXT HOUR-command;
- centrale exportinstellingen;
- Playout One-paden;
- gebruikers en rechten.

Daardoor maakt het niet uit of je een planning maakt vanaf thuis, studio of de server-pc zelf.

## 8. Waarom opent 1.5.15 sneller?
Een normale start doet niet langer automatisch een diepe recursive scan van alle bestanden in iedere lokale mapping.

Dat was vooral zwaar bij paden zoals:

```text
G:\Andere computers\...
```

Bij start wordt nu alleen de snelle padvertaling toegepast. Een volledige filename-index wordt alleen gemaakt als je bewust een herstel-/mappingactie uitvoert.

Ook wordt bij een ongewijzigde serverrevision de bestaande lokale projectcache hergebruikt en worden zware migraties overgeslagen.

De songobjecten worden bovendien voorbereid buiten de UI-thread.

## 9. Waarom sluit 1.5.15 sneller?
Als je alleen Rotation One opent, bekijkt en weer sluit, wordt niet meer automatisch het volledige grote `.vmp` opnieuw geserialiseerd en geüpload.

Een volledige save bij sluiten gebeurt alleen wanneer er werkelijk projectdata gewijzigd is.

Lokale profielinstellingen worden apart klein opgeslagen.

In remote modus maakt de server de projectbackup. De client probeert niet meer een backup te schrijven op een mogelijk ontoegankelijk serverpad. Dit voorkomt de eerdere melding:

```text
Automatisch opslaan bij afsluiten is mislukt:
Access to the path is denied.
```

## 10. Performance-diagnose
Na het laden schrijft Rotation One:

```text
%LOCALAPPDATA%\VersuzMusicPlanner\last-startup-performance.txt
```

Daarin staan onder andere:

- totale laadtijd;
- remote ja/nee;
- snelle cacheherstart ja/nee;
- aantal songs;
- aantal folders;
- aantal stations.

Als openen nog te traag is, kan dit bestand gebruikt worden voor de volgende optimalisatiestap.

## 11. Gebruikers beheren
In de Server Console:

```text
Centrale gebruikers beheren
```

Daar kun je gebruikers toevoegen, wachtwoorden wijzigen, rechten instellen, adminrechten beheren en accounts uitschakelen/verwijderen.

## 12. Veilige updateprocedure
1. Stop `RotationOne.Server.exe`.
2. Backup `serverconfig.json`, `ServerData` en je centrale `.vmp`.
3. Bouw 1.5.15 met `MAAK_ALLE_EXE.cmd`.
4. Vervang de programmabestanden op de server door de nieuwe `EXE_Publish\Server`-inhoud.
5. Zet je bestaande productie-`serverconfig.json` terug als die tijdens kopiëren overschreven werd.
6. Start `Console\RotationOne.ServerConsole.exe`.
7. Kies de echte server-`.mldb`.
8. Laat directe originele mAirList-paden ingeschakeld.
9. Sla de serverconfiguratie op en herstart de server.
10. Vervang op client-pc's de volledige `EXE_Publish\Client`-map.

Je bestaande `.vmp`, gebruikers en media hoeven niet opnieuw gemaakt of geïmporteerd te worden.

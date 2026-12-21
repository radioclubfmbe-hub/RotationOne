# Rotation One 1.5.15 – Fast Client + Server-local mAirList

## Doel van deze versie
Deze versie richt zich op twee concrete problemen uit de server/client-praktijk:

1. een groot project (±26.000 items, honderden mappen en meerdere stations) opende en sloot te traag;
2. de fysieke Rotation One Server staat op dezelfde pc als mAirList en moet daarom de bestaande `.mldb` en originele audiobestanden rechtstreeks kunnen gebruiken, zonder onnodige tweede muziekmap.

## Sneller openen van de client
- Een ongewijzigd remote project gebruikt de bestaande lokale profielcache op basis van serverrevision.
- Bij een snelle cache-herstart worden zware eenmalige migraties overgeslagen.
- Opbouw van de duizenden `Song`-objecten gebeurt buiten de UI-thread en wordt daarna in de UI gekoppeld.
- Normale projectstart voert **geen recursieve bestandsscan meer uit over lokale/netwerkmappings**.
- Lokale padvertalingen worden bij start alleen als snelle prefixvertaling toegepast.
- Een diepe bestandsindex/filename-recovery wordt alleen nog opgebouwd wanneer de gebruiker bewust een mapping-/herstelactie uitvoert.
- Startduur wordt gelogd in `%LOCALAPPDATA%\VersuzMusicPlanner\last-startup-performance.txt`.

## Sneller en veiliger afsluiten
- Bij afsluiten wordt een groot project alleen opnieuw opgeslagen wanneer er werkelijk projectwijzigingen zijn.
- Lokale profielinstellingen worden onafhankelijk opgeslagen zonder het volledige `.vmp` te herschrijven.
- In remote modus maakt de client geen lokale rolling backup van de serverprojectcache; centrale backup blijft een servertaak.
- Remote save-verificatie doet geen tweede volledige deserialisatie van tienduizenden songs.
- Lock-release/logout heeft een korte timeout, zodat afsluiten niet minutenlang kan blijven hangen bij netwerkproblemen.
- Dit voorkomt ook de onnodige `Access to the path is denied`-situatie die bij automatisch afsluiten kon ontstaan.

## Lokale profielen – client-pc
Per server + gebruiker + computer worden nu expliciet lokaal bewaard:
- lokale `.mldb`-locatie;
- keuze om bij remote gebruik de mAirList-database van de server te gebruiken;
- mAirList read-only voorkeur;
- lokale audiopadvertalingen;
- cachemap;
- snelle remote herstart;
- alleen opslaan bij echte projectwijziging;
- bestaande venster-/workspacevoorkeuren.

Lokale paden worden in remote modus niet meer als centrale projectinstellingen teruggeschreven.

## Server-pc als eigen lokale omgeving
Nieuwe serverconfiguratie:
- `ServerMairListDatabasePath`
- `ServerMairListReadOnly`
- `UseOriginalMairListPathsDirectly`

De Server Console heeft hiervoor het blok **LOKALE INSTELLINGEN VAN DEZE SERVER-PC**.

Wanneer mAirList en Rotation One Server op dezelfde Windows Server staan:
- kies de bestaande `.mldb` rechtstreeks;
- laat `UseOriginalMairListPathsDirectly` aan;
- als een audiopad uit het project op de server werkelijk bestaat, gebruikt de server dat originele bestand rechtstreeks;
- er wordt geen tweede muziekmap of kopie gemaakt;
- alleen paden die fysiek niet bestaan, hebben een mapping of upload nodig.

De map van de ingestelde server-`.mldb` wordt automatisch toegestaan als database-root.

## Automatische server-audioroots
Bij serverstart kan Rotation One uit het centrale `.vmp` bestaande fysieke audiowortels herkennen. Bestaande originele roots worden automatisch aan `AllowedAudioRoots` toegevoegd wanneer directe mAirList-paden zijn ingeschakeld.

## Project Mapping Assistant
- Bestaande bronpaden die op dezelfde server al bestaan, worden als **direct bruikbaar** herkend.
- Identity mappings (`C:\RADIOCNO => C:\RADIOCNO`) worden niet onnodig opgeslagen.
- Alleen werkelijk verschillende bron/serverlocaties worden mappings.
- Onderliggende mappen blijven door één hoofdmapping gedekt.

## mAirList-database via de server
De server publiceert de ingestelde server-`.mldb` via de bestaande beveiligde database-endpoints. Een remote client kan daardoor de centrale serverdatabase als bron gebruiken zonder een eigen `.mldb` in Downloads te moeten beheren.

## Centrale versus lokale instellingen
Centraal blijven onder andere:
- stations;
- regels;
- templates;
- playlists;
- uurgrens en NEXT HOUR-command;
- centrale export-/Playout One-instellingen;
- gebruikers.

Lokaal per pc blijven onder andere:
- `.mldb`-locatie voor die pc;
- lokale audiopaden;
- cache;
- lokale UI/workspace;
- read-only voorkeur.

## Netwerk
Standaard voor deze installatie:
- Rotation One Client/API: TCP 5500
- Rotation One Web: TCP 5501

## Update-opmerking
Bestaande productiegegevens hoeven niet opnieuw gemaakt te worden. Behoud bij een upgrade altijd:
- productie-`serverconfig.json`;
- `ServerData` en `users.json`;
- centrale `.vmp`;
- muziek/jingles/reclame/shows;
- traffic en exports.

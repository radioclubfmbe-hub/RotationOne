# Rotation One 1.5.36

## Centrale Setup- en updatearchitectuur

Rotation One heeft vanaf 1.5.36 een eigen centrale updateketen. Dit is de **bootstraprelease**: bestaande 1.5.35-clients moeten 1.5.36 één keer via de nieuwe FULL Setup krijgen. Vanaf daarna kunnen toekomstige clientupdates via Rotation One Server worden gepubliceerd en automatisch aan alle ingelogde clients worden gemeld.

### Professionele releasebuilder
- Nieuw `MAAK_RELEASE_SETUP.cmd` + `Build\Build-Release-Setup.ps1`.
- Bouwt Client, Server Client, Server en Server Console als self-contained win-x64 publish.
- Maakt een FULL ZIP, client UPDATE ZIP, publish-manifesten en SHA256 checksums.
- Compileert met Inno Setup:
  - `RotationOne_Setup_<versie>.exe`;
  - `RotationOne_Update_<versie>.exe`;
  - `RotationOne_Server_Update_<versie>.exe`.
- Een vorige publish-manifest wordt vanaf de volgende release automatisch uit `RELEASES` gekozen, zodat de UPDATE payload alleen gewijzigde programmabestanden hoeft te bevatten.
- Optionele Authenticode-signing is ingebouwd via environment variables; zonder certificaat blijft de release bouwbaar, maar Windows SmartScreen kan extra waarschuwen.

### Veilige installatie en rollback
- De FULL Setup registreert centraal `InstallPath` en `Version` in `HKLM\Software\RotationOne`.
- Een bestaande `serverconfig.json` wordt bij een FULL herinstallatie niet overschreven.
- Clientupdates backuppen alleen `Client` en `Server\ServerClient`; de centrale Server wordt nooit door een clientrollback geraakt.
- Serverupdates hebben een aparte serverbackup.
- Recoverytools worden in `{app}\Tools` geplaatst:
  - `ROLLBACK_LAST_CLIENT_UPDATE.cmd`;
  - `ROLLBACK_LAST_SERVER_UPDATE.cmd`.
- Projecten, `.vmp`, `.mldb`, muziek, databases, licenties, keys, logs, backups en serverconfiguratie worden niet als updatepayload behandeld.

## Centrale update authority op Rotation One Server

### Releasebeheer
- Nieuwe `UpdateRoot` onder de serverdata (standaard `DataFolder\Updates`).
- De server bewaart exact één actieve clientrelease in `current-release.json`.
- Bij publiceren wordt de installer server-side opgeslagen en SHA256 berekend.
- Download is alleen beschikbaar voor ingelogde Rotation One clients.
- Een release bevat:
  - nieuwste versie;
  - compatibiliteitsgrens (`MinimumClientVersion`);
  - optioneel/verplicht;
  - packagebestand, grootte en SHA256;
  - release notes en publicatietijd.

### Realtime meldingen
- Nieuwe SignalR-hub `/hubs/updates`.
- Na publiceren stuurt de server `UpdateAvailable` naar alle geopende clients.
- Bij een tijdelijke SignalR-storing blijft een HTTP-fallback elke minuut controleren.
- Elke client stuurt elke minuut een heartbeat met pc, gebruiker, clienttype en versie.
- Server Client en gewone Client worden apart herkend.

### Optioneel versus verplicht
- `mandatory=true` verplicht alle verouderde clients.
- De compatibiliteitsgrens verplicht alleen clients die **onder** de ingestelde minimumversie zitten.
- Een gewone optionele update blijft dus echt uitstelbaar.
- Een verplichte update wordt al direct na login gecontroleerd, vóór de client een edit-lock krijgt.
- Het verplichte updatevenster kan niet via het kruisje worden omzeild; de gebruiker kan alleen bijwerken of Rotation One afsluiten.

## Clientervaring
- Nieuw professioneel `UpdateWindow1536` met huidige/nieuwe versie, release notes en downloadvoortgang.
- `Nu bijwerken` downloadt de installer naar `%LOCALAPPDATA%\RotationOne\Updates\<versie>`.
- SHA256 wordt lokaal opnieuw gecontroleerd vóór de installer wordt uitgevoerd.
- De updater krijgt mee of de gebruiker in gewone Client of Server Client zat en start na installatie het juiste programma opnieuw.
- In Gebruikers/Toegangsbeheer staat ook `Controleer updates` voor een handmatige check.

## Webomgeving: Updates
- Nieuwe navigatiepagina `Updates` voor administrators.
- Upload `RotationOne_Update_<versie>.exe` rechtstreeks naar Rotation One Server.
- Stel nieuwste versie, compatibiliteitsgrens, release notes en verplicht/optioneel in.
- Publiceren meldt alle geopende clients meteen.
- Een actieve release kan opnieuw worden aangekondigd of onmiddellijk worden ingetrokken; na intrekken weigert de download-API het pakket.
- Overzicht van recent actieve clients met pc, gebruiker, type, versie, nieuwste versie, status en laatste heartbeat.
- Server-maintenancewaarschuwingen kunnen naar alle geopende clients worden gestuurd vóór een gecontroleerde serverupdate.

## Belangrijk bij de eerste ingebruikname
1. Bouw 1.5.36 op een Windows build-pc met `MAAK_RELEASE_SETUP.cmd`.
2. Installeer `RotationOne_Setup_1.5.36.exe` één keer op de bestaande werkstations/server zodat de nieuwe installatiestructuur en updater aanwezig zijn.
3. Vanaf 1.5.37 publiceer je `RotationOne_Update_1.5.37.exe` via Web > Updates.
4. Alle 1.5.36-clients ontvangen daarna automatisch de update-notificatie.

Een 1.5.35-client kan vanzelfsprekend nog geen 1.5.36-updatepopup ontvangen, omdat de updateclient pas in 1.5.36 wordt toegevoegd. Daarom is 1.5.36 bewust de eenmalige bootstraprelease.

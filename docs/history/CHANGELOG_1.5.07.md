# Rotation One 1.5.07 – Remote Operations

## Nieuw

### Remote songs/audio
- `Meerdere songs toevoegen` uploadt in een server-sessie de gekozen MP3/WAV/FLAC/M4A/AAC/OGG rechtstreeks naar `UploadAudioRoot` op RotationOne.Server.
- De client analyseert de lokale bron voor duur, waveform, AutoCue en loudness; het centrale project bewaart daarna het echte `ServerFileName`.
- Nieuwe serverbestandsnamen worden conflictvrij gemaakt; bestaande bestanden worden niet stil overschreven.
- De uploadmap wordt automatisch als toegestane server-audioroot geregistreerd.
- MMD-sidecars kunnen naar het audiobestand op de server worden gepubliceerd.

### Centrale gebruikers
- In servermodus is `users.json` op RotationOne.Server de master.
- Bij eerste migratie (server bevat alleen standaard `admin`) kan een aangemelde serveradministrator bestaande lokale Rotation One-accounts automatisch importeren met dezelfde password-hash/salt, rechten, enabled-status en admin-status.
- Bestaande servergebruikers worden nooit automatisch overschreven.
- De standaard serveraccount `admin` blijft bestaan en moet desgewenst via Gebruikers worden aangepast.
- Nieuwe/wijzigde gebruikers worden rechtstreeks op de server opgeslagen; knop `Servergebruikers vernieuwen` haalt de actuele centrale lijst opnieuw op.

### Advertising / Regional traffic
- Nieuwe knoppen uploaden één of meerdere Advert- of Regional-`.tpi`-bestanden naar de centrale `TrafficRoot` per station.
- Synchroniseren downloadt de server-TPI's naar een tijdelijke clientcache; er is geen gedeelde Windows-map op de client nodig.
- Voor spotduur/validatie gebruikt de remote import de server-audio-endpoint, inclusief serverpadmappings uit Media Check.
- Bij mAirList-export wordt een reclame-audiopad opnieuw door RotationOne.Server opgelost zodat de TPI het echte serverpad kan krijgen.

### Remote planning
- Uurplanning, dagplanning, periodeplanning, geselecteerde uren en multi-stationplanning worden na succesvolle berekening automatisch naar het centrale `.vmp` gecommit.
- De bestaande projectlock blijft actief zodat twee clients niet tegelijk volledige projectsnapshots overschrijven.
- De planner-engine zelf draait in 1.5.07 nog in de WPF-client; dit voorkomt een risicovolle herschrijving van de bestaande 1.5.x plannerlogica.

### Centrale export
- Remote mAirList-export wordt lokaal in een tijdelijke staging-map opgebouwd en daarna automatisch gepubliceerd naar `ExportRoot` op RotationOne.Server.
- TPI, rapport/manifest, M3U en overige gegenereerde exportbestanden worden als boomstructuur naar de server gekopieerd.
- Rotation One-audio zonder servermaster kan tijdens export naar de server worden geüpload en krijgt vervolgens een `ServerFileName`.
- Companion MMD kan naast het server-audiobestand worden gepubliceerd.

### Server storage/API
Nieuwe serverconfiguratie:
- `UploadAudioRoot`
- `TrafficRoot`
- `ExportRoot`
- `MaxUploadBytes` (standaard 2 GiB)

Nieuwe API-routes:
- `/api/storage/info`
- `/api/upload/audio`
- `/api/media/sidecar`
- `/api/traffic/upload`
- `/api/traffic/list`
- `/api/traffic/file`
- `/api/export/upload`
- `/api/export/list`
- `/api/admin/users/import-hashes`

### Setup/CMD
`SETUP_ROTATION_ONE_SERVER.cmd` configureert nu ook upload-, traffic- en exportmappen, maakt de mappen aan en blijft de TCP-firewallregel voor de gekozen poort automatisch instellen. Het script kan ook over een oudere 1.5.06-config worden uitgevoerd: ontbrekende 1.5.07-properties worden toegevoegd.

## Rechten
- Remote audio upload: `DATABASE` of administrator.
- Traffic upload/import: `ADVERTISING` of administrator.
- Export publiceren: `PLAYLISTS` of administrator.
- Bestaande gebruikershashes migreren: administrator.
- Gebruikers bewerken: administrator of `GEBRUIKERS`.

## Compatibiliteit
- Gebouwd als opvolger van 1.5.06; bestaande `.vmp`, `FileName`, `ServerFileName`, media mappings, plannerdata, traffic en instellingen blijven behouden.
- Geen SQL vereist.
- Standaard serverpoort blijft 5090.

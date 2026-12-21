# Rotation One 1.5.35

## Online TPI, playlistversies en vernieuwde web Mix Editor

### Online TPI/reclame verversen
- Nieuwe webactie om TPI-reclame voor een station en periode opnieuw in bestaande playlists te laden.
- De browser leest nooit lokale schijven. Rotation One Server gebruikt uitsluitend `TrafficRoot\Advert\<station>` als TPI-bron.
- Audio uit TPI wordt server-side opgelost via `AudioPathMappings`, `AllowedAudioRoots` en de bestaande mediaresolver/filename recovery.
- Alleen de reclame-items/blokken worden vervangen; de bestaande muziekplanning wordt niet opnieuw geselecteerd.
- Als voor een uur geen nieuwe bruikbare TPI-bron bestaat, blijft de bestaande reclame behouden.
- Na refresh worden servermap, aantal TPI-bestanden, spots, vervangen blokken, geraakte uren en warnings zichtbaar in de webomgeving.
- De server publiceert na een succesvolle refresh een nieuwe schedule/projectrevision zodat gekoppelde clients/Playout One kunnen synchroniseren.

### Aantal playlistversies online
- Planningjobs hebben nu een expliciete `PlaylistVersions`-waarde.
- De webomgeving kan per planningjob 1 t/m 50 playlistvarianten vragen.
- `0` in de interne API/job betekent: gebruik de projectstandaard.
- Ook Hour/Range-jobs gebruiken nu de variantenengine; dit was voorheen feitelijk één variant.
- De gekozen hoeveelheid wordt in jobstatus en voortgang getoond.

### Web Mix / Segue Editor
- De online editor is opnieuw opgebouwd volgens de bewezen Playout One-browseraanpak.
- WebAudio-preview met lokale IndexedDB-audiocache voor snelle herhaalde audition.
- Waveforms voor A, B en sweepers/overlays.
- Rode playhead en `PLAY MIX FROM LINE`.
- PFL voor A en B.
- Horizontaal slepen van B past Start Next/overlap aan.
- Sweepers zijn aparte overlays en kunnen afzonderlijk worden verschoven en geduckt.
- Zoom -, Fit en Zoom +.
- Fade Out A, Start Next A, Fade In B, overlap B, gain, curve, mute/solo en sweeper duck/offset kunnen online worden aangepast en centraal worden opgeslagen.
- De timing gebruikt dezelfde semantiek als Playout One: Start Next hoort bij outgoing A; overlap hoort bij incoming B.
- Audio wordt altijd via Rotation One Server aangeboden en uit de toegestane server-audioroots opgelost.

### Veiligheid
- Web TPI-refresh en Mix Editor schrijven via de centrale server; browserclients schrijven niet rechtstreeks naar `.vmp` of servermappen.
- De bestaande snapshot/revision-beveiliging uit 1.5.34 blijft actief.

## Upgrade
Gebruik de UPDATE SOURCE alleen over een bestaande 1.5.34-bronmap. Bestaande projecten, `serverconfig.json`, databases, muziek, licenties, presets, backups en runtime-data mogen niet worden verwijderd of vervangen.

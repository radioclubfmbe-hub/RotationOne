# Rotation One 1.5.16 — Server Planner + Server Client + Web Playlist Editor

## Centrale planning op de server
- Uur, dag, geselecteerde urenrange, periode en multi-station planning worden door remote clients als job naar `RotationOne.Server` gestuurd.
- De zware planner draait op de Windows Server via de verborgen `RotationOne.ServerClient.exe` worker.
- De remote WPF-client blijft bruikbaar tijdens planning; de client mag sluiten terwijl de server verder rekent.
- Planning queue met status, percentage, foutmelding en annuleren via desktop API en webomgeving.
- Een enkel herpland uur vervangt alleen dat uur; andere reeds geplande uren blijven behouden.

## Volledige Server Client
- Nieuwe `RotationOne.ServerClient.exe`: dezelfde volledige Rotation One-interface, bedoeld om rechtstreeks op de Windows Server te draaien.
- Serverpaden voor nieuws, opgenomen shows en externe audio zijn alleen daar fysiek te kiezen/testen.
- De Server Console heeft een knop **Volledige Server Client openen**.
- mAirList en Rotation One op dezelfde server kunnen de originele `.mldb` en originele audiobestanden rechtstreeks gebruiken; geen verplichte tweede muziekmap.

## Nieuws = één vaste MP3
- Nieuwsprofiel ondersteunt bewust één vaste MP3, bv. `C:\RADIOCNO\NEWS\news.mp3`.
- Het externe nieuwssysteem mag diezelfde MP3 ieder uur overschrijven.
- Rotation One kopieert het nieuwsbestand niet per uur; playlists blijven naar hetzelfde serverbestand wijzen.

## Sneller openen/sluiten
- Normaal openen voert geen recursieve scan meer uit over alle lokale/netwerk-padMappings.
- Zware bestandsnaamindex wordt alleen nog bewust opgebouwd voor herstelacties.
- Remote afsluiten schrijft niet meer automatisch een volledig centraal VMP.
- Lokale profiel/cachefouten mogen afsluiten niet meer blokkeren met `Access to the path is denied`.

## Nieuwe Rotation One Web Client op poort 5501
- Centrale playlists bekijken per station, datum en uur.
- Items selecteren, verwijderen en drag-and-drop/herordenen.
- Items toevoegen vanuit de centrale Rotation One/mAirList-bibliotheek met zoekfunctie.
- DJ-notitie en presentatietekst per playlistitem centraal opslaan.
- Centrale uurnotitie voor DJ/programmamaker opslaan.
- Beperkte Web Mix Editor: Fade In, Fade Out, Overlap, Start Next-offset en Gain.
- Herplan het geselecteerde uur via de serverqueue.
- Webwijzigingshistoriek per uur.
- Revision/conflictcontrole: een oude browserversie overschrijft geen nieuwere playlistwijziging.
- Webedits maken eerst een serverbackup en schrijven het `.vmp` atomair.
- Handmatige webedits zijn tijdelijk geblokkeerd wanneer de serverplanner aan hetzelfde centrale project werkt.

## Rechten
- Playlist bekijken: PLAYLISTS / DJ STUDIO / MIX EDITOR.
- Playlist wijzigen: PLAYLISTS.
- Web Mix Editor: PLAYLISTS + MIX EDITOR, of administrator.
- Serverpaden en technisch beheer blijven Server Client / Server Console taken.

## Buildoutput
`MAAK_ALLE_EXE.cmd` publiceert:
- `EXE_Publish\Client\RotationOne.exe`
- `EXE_Publish\Server\RotationOne.Server.exe`
- `EXE_Publish\Server\ServerClient\RotationOne.ServerClient.exe`
- `EXE_Publish\Server\Console\RotationOne.ServerConsole.exe`

Webomgeving heeft geen aparte EXE en wordt door `RotationOne.Server.exe` gehost op WebPort (standaard 5501).

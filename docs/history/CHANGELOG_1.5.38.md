# Rotation One 1.5.38 – ingebouwde Voice Track Recorder

## Nieuw
- In de bestaande **Playlists**-weergave staat via rechtermuisknop op een item: **🎙 Voice track opnemen na dit item**.
- Opname gebeurt rechtstreeks in Rotation One via de reeds aanwezige NAudio-afhankelijkheid.
- Keuze van Windows-opnameapparaat/microfoon.
- Live inputmeter en opnametijd.
- Stoppen, terugluisteren en opnieuw opnemen vóór bewaren.
- De playlist verandert pas na **Opslaan in playlist**.
- De opname wordt als het reeds bestaande itemtype `Voice track` toegevoegd; er is geen nieuw playlist-/projectformaat nodig.
- Lokale sessie: WAV onder `VoiceTracks/<station>/<datum>` naast het project.
- Rotation One Server-sessie: gebruikt de reeds bestaande centrale audio-upload en bewaart het serverpad als `SERVER: ...`.
- Remote read-only sessies kunnen geen voice track toevoegen.

## Bewust niet gewijzigd
- Planner-engine en selectieregels.
- Bestaande Mix Editor/segue-logica.
- API-keybeheer uit 1.5.37.
- Serverconfiguratie en bestaande API-contracten.
- PlaylistItem-model en project-save DTO.
- TPI/MMD exportlogica.

## Gedrag bij invoegen
Na bewaren wordt dezelfde bestaande `ReflowManualHour` gebruikt als bij het handmatig invoegen van een song. Daardoor blijft het bestaande handmatige playlistgedrag behouden.

## Installer hotfix
- `BOOTSTRAP_1.5.38.txt` ontbrak in de eerste 1.5.38 source-package.
- Full Setup kan daardoor nu opnieuw rechtstreeks met Inno Setup worden gecompileerd.
- Geen functionele Rotation One-code gewijzigd in deze hotfix.

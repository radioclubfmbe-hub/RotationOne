# VoiceTrack Studio — Rotation One 1.5.44

VoiceTrack Studio zit volledig in de Rotation One Client en gebruikt de bestaande centrale serverarchitectuur.

## Openen

- PLAYLISTS: rechtermuisknop op item → **Voice track opnemen na dit item**.
- DJ STUDIO: knop **VoiceTrack Studio** of rechtermuisknop → **VoiceTrack Studio na dit item**.

## Opnemen

- Windows opnameapparaat kiezen.
- WAV 48 kHz / 16-bit / mono.
- Live inputmeter.
- Opnemen, stoppen, terugluisteren en opnieuw opnemen.
- De playlist verandert pas na **Opslaan in playlist**.

## Voorbeluisteren

Rotation One probeert het vorige en volgende playlistitem automatisch beschikbaar te maken. Bij een remote client gebeurt dat via dezelfde beveiligde audio-audition/downloadlaag als de rest van Rotation One.

- vorige/outro;
- volgende/intro;
- eigen take;
- overgang vorige → take → volgende.

## Opslag

Lokaal: `VoiceTracks/<station>/<datum>/VT_....wav` naast het Rotation One-project.

Remote: de take wordt via `/api/upload/audio` naar de centrale Rotation One Server gestuurd en als `SERVER:`-audio in het playlistitem bewaard.

## Mix Editor

Standaard staat **Na opslaan vorige + voice track + volgende meteen openen in Mix Editor** aan. De Mix Editor kan vanaf 1.5.44 ook items zonder `SongId` als echte audiotrack laden, waveform tonen en in multitrack-preview afspelen.

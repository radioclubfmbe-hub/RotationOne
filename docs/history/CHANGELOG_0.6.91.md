# Versuz Music Planner 0.6.91

## Song Intelligence volledig uitgewerkt
- Bulk lookup voor meerdere geselecteerde songs.
- MusicBrainz voor sterke identificatie, releasedatum, ISRC en recording-id.
- Last.fm `track.getInfo` voor gecorrigeerde naam, tags, listeners en playcount.
- Discogs database search voor release-id, label, land, genres, styles, jaar en formaat.
- Spotify en AcoustID worden niet gebruikt.
- Provider-neutrale metadata wordt in het `.vmp`-project opgeslagen.
- Bronnen zonder ingestelde sleutel worden automatisch overgeslagen.

## Mix Editor
- Bestaande cue-exacte waveform, WAV-decoder en versleepbare Cue In/Start Next/Fade Out/Cue Out blijven behouden.
- Songs, jingles, promo's en sweepers blijven rechtstreeks horizontaal versleepbaar op de tijdlijn.
- Korte en middelgrote previews worden volledig vooraf naar RAM gerenderd.
- Tijdens playback gebeurt geen MP3/WAV-decodering, resampling, duckingberekening of multitrackmixing meer.
- Grotere WaveOut-buffer om underruns verder te beperken.
- Lange previews boven 15 minuten blijven streamen om buitensporig RAM-gebruik te vermijden.

## Projectstart
- Laatste project automatisch openen, autosave en back-up bij afsluiten blijven behouden.

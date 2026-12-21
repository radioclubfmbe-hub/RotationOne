# Versuz Music Planner 0.6.95

## Vloeiende Mix Editor-engine

- De volledige preview wordt niet langer telkens naar één zeer grote mixarray gerenderd.
- Alle bronbestanden worden vooraf naar een vaste stereo float-PCM-cache gedecodeerd.
- Een aparte producer vult herbruikbare blokken in een ringbuffer van drie seconden.
- Event-driven WASAPI shared mode is de standaarduitgang.
- WaveOut met ruime buffers wordt automatisch gebruikt als fallback op servers of via Remote Desktop.
- Tijdens playback gebeurt geen MP3/WAV-decodering, databasewerk of waveformgeneratie.
- De audioloop maakt geen tijdelijke arrays per callback.
- Voor het starten wordt ongeveer 500 ms audio voorgebufferd.
- Buffer-underruns en de actuele buffertijd zijn intern beschikbaar voor diagnose.
- Stoppen en opnieuw starten annuleert de producer veilig en ruimt de buffers op.

## Behouden

- Cue-exacte waveforms en versleepbare Cue In, Start Next, Fade Out en Cue Out.
- Meerdere sweepers, ducking en fadecurves.
- Correcte Start Next-tijdbasis uit 0.6.94.
- Artiestscheiding voor samenwerkingen uit 0.6.94.

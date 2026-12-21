# Versuz Music Planner 0.6.63

## Waveform MP3 sample-rate fix

- Waveformanalyse gebruikt voor MP3 eerst Media Foundation op dezelfde achtergrondthread.
- Geldige MP3-bestanden met frames die van sample rate wisselen (bijvoorbeeld 32 kHz naar 44,1 kHz) laten de applicatie niet meer crashen.
- Mp3FileReader blijft alleen als fallback behouden.
- Alle functies uit 0.6.62 blijven behouden.

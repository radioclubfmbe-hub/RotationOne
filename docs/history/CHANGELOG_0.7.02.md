# Versuz Music Planner 0.7.02

- Mix Editor gebruikt voortaan een volledig lokale playback-snapshot voor het geselecteerde tijdsvenster.
- Twee songs en sweepers worden vóór Play één keer naar 44,1 kHz stereo float gemengd.
- Tijdens playback zijn er geen producer-tasks, ringbuffer-vullingen, bestands-I/O of resampling meer.
- Herhaalde IOException- en TaskCanceledException-meldingen uit de vorige previewketen worden vermeden.
- WASAPI blijft de standaarduitgang; WaveOut blijft beschikbaar als Remote Desktop-fallback.
- Bestaande waveform-, cuepoint-, Start Next-, jingle- en templatefuncties zijn behouden.

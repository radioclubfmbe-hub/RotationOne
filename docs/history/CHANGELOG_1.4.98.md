# Rotation One 1.4.98 — BASS Runtime Diagnose

- Permanente audio-engine indicator onderaan het hoofdvenster.
- Bij starten wordt werkelijk getest of `bass.dll`, `bassmix.dll` en `bass_fx.dll` geladen en geïnitialiseerd kunnen worden.
- Klik op de audio-indicator voor exacte x64/runtime-versies en de laatste backend/fallbackreden.
- Database audition toont nu expliciet `Engine: BASS native` of `WPF fallback` inclusief de echte BASS-fout.
- Losse databasevensters tonen dezelfde fallbackreden.
- Mix Editor toont nu expliciet `BASSmix realtime` of `NAudio veilige fallback`, inclusief de BASS-fout wanneer fallback actief is.
- Geen wijziging aan plannerregels, playlistlogica of projectformaat.

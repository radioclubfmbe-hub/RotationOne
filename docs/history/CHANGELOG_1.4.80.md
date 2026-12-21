# Rotation One 1.4.80 — TPI + MMD Only

- MLP-export volledig verwijderd uit de mAirList-exportworkflow.
- Rotation One maakt voortaan per uur alleen `yyyymmddhh.tpi` plus de bestaande companion `.mmd`-bestanden voor File-items.
- Bestaande oude uur-MLP's en de oude dag-snapshot `<station>_yyyymmdd.mlp` worden tijdens een nieuwe export automatisch verwijderd.
- Voor nieuwe/lokale Rotation One-audio en hooks wordt de MMD/ID3-sync nog steeds geforceerd vóór de TPI wordt geschreven.
- Publicatiemanifesten verwijzen alleen nog naar `.tpi` als canoniek uur-exportbestand.
- Exportstatus, rapporten en Settings-tekst vermelden geen MLP-workflow meer.

Doel: voorkomen dat een oude MLP-snapshot actuele Cue In/Start Next/Hook Fade/Cue Out/Amplification uit de companion MMD overschrijft.

# Rotation One 1.4.20 – Single Block Advertising Export

- mAirList TPI-export gebruikt opnieuw één extern muziekblok per uur (Block 1).
- Advertising-items uit de Rotation One-playlist blijven exact op hun geplande positie staan.
- Advertising-items worden als TPI `F`-regel geëxporteerd met kolom 7 `Advertising`, conform de mAirList TPI-specificatie.
- Rotation One maakt automatisch één ultrakort gedeeld placeholderbestand `export\\songs\\RotationOne_Advertising_Placeholder.wav`; dit voorkomt dat Advertising als Dummy binnenkomt.
- Geen aparte `station\\advertising` TPI-bron of mAirList Advertising Setup meer nodig voor deze eenvoudige workflow.
- De uur-MLP blijft beschikbaar voor de exacte Rotation One Mix Editor-cue-/mixpunten.

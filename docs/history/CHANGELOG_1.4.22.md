# Rotation One 1.4.22 – TPI Recovery & Local Tune Support

- TPI-export opnieuw opgebouwd als robuuste single-block export.
- Geen expliciete B-regels meer nodig: zonder B-regels gebruikt mAirList automatisch Block 1.
- Positieve mAirList IDs worden als `I` geëxporteerd.
- Rotation One-only songs/jingles met negatieve lokale ID worden als `F` met volledig audiobestand geëxporteerd.
- Lokale audio wordt centraal uit `export\songs` gebruikt.
- Geen `E` External ID voor lokale songs: een E-regel werkt alleen als dat External ID reeds in mAirListDB bestaat.
- TPI wordt via tijdelijk bestand atomair geschreven en daarna op leegte gevalideerd.
- Elke TPI bevat een exportcontrole met aantallen ID/file/advertising/dummy regels.
- Tune of the Week ondersteunt nu negatieve Local-ID's (ook oude `Item-ID -1` profielen).
- Lokale map-ID's mogen negatief zijn in Tune/Jingle-profielen.
- De Tune-song hoeft niet meer zelf in de bron/hitmap te zitten; de bronmap bepaalt alleen welk slot wordt vervangen.
- Zonder bronmap gebruikt Tune of the Week de eerste vrije muziekpositie als veilige fallback.

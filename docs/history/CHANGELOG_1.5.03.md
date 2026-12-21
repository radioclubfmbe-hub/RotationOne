# Rotation One 1.5.03 — Project & opslag

- Nieuwe centrale sectie **Settings > Project & opslag**.
- Actieve `.vmp`-locatie zichtbaar in Settings.
- Gewenste projectmap instelbaar en gebruikt als startmap voor een nieuw project.
- Actief project kan vanuit Settings veilig naar een andere map/schijf worden verplaatst.
- Verplaatsen schrijft/verifieert eerst het nieuwe `.vmp`; pas daarna wordt het oude bestand verwijderd.
- Volledige roterende `.vmp`-backup kan standaard het project volgen (`<projectmap>\\Backups`) of naar een zelfgekozen map.
- Automatische veiligheidsbackup-map is nu ook vanuit Settings wijzigbaar en blijft gesynchroniseerd met **Versies & Goedkeuring**.
- Hookjob checkpoint/herstelmap is vanuit Settings wijzigbaar.
- Bestaande relevante backups/checkpoints worden bij een mapwijziging zo mogelijk mee verplaatst.
- Projecten hebben vanaf 1.5.03 een blijvende `ProjectId`.
- Hook resume gebruikt eerst `ProjectId` en valt voor oudere checkpoints terug op het absolute projectpad.
- Hierdoor blijft hook-resume werken wanneer een project via Rotation One naar een andere map/schijf wordt verplaatst.
- Opslagpaden kunnen niet tijdens een actieve hookjob worden gewijzigd, om checkpoint-races te voorkomen.
- Isolated Hook Worker en BASS Stable Fast Audio uit 1.5.02 blijven behouden.

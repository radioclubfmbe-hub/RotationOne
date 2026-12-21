# Rotation One 1.4.11

- Weekmatrix voor muziektemplate-kopie stabieler gemaakt.
  - Dubbele `Close()` na `DialogResult` verwijderd.
  - Fouten in het modale venster worden opgevangen zodat Rotation One niet afsluit.
- Muziektemplate-toewijzingen zijn direct actief in de huidige dag- en periodeplanning.
  - Geen herstart of opnieuw openen van het project nodig.
  - Handmatige wijzigingen, weekkopie, maandag-kopie en XML-import verversen de actieve planningmetadata.
- Projectbackups gebruiken voortaan één roterend bestand:
  - `Backups\<projectnaam>_backup.vmp`
  - Het bestand wordt bij elke backup overschreven.
  - Oude timestamp-backups van hetzelfde project worden bij de volgende backup automatisch opgeruimd.

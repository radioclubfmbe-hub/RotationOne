# Rotation One 1.4.15

## Persistent playlists & planning
- Geplande playlists worden voortaan in het VMP-project opgeslagen per station, datum en uur.
- Handmatig gewijzigde playlistvolgorde, locks, DJ-tekst, planningfouten en mix/sweepervelden blijven bewaard.
- De actieve dag wordt bij opslaan eerst teruggeschreven naar de stationcache, zodat ook een zojuist geplande dag niet verloren gaat.
- Bij openen worden de opgeslagen plannen vóór BuildDay hersteld; templates bouwen alleen een nieuw uur wanneer er nog geen opgeslagen planning bestaat.
- Projectstatus toont hoeveel geplande dagen en playlistitems uit het project zijn teruggeladen.

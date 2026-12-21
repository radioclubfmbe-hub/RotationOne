# Rotation One 1.5.43 — Songexport op elke client

## Nieuwe functie

- Eén of meerdere geselecteerde songs vanuit de database exporteren naar een map op het toestel waarop Rotation One Client draait.
- Werkt zowel lokaal als in server/client-modus.
- Een remote client heeft geen rechtstreekse toegang tot de muziekschijf van Rotation One Server nodig: audio wordt geauthenticeerd via de bestaande `/api/audio` route naar het lokale doel gestreamd.
- Beschikbaar als knop **Exporteer selectie** en via rechtermuisknop in de hoofddatabase.
- Ook de losse database-mapvensters ondersteunen nu meervoudige selectie en **Exporteer selectie**.
- Bestaande bestanden in de doelmap worden nooit stil overschreven; Rotation One maakt automatisch `naam (2).ext`, `naam (3).ext`, enz.
- Originele bestandsnaam en extensie blijven waar mogelijk behouden.
- Export is een leesactie en werkt ook voor een remote alleen-lezen sessie zolang de gebruiker de database/audio mag openen.
- Grote bestanden worden gestreamd met een beperkte buffer en niet volledig in RAM geladen.

## Compatibiliteit

- Gebouwd op Rotation One 1.5.42.
- De uurcheckpointplanner, rolling planning history, planning-priority en auto-retry uit 1.5.42 blijven ongewijzigd.
- Geen projectformaatwijziging.

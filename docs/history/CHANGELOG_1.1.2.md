# Rotation One 1.1.2

- Herstelt oude uurtemplates waarvan blok 2, 3 en 4 na laden intern als blok 1 binnenkwamen.
- De expliciete referentie `Muziekblok N` is nu leidend bij planning en wordt bij projectladen gemigreerd naar `MusicBlockNumber`.
- Playlistbron toont daardoor het werkelijk gebruikte muziekblok.
- Projectladen is null-safe gemaakt voor oudere of gedeeltelijke `.vmp`-bestanden.
- Voorkomt `NullReferenceException` bij ontbrekende lijsten, markers, stationprofielen, occurrences, posities, elementen, regels of hitlijstregels.

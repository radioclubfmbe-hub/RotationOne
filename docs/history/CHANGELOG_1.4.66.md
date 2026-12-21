# Rotation One 1.4.66 – Hitlijst/Tune Jingle Group Fix

## Hitlijstnummering

- Herstelt het probleem waarbij nummerjingles na hun hitlijstsong konden terechtkomen.
- Oorzaak: Tune of the Week- en stationimaging schoven niet-vergrendelde nummerjingles op, terwijl vergrendelde hitlijsttracks bleven staan.
- Nummerjingle + hitlijsttrack worden nu als één logische groep behandeld bij imaging-inserties.
- Na alle Tune- en stationimaging volgt een extra integriteitscontrole: een nummerjingle wordt altijd direct vóór zijn hitlijsttrack gezet.

## Tune of the Week in een hitlijst

- Als de Tune of the Week ook een hitlijsttrack is, wordt de volgorde nu: Tune of the Week-jingle -> nummerjingle -> song.
- De Tune-jingle wordt vóór de volledige hitlijstgroep geplaatst en niet meer tussen nummerjingle en song.
- Gewone niet-vergrendelde imaging mag wijken wanneer die de exclusieve Tune-groep blokkeert.
- Als een vaste klokgrens geen extra ruimte laat, blijft de hitlijstgroep intact; de planner mag dan nooit meer latere nummerjingles van hun song losmaken.

## Jingleplanning

- Rule-based en gewone stationjingles herkennen nu hitlijstgroepen en verschuiven nummerjingle + song samen, ook wanneer de lijsttrack locked is.
- Echte locked niet-lijstankers blijven behouden als grens.

## Versie

- Applicatie-, file- en assemblyversion verhoogd naar 1.4.66.
- Project save-format en exportmanifest bijgewerkt naar 1.4.66.

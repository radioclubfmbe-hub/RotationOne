# Versuz Music Planner 0.6.66

- TPI-blokken worden niet meer vooraf als harde klokankers in de playlist gezet.
- Advertising/Regional-elementen in het uurtemplate halen het eerstvolgende passende TPI-blok op zodra de planner dat element bereikt.
- De nominale TPI-tijd wordt alleen gebruikt om het blok aan de juiste dag en het juiste uur te koppelen.
- Timing `Soft` met een doelminuut kan het voorafgaande muziekblok ongeveer tot die positie laten vullen, zonder de reclame exact op die minuut te forceren.
- Meerdere reclameblokken in hetzelfde uur worden per template-element één voor één gebruikt.
- De spotvolgorde en spotduur uit het TPI-bestand blijven behouden.
- Optionele Advertising/Regional-elementen worden overgeslagen wanneer geen blok beschikbaar is; verplichte elementen tonen een waarschuwing.

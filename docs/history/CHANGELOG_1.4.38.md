# Rotation One 1.4.38 – Item Type Rule Profiles

## Aparte standaarden voor muziek en imaging
- Nieuwe sectie in `SETTINGS > Planningsstandaarden per itemtype`.
- **Songs / muziek** behouden standaard artiestafstand, titel/track-rust, metadata/flow en rotatie/exposure.
- **Jingles / sweepers / promo / imaging** gebruiken standaard géén muziekseparation. Daardoor blokkeert een gedeelde artiestnaam zoals `TOPradio` niet langer alle imaging-items.
- Imaging kan nog steeds de eigen itemplanning respecteren: station, dagen, uurvensters, individuele minimumrust en individueel maximum per uur.
- Alle keuzes worden in het project opgeslagen.

## Random uit map nu echt universeel
- `Random uit map` kan nu niet alleen Muziek, maar ook Jingle, Sweeper, Promo, Imaging en andere database-itemtypes uit de gekozen map selecteren.
- Het gekozen itemtype wordt ook correct in de playlist gezet; een Sweeper blijft dus een Sweeper en wordt niet meer als Muziek gelabeld.
- Harde en zachte regels worden per kandidaat gefilterd via het nieuwe itemtype-profiel.
- Voor imaging wordt de normale song-rotatievraag standaard niet gebruikt, zodat een 2 seconden-jingle niet dezelfde 2/4/8-uurs music rotation krijgt.
- De foutanalyse vermeldt voortaan de itemtypes in de map en verwijst naar de nieuwe Settings wanneer alle kandidaten worden geblokkeerd.
- `Fout opnieuw plannen` ondersteunt dezelfde universele Random-uit-map logica.

## Rules & Separation
- De kolom `Geldt voor` bevat nu ook expliciet `Sweeper` en `Imaging`.
- Structurele beschikbaarheidsregels blijven actief; muziekgerichte artiest-, track-, metadata- en rotatieregels kunnen per itemtype centraal aan/uit.

## Compatibiliteit
- Bestaande projecten blijven leesbaar. Ontbrekende 1.4.38-instellingen krijgen automatisch de veilige defaults: volledige regels voor muziek, geen muziekseparation voor imaging.


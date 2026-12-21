# Versuz Music Planner 0.7.01

## UI en templateperformance
- De volledige pagina van Uurtemplates scrolt niet langer als één groot vlak.
- De templatelijst, elemententabel en referentielijst behouden elk hun eigen scrollbar.
- Het selecteren van een uurtemplate bouwt niet langer vooraf keuzes op voor alle songs.
- Songkeuzes worden pas geladen wanneer een specifiek item, jingle, promo, voicetrack of nieuwsitem wordt gekozen.
- Maximaal 250 relevante zoekresultaten worden tegelijk getoond.

## DataGrid-diagnose
- Row details zijn standaard uitgeschakeld.
- Rijheaders zijn standaard verborgen.
- Recycling-virtualisatie is expliciet ingeschakeld.
- De Uurtemplate-DataGrid staat niet meer in een bovenliggende ScrollViewer.
- Dit voorkomt de herhaalde FindAncestor-bindingsmeldingen voor DataGridDetailsPresenter en DataGridRowHeader.

## Jingleplanning
- Bij `Na hoeveel songs = 1` kan een jingle nu werkelijk tussen song 1 en song 2 worden geplaatst.
- Een later vast anker blokkeert de jingle alleen wanneer de jingle zelf niet vóór dat anker past.
- TOTH, reclame, promo's en vaste items worden niet als muzieksong geteld.

## Behouden
- Mix Editor-ringbuffer en Start Next-correcties.
- Stationgebonden roosters.
- Muziektemplate- en bloknummerkoppelingen.
- TOTH-slotvolgorde en scrollfixes.

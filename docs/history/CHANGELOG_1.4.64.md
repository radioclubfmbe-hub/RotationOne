# Rotation One 1.4.64 – Hook Cache, Fade-out & Specific Item Fix

## Hooks zonder vastlopende planner
- Hookanalyse en MP3-rendering gebeuren niet meer synchroon midden in `PlanHour`/playlistopbouw.
- Voor `Uur plannen`, `Dag plannen` en `Periode plannen` worden alleen de werkelijk benodigde hooks vooraf asynchroon voorbereid.
- De wekelijkse hitlijstplanner, lijstperiodeplanner, handmatig toevoegen uit de lijst en `Ververs geplande lijst` bereiden dezelfde hookcache vooraf voor.
- De planner zelf gebruikt daarna uitsluitend een reeds geldige hook-MP3. Ontbreekt die toch door een audiofout, dan verschijnt een zichtbare plannerfout in plaats van een lange UI-freeze.

## Slimme hookcache
- Elke song bewaart nu een `HookCacheKey`.
- De cache-signature bevat bronbestand, bestandsgrootte/timestamp, Hook In, Hook Out, Hook Fade en maximale hookduur.
- Wijzig je een hookmarker, audiobestand of maximale duur, dan wordt alleen die hook opnieuw gerenderd.
- Bestaande 1.4.61–1.4.63 hook-MP3's zonder cachekey worden éénmalig opnieuw opgebouwd.

## Korte fade op het einde
- Elke nieuw gerenderde hook krijgt fysiek een korte fade-out in de MP3 (standaard maximaal 0,35 s).
- Een bestaande `Hook Fade` cue-marker bepaalt waar de fade begint.
- Auto Hook maakt voortaan automatisch `Hook In`, `Hook Fade` en `Hook Out`.
- Hook Fade wordt mee in de cache-signature en bestaande MMD-sync opgenomen.

## Specifiek item hersteld
- `Specifiek item` kon in 1.4.63 fout gaan omdat de editor een kaal numeriek ID opsloeg terwijl de planner alleen tekst zoals `Item-ID 123` herkende.
- De resolver accepteert nu zowel oude kale ID's als `Item-ID`, `Local-ID` en `SongId` notaties.
- Negatieve Local-ID's van songs die rechtstreeks in Rotation One zijn toegevoegd worden expliciet ondersteund.
- Een specifiek lokaal item krijgt zijn echte audiopad mee in de playlist, zodat playback en mAirList-export via een `F`-item blijven werken.
- De gekozen song blijft zichtbaar in de referentiekeuze, ook wanneer hij buiten de eerste 250 zoekresultaten valt.
- Nieuwe keuzes worden als expliciete `Item-ID ...` referentie opgeslagen.

## Compatibiliteit
- Commando's, wachttijden, subplaylists en legacy tekst/imagingreferenties blijven als tekstwaarde ondersteund wanneer ze geen database-item zijn.
- Project save-format verhoogd naar 1.4.64; oudere projecten blijven inleesbaar.

# Rotation One 1.4.39 – Fast Week Planning

## Periodeplanning reageert weer meteen
- `Plan periode` toont nu vóór het eerste zware uur al 0% + de concrete dag/variant/uurstap.
- De WPF-messagequeue krijgt aan elke uurgrens tijd, zodat progressbar en `Annuleren` zichtbaar en bruikbaar blijven.
- Een tweede planning starten terwijl er al één loopt geeft nu een duidelijke statusmelding in plaats van stil niets te doen.

## Grote snelheidswinst bij 20k+ database-items
- De bestaande Rotation One-mapindex wordt nu ook door de planner gebruikt.
- `Random uit map` scant daardoor niet meer voor elke positie de volledige bibliotheek.
- Ook gewone muziekblokposities gebruiken een folder-ID-/folderpadindex wanneer beschikbaar.
- Er is een centrale song-ID lookup toegevoegd voor interne regelanalyse; dit is alleen een performance-index en verandert niets aan de eerdere stabiele lijst-/audiokoppelingen.

## Rules & Separation sneller zonder regels over te slaan
- Metadatahistoriek wordt per kandidaat maximaal één keer opgebouwd en hergebruikt voor alle metadataregels.
- Niet-metadataregels bouwen niet langer onnodig telkens de volledige metadatahistoriek op.
- ArtistGroup/TitleGroup-vergelijkingen gebruiken de snelle songlookup.
- Parallelle planning past de dure harde-regelcontrole nu daadwerkelijk binnen de parallelle kandidaatpipeline toe en respecteert het ingestelde maximum aantal CPU-kernen.

## Random uit map
- Bij een mislukte random-map positie wordt de al berekende kandidaatinformatie hergebruikt.
- Rotation One voert niet langer meteen een tweede volledige hard-rule scan uit alleen om dezelfde fouttekst te construeren.

## Logging
- Tijdens een volledige periodeplanning wordt het gedetailleerde planningslog in geheugen gebufferd en pas op het einde naar de WPF-logbox geschreven.
- Dit voorkomt duizenden kostbare `TextBox.AppendText`/layout-updates tijdens een weekplanning.
- Het bufferlog wordt begrensd zodat een zeer foutieve planning niet onbeperkt UI-geheugen gebruikt.

## Compatibiliteit
- Geen nieuwe verplichte projectvelden.
- Alle 1.4.38 itemtypeprofielen, Random-uit-map, nummerjingles en Audio Locator blijven behouden.
- De selectie- en scheidingsregels zelf zijn niet versoepeld; deze versie optimaliseert hoe ze worden opgezocht en geëvalueerd.

# Rotation One 1.4.67 – Hook Library + mAirList MMD

## Nieuw
- Nieuwe **HOOKS**-weergave in de Database-boom. Alle songs met een geldige Hook In/Hook Out staan daar samen, ongeacht hun gewone mAirList-map.
- De databasegrid toont voortaan expliciet `HOOK`, Hook In, Hook Fade, Hook Out, hookduur, MP3-status en MMD-status.
- Nieuwe **Hooks**-tab bij de songdetails, geïnspireerd op radio-music schedulers zoals Caliope:
  - eigen hook-waveform/preview rond het gekozen fragment;
  - Hook In/Fade/Out visueel gemarkeerd;
  - klik op de waveform = hookcursor;
  - dubbelklik = bron vanaf die positie beluisteren;
  - Hook In/Fade/Out rechtstreeks op de previewcursor zetten;
  - automatische hookanalyse;
  - hook-MP3 + MMD renderen;
  - gerenderde hook beluisteren;
  - rechtstreeks naar de volledige cue-editor of hookmap.
- Auto Hook bewaart analysebron, analysescore en analysetijd per song.

## mAirList companion MMD voor iedere hook
- Iedere gerenderde hook-MP3 krijgt automatisch een bestand met exact dezelfde naam plus `.mmd`.
- De hook-MMD bevat cuepunten relatief aan de korte clip:
  - Cue In = 0
  - Hook In = 0
  - Hook Fade = start van de fysieke fade
  - Fade Out = start van de fysieke fade
  - Start Next = start van de fysieke fade
  - Fade End = einde clip
  - Hook Out = einde clip
  - Cue Out = einde clip
- Bestaande geldige hook-MP3's uit oudere Rotation One-versies hoeven niet opnieuw gerenderd te worden alleen omdat hun MMD ontbreekt; de MMD wordt automatisch aangevuld wanneer de hook wordt voorbereid/gebruikt.
- Knop **Alle hook-MMD's aanvullen** controleert de volledige hookbibliotheek.

## Hookbewerking
- Hook Fade is nu ook een afzonderlijke knop in de bestaande Database > Afgemix/cuepunten-editor.
- Handmatig wijzigen van Hook In/Fade/Out maakt de oude hook-MP3 én hook-MMD ongeldig, zodat geen verouderde audio/cuepunten blijven bestaan.
- De bestaande korte fysieke fade-out van maximaal circa 0,35 s blijft behouden.

## Compatibiliteit
- Bestaande mAirList Hook In/Hook Fade/Hook Out-markers die uit de `.mldb` zijn ingelezen verschijnen automatisch in de nieuwe HOOKS-bibliotheek.
- Project save-format en exportmanifest bijgewerkt naar 1.4.67.
- Applicatie-, file- en assemblyversion verhoogd naar 1.4.67.
- Titelbalk gecorrigeerd naar de actuele versie.

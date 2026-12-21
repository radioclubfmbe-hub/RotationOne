# Rotation One 1.4.90

## Planner – geldige kandidaat moet altijd geplaatst worden
- Een negatieve kandidaatscore is nooit een blokkade. Score bepaalt uitsluitend de rangorde tussen kandidaten die de harde regels al doorstaan.
- `BuildCandidatePool`-resultaten worden niet meer nogmaals via een afwijkende tweede hard-rule revalidatie afgewezen.
- Zodra de normale kandidaatpool een geldige song bevat, wordt er een song gekozen en geplaatst.
- Als de normale pool leeg is, blijft de exhaustieve rescue-scan over primaire bron + fallbackbronnen actief.
- Voor het uur naar Tune/imaging gaat, worden alle herstelbare rode muziekblokfouten automatisch opnieuw geprobeerd.
- Ook de uiteindelijke beste dagvariant krijgt een automatische herstelpass.
- Playlistvarianten met verplichte lege muziekposities krijgen een zeer zware variantscore-straf en kunnen daardoor niet zomaar als 'beste' variant winnen.

## Automatisch fout herstellen
- Nieuwe centrale herstelroute `TryRepairPlanningError190` wordt gebruikt door zowel automatisch herstel als de bestaande knop `Fout opnieuw plannen`.
- Opeenvolgende zero-duration foutposities op dezelfde starttijd schuiven correct mee wanneer een vorige fout door een echte song wordt vervangen.
- Automatisch herstel probeert meerdere passes, zodat foutpositie 2 opnieuw wordt beoordeeld nadat foutpositie 1 is ingevuld.

## Hele periode opnieuw plannen
- Nieuwe knop in Playlists: **Fouten opnieuw plannen periode**.
- Gebruikt de ingestelde Van/Tot-periode en vult alle herstelbare muziekblokfouten in.
- Nieuwe knop in **Niet ingevulde muziekposities**: **Herstel fouten in periode**.
- Voortgang en Annuleren gebruiken de bestaande planner-progress UI.
- Na afloop wordt het project opgeslagen wanneer een projectpad actief is.

## Analyse niet ingevulde muziekposities
- Standaardfilter heet nu **Alleen regel/selectiefouten**.
- De filter toont zowel:
  - posities waar alle kandidaten door harde regels geblokkeerd zijn;
  - posities waar minstens één geldige kandidaat bestond maar de planner toch een FOUT-item had achtergelaten.
- Daardoor verdwijnen herstelbare selectiefouten niet langer uit het rapport.

## Tune of the Week – extra bescherming
- Zero-duration Advertising/fixed placeholders op dezelfde tijd als de TOTW-jingle sorteren voortaan vóór de beschermde keten, niet ertussen.
- Gewone imaging met exact dezelfde starttijd als de TOTW-jingle wordt verwijderd uit de exclusieve pre-roll.
- De invariant blijft: optionele nummerjingle → TOTW-jingle → TOTW-song, zonder Advertising, TOTH, andere jingle, sweeper, promo of andere content tussen TOTW-jingle en song.

## Versie
- Product/File/Assembly/SaveFormat/UI-versie verhoogd naar 1.4.90.

# Rotation One 1.4.82 — Seizoensplanning

Nieuwe functie: **SEIZOENSPLANNING / Muziekkalender**.

- Nieuw hoofdtabblad `SEIZOENSPLANNING`.
- Onbeperkt seizoensprofielen per station of voor alle zenders.
- Jaarlijks herhalende periodes of eenmalige datumperiodes.
- Ondersteunt ook periodes over Nieuwjaar.
- Geleidelijke opbouw en afbouw in dagen.
- Muziekbron kan zijn: Map, Categorie, Genre, Mood, Era, Taal of Alle muziek.
- Knop om de geselecteerde echte database-map rechtstreeks als seizoensbron over te nemen.
- Effecten:
  - Boost in seizoen
  - Minder in seizoen
  - Alleen in seizoen
  - Blokkeren in seizoen
- Optioneel maximum aantal seizoensitems per uur.
- Optionele minimumafstand tussen items uit dezelfde seizoensbron.
- `Boost/Minder` beïnvloedt de score-engine zonder bestaande harde regels te omzeilen.
- `Alleen in seizoen`, `Blokkeren in seizoen`, max/uur en minimumafstand zijn harde planningsvoorwaarden.
- Nieuw controlepaneel `Wat geldt er op deze datum?` toont per station welke profielen actief zijn, hun intensiteit en het aantal gematchte tracks.
- Seizoensblokkeringen worden meegenomen in de bestaande plannerdiagnose/verklaring.
- Seizoensprofielen worden volledig opgeslagen in het `.vmp`-project en automatisch teruggeladen.
- Station rename werkt ook door naar gekoppelde seizoensprofielen.

Deze versie verandert de bestaande TPI/MMD-exportlogica van 1.4.81 niet; de nieuwe functie is uitsluitend een extra muziekplanningslaag.

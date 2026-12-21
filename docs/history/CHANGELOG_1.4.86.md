# Rotation One 1.4.86 — Exposure Audit + Protected TOTW

## Tune of the Week
- Tune-jingle is een echte protected pre-roll en staat altijd vóór de gekoppelde Tune of the Week-song.
- Sorteerprioriteit bij gelijke tijd gecorrigeerd: TOTW-jingle vóór TOTW-song.
- Geen gewone jingle, sweeper, promo of imaging tussen TOTW-jingle en TOTW-song.
- Advertising, TOTH, Regional, nieuws of command-items worden niet verwijderd: als zo'n vast item de keten kruist, verhuist de volledige TOTW-keten naar erna.
- Na Advertising/TPI-refresh wordt de TOTW-keten opnieuw gevalideerd, zodat latere reclame-import de koppeling niet kan breken.
- Bij een Tune die ook hitlijsttrack is blijft de volgorde: nummerjingle → TOTW-jingle → Tune-song.

## Playlist contextmenu en regelaudit
- Afspelen, Open in Database en Open in Mix Editor.
- Wanneer speelde deze song/artiest/categorie, met verleden én geplande toekomst.
- Waarom is deze song gekozen? met actuele score-rangschikking.
- Effectieve regels voor deze song met scope, station, groep en concrete instelling.
- Afgewezen alternatieven met concrete harde afwijsredenen.

## Niet geplaatste songs / Song exposure
Nieuw scherm onder Analyse & Workflow:
- station, periode en bron selecteren;
- 0x gespeeld, 1x gespeeld, minste exposure, langst niet gespeeld en meeste afwijzingen;
- geschikte posities, kandidaat-aantal, afwijzingen, geplande plays en classificatie;
- classificaties: Nooit aangeboden, Wel kandidaat maar afgewezen, Wel geldig maar verloren op score, Capaciteitsprobleem, Metadata/probleem;
- concrete afwijsredenen per song;
- acties: open song/categorie, geschiedenis, regels testen, eerstvolgende geldige positie zoeken en handmatig plannen.


## Rules-engine 120/120
- Alle 120 `RuleKind`-types zijn zichtbaar in de regelkeuze en hebben een planner/runtime- of structurele uitvoeringsroute.
- De audit gebruikt dezelfde `ActiveRules`, `PassesHardRules`, `ExplainHardRuleBlocks` en `ScoreSong` als de planner.
- Nieuwe echte runtime-routes o.a. voor categorieafstand, cross-station, folder require/exclude, weekdag/datum/attribute filters, library query, album/keyword/soundcode-separation, rotation/exposure/flow-balancing en fallbackcategorieën.
- Alternate Category Fallback wordt pas gebruikt als de primaire templatebron geen geldige kandidaat heeft.
- Vocal Protection werkt ook in de Mix Editor en houdt een instelbare veiligheidsmarge vóór de eerste vocal/ramp.

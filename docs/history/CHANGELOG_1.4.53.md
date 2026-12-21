# Rotation One 1.4.53 – Direct List Planner & Auto Breaks

## Grote lijst plannen zonder apart uurtemplate

- `LIJSTEN > Lijst plannen over periode` kan nu ook nog niet gekoppelde posities meenemen.
- Niet gekoppelde posities worden als zichtbare tijdelijke `Lijstpositie` met een geschatte duur van 03:30 ingepland.
- De positie, artiest/titel uit Excel en de exacte lijst-ID blijven bewaard, zodat de indeling van een Top 500/Top 1000 al gemaakt kan worden voordat alle audio gekoppeld is.
- Nieuwe knop `Ververs geplande lijst`: na later koppelen worden alleen de lijstposities opnieuw uit de gekozen lijst opgebouwd. De verdeling over dagen/uren blijft behouden.
- Nummerjingles blijven aan hun lijstnummer gekoppeld en worden bij verversen opnieuw correct vóór de bijbehorende lijsttrack geplaatst.

## Automatische reclame zonder uurtemplate

- Optie `Automatische reclameblokken voor deze lijst (zonder uurtemplate)` toegevoegd.
- Doelminuten zijn vrij invulbaar, standaard `20,30,40`.
- Per uur worden de blokken automatisch B1, B2, B3... genummerd.
- De reclame wordt niet midden in een song geforceerd. Rotation One kiest de dichtstbijzijnde veilige grens tussen twee lijsttracks rond het doelmoment.
- Als deze optie aanstaat, worden bestaande Advertising-placeholders van het normale uurtemplate in de gekozen lijsturen vervangen door de lijstplanner-blokken. Er is dus geen apart Top-500-uurtemplate nodig.
- Bij `Ververs geplande lijst` worden de soft-breaks opnieuw berekend op basis van de echte duur van inmiddels gekoppelde songs.

## Veiligheid

- Locked/fixed items zoals TOTH, Tune of the Week, Regional, News en NEXT HOUR blijven behouden en vormen ankers waar lijsttracks niet overheen worden gepland.
- Geen wijzigingen aan de gewone muziekplanner, bestaande Rules & Separation of normale uurtemplates buiten de direct geplande lijsturen.

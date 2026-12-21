# Rotation One 1.4.54 – Exclusive List Hours

## Grote lijsten rechtstreeks plannen

- Nieuwe optie **Exclusieve lijsturen** in `LIJSTEN > Lijst plannen over periode` (standaard AAN).
- De geselecteerde lijsturen hoeven niet vooraf via `Plan dag`/`Plan periode` of uurtemplates te worden opgebouwd.
- In exclusieve modus wordt `PlanHour()` bewust NIET uitgevoerd voor de lijsturen.
- Daardoor worden in die uren geen normale muziekblokken, gewone template-items, Tune of the Week of gewone jingleplanning toegevoegd.
- Uren buiten het gekozen lijstvenster worden niet opnieuw gepland en niet gewist. Reeds bestaande items buiten het lijstvenster blijven intact.

## TOTH apart van Tune of the Week

- Nieuwe optie **TOTH / uur-ID behouden in exclusieve lijsturen** (standaard AAN).
- TOTH is optioneel en wordt als enig normaal hard uuranker opnieuw toegevoegd.
- Tune of the Week wordt in exclusieve lijsturen altijd onderdrukt.
- Wie een volledig kale Top 500 wil (alleen nummerjingles, lijsttracks en reclame) kan ook TOTH uitschakelen.

## Veilig vervangen van bestaande playlisturen

- Als geselecteerde exclusieve lijsturen al normale planning bevatten, vraagt Rotation One eerst bevestiging.
- Alleen de geselecteerde lijsturen worden vervangen; andere uren/dagen blijven onaangeraakt.
- De gekozen exclusieve modus en TOTH-keuze worden in de directe lijstitems opgeslagen zodat `Ververs geplande lijst` dezelfde modus later behoudt.
- Bij verversen kunnen normale template-items/Tune of the Week dus niet per ongeluk opnieuw in een exclusief lijstuur terechtkomen.

## Automatische reclame en placeholders

- De automatische lijst-reclame uit 1.4.53 blijft werken rond bijvoorbeeld `:20,:30,:40` zonder apart uurtemplate.
- B1/B2/B3 blijven gekoppeld aan de automatische lijstplanning.
- Niet-gekoppelde songs kunnen als tijdelijke lijstpositie worden gepland en later via `Ververs geplande lijst` worden vervangen.

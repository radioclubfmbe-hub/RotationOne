# Rotation One 1.4.28 – Universal Item Planning & Rule-Based Jingles

- Universele planningregels staan nu rechtstreeks op elk database-item, onafhankelijk van de map en bruikbaar voor Muziek, Jingle, Sweeper, Promo, Imaging en andere types.
- Planningregels per item: automatisch plannen aan/uit, stations, dagen, meerdere uurvensters, uur-/muziektemplates, geldig vanaf/t/m, gewicht, minimum rust en maximum per uur.
- Meerdere uurvensters worden ondersteund, bijvoorbeeld `06:00-10:00;12:00-13:00` of kort `6-10;12-13`.
- Nieuw tabblad **Database → Planningregels** om deze waarden voor één item te beheren.
- De databasegrid toont een compacte samenvatting van de itemplanning.
- De Bulk Editor kan elk planningveld afzonderlijk aanvinken en op een volledige selectie toepassen; niet-aangevinkte eigenschappen blijven onaangeroerd.
- Nieuwe Jingle Planner-modus **Automatisch volgens itemregels**. Eén algemene jingleplanning kan daardoor automatisch Jingle/Sweeper/Promo/Imaging-items uit de hele database kiezen zonder aparte jinglemappen.
- Als meerdere actieve jinglelagen dezelfde overgang vragen, wordt die overgang één keer gevuld en wordt gewogen-random gekozen uit alle geldige database-items.
- Jinglekeuze respecteert station, dag, meerdere uurvensters, programma/template, geldigheidsdatum, minimumrust, max per uur en gewicht.
- Gewone jingles blijven verboden direct na Advertising; Tune of the Week-imaging blijft de bestaande uitzondering.
- De muziekplanner respecteert dezelfde itemregels als harde beschikbaarheidsfilter; itemgewicht beïnvloedt daarna alleen de ranking tussen geldige kandidaten.
- Alle nieuwe planningvelden worden in `.vmp` opgeslagen, teruggeladen en meegenomen in Bulk Undo.

Voorbeeld:
`Stations=hits`, `Dagen=Ma,Di,Wo,Do,Vr`, `Uurvensters=06:00-10:00;12:00-13:00`, `Programma/templates=Alle`.

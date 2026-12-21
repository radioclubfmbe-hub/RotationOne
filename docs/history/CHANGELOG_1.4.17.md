# Rotation One 1.4.17

## mAirList periode-export
- In **Analyse & Workflow → mAirList Export** kun je nu naast de huidige dag ook een volledige periode exporteren.
- Nieuwe velden **Vanaf** en **Tot en met** plus knop **Exporteer volledige periode**.
- Met **Neem planningsperiode over** worden de Vanaf/Tot-datums uit het PLAYLISTS-scherm overgenomen.
- Iedere dag blijft een eigen `yyyymmdd.tpi` krijgen.
- Ieder uur blijft afzonderlijk als `yyyymmddHH.tpi` geëxporteerd voor de mAirList Mini Scheduler.
- Periode-export gebruikt uitsluitend reeds geplande dagen van het actieve station; dagen zonder planning worden overgeslagen en in het perioderapport vermeld.
- Wanneer **Alleen exporteren na goedkeuring** actief is, wordt de volledige periode pas geëxporteerd wanneer alle geplande dagen in het gekozen bereik zijn goedgekeurd.
- Naast de dagrapporten wordt een extra `<vanaf>_<tot>_period-export-report.txt` gemaakt.

## Stationmappen
- Bij **Station opslaan** wordt de bijbehorende exportmap automatisch aangemaakt.
- Wanneer een station wordt hernoemd, wordt de bestaande stationexportmap waar mogelijk mee hernoemd.
- De gedeelde `<exportroot>\songs`-map blijft één centrale audiomap voor alle extra Rotation One-songs.

## Volledige project-save audit
- Playlistversies en goedkeuringsstatussen worden nu daadwerkelijk in het `.vmp`-project opgeslagen en teruggeladen.
- Gesynchroniseerde Advertising/Regional TPI-items worden nu eveneens in het project opgeslagen.
- Extra songvelden worden nu persistent opgeslagen: actief/inactief, energy, gender, prioriteit, doelrotatie, daypart-uren, era, mood, padstatus en duurbron.
- Het interne ID van uurtemplates wordt nu bewaard, zodat geïmporteerde/gekoppelde uurtemplates na herstart hun identiteit behouden.
- De laatst gekozen mAirList-exportperiode wordt in de projectinstellingen bewaard.
- Bestaande 1.4.16 en oudere projecten blijven laadbaar; voor nieuw toegevoegde velden worden veilige standaardwaarden gebruikt.
- Ook de mAirList-optie **Alleen exporteren na goedkeuring**, de automatische back-upmap en Song Intelligence/metadata-providerinstellingen worden bij een gewone project-save rechtstreeks uit de UI meegenomen.

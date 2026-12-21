# Rotation One 1.4.27 – Universal Item Types

- Elk database-item heeft nu een expliciet **Type**, onafhankelijk van de map waarin het staat.
- Beschikbare types: Muziek, Jingle, Sweeper, Promo, Imaging, Commercial, Nieuws, Voice track, Bed en Overig.
- Type is zichtbaar in de databasegrid en rechtstreeks wijzigbaar in Metadata.
- De Bulk Editor kan het type van een volledige selectie in één keer wijzigen.
- Het itemtype wordt volledig in het .vmp-project opgeslagen en bij openen teruggeladen.
- Bij mAirList-import probeert Rotation One het bestaande mAirList-type over te nemen; als dat ontbreekt worden alleen duidelijke map-/titeltermen gebruikt als veilige hint.
- De muziekplanner accepteert alleen items met Type=Muziek (oude projecten met leeg type blijven compatibel). Daardoor kunnen jingles, promo's en commercials in dezelfde map staan zonder per ongeluk als song te worden gepland.
- Jingle/TOTH-zoekers gebruiken het expliciete type Jingle/Sweeper/Promo/Imaging als eerste signaal, met de oude mapnaam-herkenning als fallback.
- Dit vormt de basis voor planningregels per individueel item/selectie (station, dagen, uren, programma, gewicht en minimumrust) zonder aparte mappen of veel jingleprofielen.

# Rotation One 1.4.14

## Database performance & stability

- DatabaseGrid gebruikt expliciete rij- en kolomvirtualisatie met recycling.
- De mappenboom wordt niet langer O(n²) opgebouwd; child-lookups worden vooraf opgebouwd.
- De database heeft een snelle mapindex, zodat mapselecties niet bij elke klik alle songs opnieuw hoeven te splitsen.
- Zoeken is 220 ms gedebounced: niet meer 26.000+ songs scannen bij elke toetsaanslag.
- Songdetails, muziekredactie-analyse en waveform laden pas na een korte stabiele selectie en eerdere loads worden geannuleerd.
- De waveform wordt tijdens afspelen niet meer volledig opnieuw getekend; alleen de playhead-overlay beweegt.
- De Bulk Editor bouwt de zware mapboom pas wanneer mapkoppelingen effectief worden ingeschakeld.
- De Bulk Editor zoekt gedebounced en gebruikt een ID-index voor parentfolders.
- Grote bulkmutaties lopen op een worker thread; alleen de uiteindelijke UI-refresh gebeurt op de UI-thread.
- Foldertree-selectie blijft behouden bij refresh, zodat Rotation One niet onnodig terugvalt naar 'Alle songs'.
- Grote projectcache wordt buiten de UI-thread gelezen en JSON-deserialisatie gebeurt op een worker thread.
- Bij project- en mAirList-import wordt de DataGrid tijdelijk losgekoppeld, zodat 26.000 collection-change events niet naar WPF worden gestuurd.
- Recoverable UI-exceptions worden gelogd en opgevangen; logbestand: %LocalAppData%\VersuzMusicPlanner\Logs\rotationone-errors.log.
- Het bestaande station-, playlist-, template-, XML- en weekkopiegedrag uit 1.4.13 blijft behouden.

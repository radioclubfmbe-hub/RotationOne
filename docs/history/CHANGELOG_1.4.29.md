# Rotation One 1.4.29 – Weekly Lists & Position Balance

## Wekelijkse hitlijsten rechtstreeks in de uurtemplatebouwer
- Nieuw uurtemplate-element **Lijstpositie**.
- Kies de algemene lijstfamilie, bv. `Top 50`, plus de vaste positie `#50`, `#49`, enz.
- De planner gebruikt op basis van de playlistdatum automatisch de editie met exact hetzelfde ISO-weeknummer en ISO-jaar.
- Er is bewust geen fallback naar de vorige week. Is week 33 nog niet klaar, dan blijft week 33 als zichtbare placeholder staan.
- Een ontbrekende lijstpositie reserveert tijdelijk 03:30 zodat de uurstructuur/reclamepositie bruikbaar blijft totdat de echte lijst wordt ingeladen.
- Zodra de weeklijst klaar is: rechtermuisknop in de playlist → **Deze lijstpositie opnieuw inladen**, **Alle lijstposities van dit uur opnieuw inladen** of **Alle lijstposities van deze dag opnieuw inladen**.
- Herladen vervangt uitsluitend de lijstitems. Gewone muziek, jingles, Advertising en handmatige playlistvolgorde worden niet opnieuw gepland; alleen de noodzakelijke timing na een gewijzigde songduur schuift mee tot een echt hard TOTH/nieuwsanker.
- Lijstitems bewaren lijstfamilie en positie in `.vmp`, zodat een later geopende playlist opnieuw aan de juiste weekeditie gekoppeld kan worden.
- Werkelijke gekoppelde lijst-songs exporteren als gewone mAirList database/file-items; nog niet gekoppelde placeholders blijven duidelijk herkenbaar als technische dummy met exportwaarschuwing.

## Tune of the Week natuurlijker in de rotatie
- **Plays per dag** en de aparte verplichte uurspreiding zijn uit de Tune of the Week-interface gehaald.
- De Tune volgt nu de gewone minimum-/doelrotatie van de gekozen song en het stationprofiel.
- Staat de Tune al vanzelf in een normale hitpositie, dan behoudt Rotation One die plek en koppelt alleen de Tune-jingle; er wordt geen tweede Tune geforceerd.
- Als een normale hitpositie moet worden vervangen, kiest Rotation One niet langer altijd de eerste passende positie.
- Positiekeuze varieert doorheen de dag en bestraft de eerste song van het uur en een positie direct na Advertising.
- De gekozen Tune-positie bewaart de onderliggende muziekblok-/positiegegevens zodat dezelfde Tune niet telkens op exact dezelfde templatepositie terechtkomt.

## Algemene song-positionering
- Normale muziekitems bewaren nu hun muziekblok, positie en context (`FirstMusic`, `AfterAdvertising`, `Normal`).
- De kandidaat-score bestraft dezelfde song wanneer die in recente playlists opnieuw op exact hetzelfde template-slot dreigt te komen.
- Extra sterke variatie voor `AfterAdvertising`: een song die recent al meteen na de pub stond, krijgt daar volgende keren een duidelijke scorestraf.
- Dit is een voorkeur, geen harde blokkade: kleine categorieën blijven planbaar.
- De positiecontext wordt in `.vmp` opgeslagen en blijft dus beschikbaar na afsluiten/heropenen.

## Compatibiliteit
- Oude Tune-profielen met `ExactHoursCsv`/`PlaysPerDay` blijven zonder dataverlies laden, maar die legacyvelden sturen vanaf 1.4.29 de Tune-planning niet meer.
- Bestaande uurtemplates, Advertising B1→blok 1-koppeling, deferred advertising, Pub In/Out en de rule-based jingleplanner blijven behouden.

# Rotation One 1.1.4 – Maximum Planning Performance

- Planning gebruikt onmiddellijk alle logische CPU-kernen voor kandidaatvalidatie en scoring.
- ThreadPool wordt bij start van een planning vooraf opgeschaald, zodat workers niet langzaam hoeven op te starten.
- Het proces draait tijdens planning tijdelijk op AboveNormal en wordt daarna veilig teruggezet.
- Historiek en reeds geplande items worden één keer per templatepositie opgebouwd en hergebruikt voor alle kandidaten.
- Dezelfde kandidaat wordt niet langer een tweede keer volledig gescoord bij de uiteindelijke keuze.
- Variatie kiest uitsluitend uit de hoogst gescoorde, reeds geldige kandidaten; harde regels blijven onaangetast.
- In Maximum-modus wordt de WPF-interface minder vaak volledig ververst, terwijl annuleren per uur beschikbaar blijft.
- Geen kwaliteitsregels, rotatieregels, artist/title separation, stationregels, jingles, TOTH of advertentieankers worden overgeslagen.

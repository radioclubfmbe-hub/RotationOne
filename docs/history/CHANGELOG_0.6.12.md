# Versuz Music Planner 0.6.12 Studio

- Leest template-inhoud rechtstreeks uit de `xmldata`-velden van `templates`, `musictemplates` en `transitiontemplates`.
- Houdt de oudere `item_containercontent`-route als tweede importmethode.
- Leest mAirList cue- en mixpunten uit `item_cuemarkers`, `item_cuedata` en waar beschikbaar `items.xmldata`.
- Ondersteunt Cue In, Fade In, Ramp/Intro 1-3, Hook In/Fade/Out, Loop In/Out, Outro, Start Next, Fade Out/End, Cue Out, Preroll en Anchor.
- Toont bij elk markerpunt de bron.
- Waveform is klikbaar: klikken verplaatst de speler en start het afspelen vanaf die positie.
- Oranje playhead met actuele tijd beweegt tijdens afspelen.
- Muziekblokvelden verduidelijkt: primaire selectie, echte fallback en uitsluiting.
- Folder-ID's uit template-XML worden waar mogelijk vertaald naar het volledige hiërarchische mAirList-mappenpad.

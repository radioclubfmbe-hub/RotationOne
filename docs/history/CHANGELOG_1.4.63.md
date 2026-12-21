# Rotation One 1.4.63 – Hook Overview Template Fix

## Uurtemplate – Hookoverzicht
- Herstelt de ontbrekende lijstkeuzes voor het element `Hookoverzicht`. In 1.4.62 werden alleen referenties van type `Lijstpositie` opgebouwd, waardoor de keuzelijst voor `Hookoverzicht` leeg bleef.
- Nieuwe Hookoverzicht-elementen starten correct met `Top 50` en triggerpositie `#10` in plaats van de foutieve placeholder `Hookoverzicht` / positie `#1`.
- Bestaande foutief aangemaakte 1.4.61/1.4.62-elementen met referentie `Hookoverzicht` worden bij selectie automatisch hersteld naar `Top 50` / `#10`.
- De uurtemplatelijst toont nu duidelijk `#10` en bijvoorbeeld `Top 50 • overzicht vóór #10`.

## Elementeigenschappen
- Bij Hookoverzicht wordt `Muziekbron` niet meer als lege, irrelevante optie getoond.
- De labels veranderen naar `Lijst / hitlijst` en `Overzicht vóór #`.
- De volledige lijst met beschikbare hitlijstfamilies is nu selecteerbaar.
- Nieuw zichtbaar Hookoverzicht-paneel toont en bewerkt de per-lijstinstellingen:
  - aan/uit;
  - automatische triggerposities;
  - aantal hooks;
  - afgelopen/komende songs;
  - maximale hookduur (1–10 sec.);
  - nummerjingle vóór iedere hook;
  - nummerjinglemap;
  - huidig effect/stinger;
  - live tekstvoorbeeld van de uiteindelijke volgorde;
  - welke lijsteditie op basis van de werkdatum wordt gebruikt.
- `Hook-MP3's maken` maakt/ververst de hooks voor alle gekoppelde songs van de gekozen editie rechtstreeks vanuit het uurtemplate.
- `Open volledige lijstinstellingen` springt rechtstreeks naar LIJSTEN en opent de sectie Automatische hooks / overzicht om het effect/stinger uit de bibliotheek te kiezen of te wissen.

## Planner
- Een expliciet `Hookoverzicht` in een uurtemplate gebruikt zijn gekozen positie zelf als trigger. De automatische trigger-CSV blijft alleen een extra triggermechanisme voor de directe lijstplanner.
- De masterinstelling `Hookoverzichten voor deze lijst gebruiken` blijft per lijsteditie bepalend.
- De bestaande volgorde Nummer X → hook #X → effect → volgende Nummer X blijft behouden.

## Controle
- XAML is als XML gevalideerd.
- Projectbreed gecontroleerd op de Hookoverzicht-referenties, lijstkeuzes, defaults, save/load en mAirList-exportpad.
- In deze Linux-sandbox is geen .NET/WPF SDK aanwezig; de echte `dotnet build/publish` moet daarom op Windows worden uitgevoerd.


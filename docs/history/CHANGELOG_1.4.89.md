# Rotation One v1.4.89

## Planner – automatische volgende kandidaat

- Een muziekblokpositie stopt niet meer na één onbruikbare/laat afgewezen kandidaat.
- De normale kandidaatpool blijft de snelle hoofdroute.
- De gekozen kandidaat wordt finaal opnieuw gecontroleerd.
- Als die kandidaat niet meer geldig is of niet voor het volgende anker past, probeert Rotation One automatisch kandidaat 2, 3, 4, enz.
- Als de normale pool onverwacht leeg eindigt, volgt een exhaustieve rescue-scan over de primaire bron en daarna de ingestelde AlternateCategoryFallback-bronnen.
- Een FOUT-item wordt pas gemaakt wanneer de finale evaluator werkelijk geen geldige kandidaat kan vinden.
- De primaire muziekblokbron houdt altijd voorrang; een fallbackcategorie kan geen geldige primaire kandidaat verdringen.

## Kandidaatanalyse – geen vals “GELDIG” meer

- De kandidaatweergave gebruikt nu naast de zichtbare afwijsredenen ook exact `PassesHardRules`.
- Universele itemplanning wordt nu ook als concrete blokkering uitgelegd: automatische planning uit, station/dag/programma/tijdvenster, minimumrust en maximum per uur.
- Daardoor kan een song niet meer groen als `GELDIG` verschijnen terwijl de planner hem intern toch afwijst.
- De rechtermuisknop-audits “Waarom gekozen?” en “Afgewezen alternatieven” gebruiken dezelfde finale geldigheidscontrole.

## Niet ingevulde muziekposities – performance

- Analyse draait asynchroon zodat het venster bruikbaar blijft.
- Nieuwe voortgangsbalk met teller, percentage, huidig tijdstip en kandidaatenaantal.
- Nieuwe knop `Annuleren`.
- Eerst worden uitsluitend echte FOUT-muziekposities verzameld; gevulde posities worden niet opnieuw doorgerekend.
- Historiek, vorige-muziek-snapshot, fast snapshot en regelcatalogus worden één keer per foutpositie hergebruikt voor alle kandidaten.
- De zware volledige plannerscore wordt niet meer voor honderden auditkandidaten op de achtergrond berekend.
- Een oude foutpositie die volgens de huidige regels wél geldige alternatieven heeft, wordt expliciet geclassificeerd als `Planner had geldige alternatieven – automatisch herstelbaar`.

## Regels – bestaande regeltype wijzigen

- `Regeltype` in `Regel bewerken` is niet langer read-only.
- Het is nu een echte dropdown met alle beschikbare regeltypes.
- Bij het wijzigen van het type worden de invoervelden direct opnieuw opgebouwd voor het gekozen type.
- Metadata-, qualifier-, primaire en secundaire velden verschijnen alleen wanneer het nieuwe type ze gebruikt.
- Verborgen oude qualifier/metadata/secundaire waarden worden bij opslaan opgeschoond, zodat oude instellingen niet stiekem op het nieuwe regeltype blijven hangen.

## Tune of the Week

De v1.4.86–v1.4.88 bescherming blijft behouden: `nummerjingle (indien van toepassing) → TOTW-jingle → TOTW-song`, met niets tussen de TOTW-jingle en de song, ook niet na Advertising/TPI-sync.

## Technische controle

- Projectversie, FileVersion, AssemblyVersion, save-format, issue-info en mAirList metadata bijgewerkt naar 1.4.89.
- MainWindow.xaml is geldige XML.
- 392 unieke XAML-eventhandlers gecontroleerd; 0 ontbrekend.
- RuleKind-catalogus: 120 enumtypes en 120 UI-keuzes.
- Nieuwe C#-bestanden en gewijzigde bestanden hebben gebalanceerde haakjes/accolades in de statische syntaxcontrole.
- Een echte Windows/WPF `dotnet publish` kan in deze Linux-container niet worden uitgevoerd omdat de .NET SDK hier niet aanwezig is. De uiteindelijke compilercontrole moet daarom nog op Windows gebeuren.

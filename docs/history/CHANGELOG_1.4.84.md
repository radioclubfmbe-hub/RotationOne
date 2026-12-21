# Rotation One 1.4.84 – UI Cleanup + Fouten & Feedback

## Visuele dark-theme cleanup
- DatePicker-tekstvelden zijn nu volledig donker gethematiseerd.
- Calendar-popups hebben een donkere achtergrond, lichte tekst en duidelijke hover/selected/today-states.
- De seizoensplanning gebruikt een compactere responsieve layout en vermijdt onnodige horizontale scrolling op normale schermbreedtes.
- Extra contexttekst toegevoegd in de Muziekkalender zodat een leeg profieloverzicht niet meer onduidelijk aanvoelt.

## Nieuwe hoofdnavigatie
De oude automatisch wrappende rij tabs is vervangen door een vaste, gegroepeerde navigatiebalk:
- Muziek & Planning: Database, Templates, Rules, Playlists, Lijsten, Seizoenen
- Productie & Controle: Mix Editor, DJ Studio, Analyse, Reports
- Uitzending: Advertising, TOTH, Jingles, Tune of Week
- Beheer & Support: Stations, Settings, Gebruikers, Fouten & feedback

De tabheaders zelf worden niet meer als een tweede rommelige menu-laag getoond. De bestaande schermen en tabobjecten blijven behouden; alleen de hoofdnavigatie is vervangen.

## Nieuw: Fouten & feedback
Iedere ingelogde gebruiker kan nu een fout of feedbackmelding registreren met:
- gebruiker en station
- module/onderdeel
- ernst
- korte titel en beschrijving
- stappen om het probleem opnieuw te krijgen
- verwacht resultaat en werkelijk resultaat
- optionele screenshot/log/bijlage
- status en opvolgnotitie

Meldingen worden mee in het .vmp-project opgeslagen. Ze kunnen worden gefilterd, gezocht, gemarkeerd als Bekeken / In behandeling / Opgelost en als tekst naar het klembord worden gekopieerd.

## Projectcompatibiliteit
- Oude projecten zonder foutmeldingen blijven geldig; de nieuwe lijst wordt bij laden automatisch leeg geïnitialiseerd.
- Save format en RotationOneVersion markers zijn verhoogd naar 1.4.84.

# Rotation One 1.4.5 — Station Isolation & Database Cache

## Stations volledig gescheiden
- Wisselen van station leegt eerst alle actieve playlist-, mix- en detailselecties.
- Uren en periodeplannen worden per station in een aparte werkcontext bewaard.
- Uurtemplates, muziekblokken, TOTH, Tune of the Week, jingleprofielen, regels en keuzelijsten worden opnieuw gefilterd voor het actieve station.
- Zoekvakken in Templates kunnen niet langer ongemerkt templates van andere stations terug tonen.
- Playlistkeuzes vallen niet meer terug op een willekeurig template van een andere zender.

## Snelle lokale databasecache
- De grote mAirList `.mldb` wordt alleen nog gelezen wanneer de gebruiker bewust **Database herladen** kiest; de eenmalige import loopt op de achtergrond zodat het venster blijft reageren.
- Bij de eerste import wordt een volledige Rotation One-projectcache gemaakt met songs, mappen, stations, templates, cuepunten, draaibeurten en lokale metadata.
- Positieve mAirList-item-ID's worden nu correct uit de projectcache teruggeladen; oudere versies konden daardoor bij heropenen 0 songs tonen.
- Alle geïmporteerde mappen en template-definities worden voortaan in de cache bewaard.
- Projectbestanden worden compact en atomair opgeslagen voor sneller openen en minder risico op een half geschreven bestand.
- Nieuwe knoppen: **Databasebestand kiezen/vervangen**, **Database herladen** en **Cachemap openen**.
- De bovenste knop **Database** opent voortaan het databasescherm en start niet meer per ongeluk een volledige import.

## Leesbaarheid
- ComboBoxen gebruiken een expliciet donker WPF-template, ook voor de geselecteerde waarde en uitgeschakelde toestand.
- Dropdownitems blijven donker met lichte tekst; geen witte tekst op een witte standaardachtergrond.

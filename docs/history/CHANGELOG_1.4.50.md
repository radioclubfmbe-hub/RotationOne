# Rotation One 1.4.50 – Maximum Period Compile Fix

## Fix
- Herstelt compilefout `CS0103` in `ExplainHardRuleBlocks`: de 1.4.49-optimalisatie verwees daar per ongeluk naar `activeRulesSnapshot`, een parameter die alleen bestaat in de hot-path methods `PassesHardRules` en `ScoreSong`.
- `ExplainHardRuleBlocks` gebruikt opnieuw zijn eigen `ActiveRules(...)`-selectie. Dit is de juiste semantiek voor de analysetekst en verandert de daadwerkelijke planningsregels niet.
- Alle 1.4.49 performance-optimalisaties voor periodeplanning blijven behouden.
- Geen enkele separation-, rotatie-, metadata-, same-hour-, artiest- of titelregel is uitgeschakeld.

## Build
De fout op `MainWindow.xaml.cs` rond regel 1435 is hiermee verwijderd. De bestaande warnings zijn niet-blockerend.

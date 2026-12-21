# Versuz Music Planner 0.6.84 – Hitlijst startup fix

- Opgelost: `ChartPresetBox_SelectionChanged` kon tijdens het laden van XAML al afgaan voordat `ChartSizeEdit` en `ChartNameEdit` waren aangemaakt.
- Daardoor ontstond een `NullReferenceException` bij het openen van de hitlijstmodule of bij het starten van de toepassing.
- De event-handler negeert voortaan uitsluitend het vroege initialisatie-event en werkt daarna normaal voor Top 30, Top 50, Top 100 en aangepaste lijsten.
- Alle functies uit 0.6.83 blijven behouden.

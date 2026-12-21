# Rotation One 1.1.5 – GPU Accelerated Mix Editor

- De statische waveformtijdlijn wordt als bitmaplaag gecachet zodat WPF die via de compositielaag/GPU kan hergebruiken.
- De cursor staat op een aparte overlaylaag en veroorzaakt niet langer een redraw van alle waveforms.
- De cursor beweegt via een RenderTransform in plaats van X1/X2-layoutupdates.
- De brede sleepzone en tijdtekst worden begrensd bijgewerkt om layoutdruk te verminderen.
- Audio blijft vooraf naar een lokale snapshot gemengd; GPU-versnelling geldt voor de visuele tijdlijn, terwijl audio-mixing op de CPU gebeurt.
- Alle functies uit 1.1.4 blijven behouden.

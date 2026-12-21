# 0.6.49 – True Transition Preview & Smooth Drag

- Vanaf cursor zoekt nu altijd naar de exacte relatieve positie, ook wanneer hetzelfde audiobestand al geopend was.
- Overgangspreview gebruikt twee onafhankelijke audiospelers en laat overlap, gain, fade-in, fade-out en curve werkelijk horen.
- De cursor volgt de echte gezamenlijke overgangstijdlijn.
- Slepen start niet langer een DataGrid SelectionChanged-hertekening op MouseDown; daardoor blijft het waveformblok onder de muis en beweegt het vloeiender.
- Selectie en volledige redraw gebeuren pas na MouseUp.

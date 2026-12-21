# Rotation One 1.3.2 – Smooth Cursor Performance

- Cursorpositie wordt nog steeds op schermtempo bijgewerkt, zonder de statische tijdlijn opnieuw te tekenen.
- De cursorhoogte wordt niet langer elk frame opnieuw toegewezen; dit voorkomt onnodige WPF-renderinvalidaties.
- Tijdlabel en cue-/mixpuntwerkbalk worden minder vaak bijgewerkt zodat tekstlayout de cursor niet onderbreekt.
- Automatisch horizontaal volgen is rustiger en activeert pas dicht bij de schermrand.
- Scrollposities worden op hele pixels gezet om wazige tussenframes en microstotteren te vermijden.
- Dubbelklik-seek, direct slepen, cuepunten, vectorlabels en tijdliniaal blijven behouden.

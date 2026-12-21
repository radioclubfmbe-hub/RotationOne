# Versuz Music Planner 0.6.92

## Build fix

- Herstelt CS1061 in de Mix Editor: `PlaylistItem` heeft geen `FadeOutOffsetSeconds`.
- Bij het verslepen van de Fade Out-marker wordt nu de bestaande `FadeOutSeconds` correct bijgewerkt als de duur tussen Fade Out en Cue Out.
- Start Next, Cue In, Cue Out en de bestaande Song Intelligence- en pre-renderfuncties blijven behouden.

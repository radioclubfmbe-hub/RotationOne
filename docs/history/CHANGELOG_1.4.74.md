# Rotation One 1.4.74

- Algemene hook segue-instellingen toegevoegd aan Settings.
- Fysieke hookfade en Start Next lead zijn centraal instelbaar voor alle hooks.
- Nieuwe standaard: 0,35 s fysieke fade en Start Next 0,75 s vóór Hook Fade (ongeveer 1,10 s overlap tot Cue Out).
- Start Next, Fade Out fallback, gain-overname en MMD-refresh vóór export zijn afzonderlijk schakelbaar.
- Bestaande hook-MMD bestanden kunnen in één keer worden herschreven.
- Wijziging van fysieke fade maakt alleen de hook-audiocache ongeldig; een Start Next-wijziging vereist geen MP3-render.
- Fade Out fallback staat nu op hetzelfde vroege seguepunt als Start Next, zodat een mAirList File/TPI-workflow die Start Next mist toch geen stilte laat vallen.
- Alle hooktypes gebruiken dezelfde centrale instellingen: hitlijst-overzichten, Coming Up en losse hookclips.

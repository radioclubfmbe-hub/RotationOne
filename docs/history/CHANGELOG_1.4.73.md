# Rotation One 1.4.73 – Tight Hook Segue / mAirList Dual Trigger

## Waarom deze versie
In mAirList was bij sommige via TPI/File ingeladen hooks nog een klein hoorbaar gaatje zichtbaar. In de Mix Editor verscheen soms alleen Fade Out/Cue Out en werd de Start Next uit de companion MMD niet consequent als effectieve overgang gebruikt.

## Wijzigingen
- Start Next voor hooks staat nu standaard ongeveer 0,18 s vóór Hook Fade (geschaald bij zeer korte hooks).
- Companion hook-MMD schrijft naast StartNext ook FadeOut op Hook Fade en FadeEnd op Hook Out/Cue Out.
- Hierdoor is er een dubbele, mAirList-native fallback: Start Next start de volgende item vroeg; als die marker bij TPI/File-import niet wordt meegenomen, start Fade Out in AUTO alsnog het volgende item.
- De fysieke korte fade in de hook-MP3 blijft behouden.
- Hitlijst-hookoverzichten en Coming Up-hooks gebruiken exact dezelfde segue-logica.
- De exacte MLP-export bevat zowel Start Next als Fade Out voor hookitems.
- Bestaande gecachte hook-MP3's hoeven niet opnieuw gerenderd te worden; de companion MMD wordt bij gebruik opnieuw gesynchroniseerd.

## Verwacht resultaat in mAirList
Bij een hook van ongeveer 10 s: Start Next rond 9,47 s, Hook Fade/Fade Out rond 9,65 s, Fade End/Hook Out/Cue Out rond 10,00 s. De volgende nummerjingle/effect/hook start dus al vóór de uitgaande hook volledig stil is.

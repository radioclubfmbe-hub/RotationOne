# Rotation One 1.4.47 – Universal Collaboration Separation

## Wat is aangepast
- De artiestdeelnemer-herkenning is nu volledig generiek en bevat geen hard-coded artiestnamen.
- Samenwerkingen worden automatisch herkend via o.a. `feat.`, `ft.`, `featuring`, `with`, `w/`, `&`, `and`, `x`, `×`, `vs.`, `versus`, `presents`, `pres.`, `meets`, `b2b`, `+`, `;`, `|` en een gespatieerde `/`.
- Meervoudige credits werken ook, bijvoorbeeld `A, B & C` of `A feat. B x C`.
- Een slash zonder spaties blijft onderdeel van de artiestnaam, zodat bijvoorbeeld `AC/DC` niet wordt opgesplitst.
- Komma's worden alleen als participant-separator gebruikt wanneer de credit ook andere duidelijke multi-artist syntax bevat. Daardoor blijft bijvoorbeeld `Tyler, The Creator` één artiest-identiteit.
- Accenten en typografische verschillen worden genormaliseerd: `Beyoncé` en `Beyonce` delen dezelfde scheduler-identiteit.
- De volledige artist credit blijft óók als identiteit bewaard naast de opgesplitste deelnemers.
- De centrale `ArtistIdentityService` wordt gebruikt door harde artiestseparation, artist plays/hour, score/separation, kandidaatanalyse en de snelle artiest-historie-index.
- Imaging/jingles blijven buiten song-artiestseparation wanneer het itemtype-profiel artiestregels voor imaging uitschakelt.

## Voorbeelden
- `Purple Disco Machine & The Magician` ↔ `Purple Disco Machine` = conflict.
- `Calvin Harris feat. Ellie Goulding` ↔ `Ellie Goulding` = conflict.
- `Tiësto x Ava Max` ↔ `Tiesto` = conflict.
- `A vs. B feat. C` ↔ `C` = conflict.
- `DJ Goja, Jason Derulo & Melody` ↔ `Jason Derulo` = conflict.
- `AC/DC` wordt niet opgesplitst op de slash.
- `Tyler, The Creator` wordt niet puur door de komma opgesplitst.

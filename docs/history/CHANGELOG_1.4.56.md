# Rotation One 1.4.56 – Multi-Station & Loudness Normalization

## Multi-station periodeplanning
- Nieuwe knop **Plan meerdere stations…** in PLAYLISTS > Periode plannen.
- Selecteer één of meerdere concrete stations in één batch.
- Ieder station gebruikt zijn eigen:
  - toewijzingsrooster;
  - uurtemplates en muziekblokken;
  - Rules & Separation;
  - stationrotatie en eigen historiek;
  - TOTH;
  - Tune of the Week;
  - Jingle Planning;
  - Advertising/traffic;
  - playlistcontext.
- Historiek en rules lekken niet tussen stations.
- Geplande dagen buiten het gekozen datumbereik blijven behouden.
- Stations worden bewust veilig na elkaar berekend, zodat de bestaande plannerstate niet tegelijk door meerdere threads wordt gemuteerd. Binnen iedere stationplanning blijft de Maximum/parallel engine alle ingestelde CPU-kernen gebruiken.
- Eén globale voortgangsbalk en Annuleren voor de hele multi-stationbatch.
- Voltooide stations blijven bewaard bij annuleren of een fout.

## R128 playoutnormalisatie
- Nieuw projectdoel **Loudness target (LUFS)**, standaard -16.0 LUFS.
- Nieuwe **peaklimiet**, standaard -1.0 dBFS.
- Nieuwe **maximale boost**, standaard +12.0 dB.
- Na LUFS-analyse berekent Rotation One automatisch de playoutcorrectie:
  - negatieve correctie = zachter;
  - positieve correctie = luider.
- Positieve gain wordt automatisch begrensd door de gemeten sample peak, zodat het ingestelde peakplafond niet wordt overschreden.
- DATABASE toont nu naast LUFS ook **Correctie** en **Na norm.**.
- Metadata toont:
  - gemeten LUFS;
  - playoutcorrectie in dB;
  - verwachte loudness na correctie;
  - verwachte peak na correctie.
- De berekende correctie wordt als mAirList **Amplification** naar de companion MMD geschreven.
- Als geen LUFS-normalisatie beschikbaar is, blijft het bestaande handmatige GainDb-veld de fallback voor Amplification.
- Nieuwe knop **Doel toepassen + MMD bijwerken** herberekent alle reeds geanalyseerde items wanneer het target wordt gewijzigd.
- Nieuwe lokale imports die automatisch op LUFS worden geanalyseerd krijgen meteen ook een normalisatiecorrectie.
- LUFS/peak/normalisatie blijven behouden bij een bewuste mAirList-databaseherlaad en in het .vmp-project.

## Compatibiliteit
- Project save format: 1.4.56.
- Bestaande 1.4.55-projecten blijven laadbaar; voor bestaande LUFS-metingen zonder opgeslagen correctie wordt de correctie bij het openen automatisch berekend.

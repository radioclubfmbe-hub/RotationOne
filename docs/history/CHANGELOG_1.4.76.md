# Rotation One 1.4.76

- Hook-TPI import gebruikt tijdelijk expliciete ImportTasks zonder AutoCue/DatabaseLookup, zodat mAirList de companion MMD-cuepunten niet meer overschrijft.
- Hook-MMD gebruikt jingle-safe cueing: Cue In, Hook In, Start Next, Hook Fade, Hook Out en Cue Out; geen Fade Out/Fade End voor gegenereerde hook-jingles.
- Iedere gerenderde hook wordt zelf op EBU R128 loudness gemeten. De MMD krijgt de eigen Loudness/Peak en een eigen Amplification naar het ingestelde Rotation One loudnessdoel.
- Bij TPI-import laat Rotation One mAirList bovendien Loudness + Normalize uitvoeren als tweede beveiliging voor gelijk volume.
- Bestaande oude hook-MMD's zonder hook-loudness worden bij de eerstvolgende refresh één keer geanalyseerd en daarna hergebruikt.

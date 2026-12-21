Rotation One 1.5.47 FAST WEEK PLANNING

Basis: RotationOne_v1.5.46_FULL_SOURCE_DYNAMIC_EXTERNAL_CUES.

Belangrijk:
- MultiStation jobs op RotationOne.Server kunnen verschillende stations parallel plannen.
- Uren binnen elk station blijven strikt chronologisch.
- Standaard maximaal 2 station-workers; serverconfig ondersteunt 1-4.
- CPU-budget wordt verdeeld over workers en een memory guard kan automatisch terugschakelen.
- Turbo multi-variant planning rendert Coming Up-hooks pas voor de winnende variant.
- Hooks worden procesoverschrijdend gedeeld via een atomische .hookcache.json + exclusieve file-lock, zodat dezelfde hook niet door twee station-workers opnieuw wordt gerenderd.
- Uurcheckpoints blijven crash-safe en publish blijft conflictveilig.

Gebruik voor bestaande installaties de UPDATE-package. Die bevat geen projectdatabase, muziek, gebruikers, licenties of bestaande serverconfig.json.

- Parallelle station-shards hervatten veilige uurcheckpoints bij een retry wanneer snapshot/id/variants nog overeenkomen.

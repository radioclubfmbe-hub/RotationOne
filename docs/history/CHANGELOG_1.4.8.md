# Rotation One 1.4.8 — Music Template XML Assignment Fix

- Corrected mAirList `TemplateAssignments` XML import: IDs now resolve against imported **Music templates / music blocks**, not hour/playlist templates.
- XML import writes only the **Standaard muziekblok** (`MusicTemplate`) column for the selected station.
- Existing **Uurtemplate**, transition, boundary minute and Force Next Hour assignments remain untouched.
- Replace mode clears only the music-template column before applying the XML; merge mode changes only XML-listed day/hour cells.
- XML export now exports the music-template assignment column and original mAirList music-template IDs.
- Original mAirList ID of imported music templates is now persisted in `.vmp` projects, improving stable XML ID mapping after reopening a project.
- UI labels and status messages now explicitly say “muziektemplate XML” to avoid confusion with hour templates.

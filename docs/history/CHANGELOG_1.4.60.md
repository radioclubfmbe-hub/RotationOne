# Rotation One 1.4.60 – Strict Jingle Station Isolation

- Fixed a jingle-planning leak where the editor could visually show `Specifieke jingle` / a Christmas folder while the in-memory profile was still in the old default `Automatisch volgens itemregels` mode until `Daypartprofiel opslaan` was clicked.
- `Plan uur`, `Plan dag`, `Plan periode` and multi-station period planning now commit the currently visible jingle profile before planning, just like live template edits.
- Jingle profiles are now strict station profiles during scheduling: legacy `Station = Alle` profiles no longer silently inject jingles into a concrete station. They remain inspectable under `Alle zenders` so they can be explicitly reassigned.
- The Jingle Planning profile list on a concrete station now shows only profiles actually assigned to that station.
- Folder/specific-jingle selections therefore cannot fall back to the global rule-based database pool simply because the user has not pressed the profile-save button yet.
- Existing station-specific minimum-rest, item planning rules and per-hour limits remain active.

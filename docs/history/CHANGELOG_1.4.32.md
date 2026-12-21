# Rotation One 1.4.32 – Visible Song Intelligence

## Song Intelligence UI
- Added a dedicated **Song Intelligence** tab in the database item panel.
- Shows planner metadata in one place: language, combined genres, mood, era, energy, BPM, popularity and year.
- Shows the source for language and popularity.
- Shows MusicBrainz status, recording ID, ISRC and lyrics-language information.
- Shows Last.fm lookup status, match strategy, listeners, plays/scrobbles, tags and URL.
- Shows Discogs release ID, country, label, genres, styles and format.
- Lookup progress and final provider summary are mirrored into the dedicated tab.
- Multi-selection gets a clear message; one selected item shows full provider details.

## Database grid
- Added sortable/read-only columns for popularity source, Last.fm listeners, Last.fm plays, Last.fm tags, Discogs style, Discogs label, Discogs country and ISRC.
- Existing language, genre, mood, era, popularity, energy and BPM columns remain available.

## Planning rules
- No scheduler behavior was removed. The metadata fields exposed in the new tab continue to feed the metadata/language/popularity rules introduced in 1.4.31.
- External providers do not fabricate true audio energy; the Rotation One/audio energy item field remains authoritative.

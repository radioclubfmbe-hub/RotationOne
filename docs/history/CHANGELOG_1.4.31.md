# Rotation One 1.4.31 – Song Intelligence & Metadata Rules

## Database / Song Intelligence
- Added `Language` and `LanguageSource` as persistent song metadata.
- Language can be edited per item and in the Bulk Editor.
- Song Intelligence now keeps MusicBrainz, Last.fm and Discogs lookups independent: one provider error no longer discards metadata already found by another provider.
- Fixed JSON parsing where provider numeric values can arrive as either JSON numbers or strings.
- Last.fm lookup now exposes lookup status, listeners, play count, tags and match strategy, and uses exact, cleaned and search-fallback matching.
- MusicBrainz can additionally try to resolve lyrics/work language.
- Discogs metadata includes release/year, label, country, genres, styles and format.
- Added provider-neutral popularity score (0–100): existing legacy Spotify popularity is preferred; otherwise a conservative Last.fm listeners/play-count score is used.
- Added combined genre readout and derived era. Mood can be conservatively inferred from clear Last.fm tags when empty.
- Existing/manual audio-feature energy remains authoritative; Last.fm/MusicBrainz/Discogs are not treated as a reliable source of true audio energy.

## Scheduler metadata rules
- Added language rules: max same language in a row, max language plays per hour and minimum language separation.
- Added hour caps for genre, mood, era, gender, energy and soundcode.
- Added max-same-in-row rules for mood and soundcode.
- Added min/max filters for BPM, energy, year, popularity, Last.fm listeners and Last.fm play count.
- Added max popular songs per hour, with configurable popularity threshold.
- Added generic metadata rules: require/exclude value, numeric min/max, max same value in a row, max value per hour and minimum value separation.
- Generic metadata field selector includes language, genre, mood, era, gender, energy, BPM, year, popularity, soundcode, category, item type, artist/title group, ISRC, Last.fm metrics/tags, Discogs country/label/genre/style, duration and priority.
- Added popularity and BPM target rules for soft scoring.
- Existing station/day/hour/program/folder/category/song scopes continue to apply to these rules.

## Hour template builder
- Fixed `Nieuw` while a search filter is active. The filter is cleared, the new template is made visible immediately, selected and ready for naming.
- New hour template names are unique (`Nieuw uurtemplate`, `Nieuw uurtemplate 2`, ...).

## Persistence / Bulk
- New language/provider-status fields are saved in `.vmp` and restored on reopen.
- Bulk Edit and Bulk Undo include language + language source.

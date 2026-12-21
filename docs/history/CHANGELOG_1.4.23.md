# Rotation One 1.4.23 – Advertising Block Number Fix

- mAirList hour-template imports now preserve the real advertising block number (1–20).
- Existing .vmp templates are migrated from visible references such as `Advertising blok 4` and `Advertising blok 10`; the old default value 1 no longer overrides that reference.
- Existing saved playlists are repaired on project load by matching their Advertising items to the advertising elements in the active hour template.
- TPI export consequently keeps the correct Advertising title/number at the exact playlist position.
- Block-number parsing no longer truncates values above 4; block 10 remains block 10.

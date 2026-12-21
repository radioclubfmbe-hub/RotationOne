# Rotation One 1.4.12

- Fixes the WPF crash/error `Refresh is not allowed during an AddNew or EditItem transaction` when copying a music template through the 7x24 week matrix.
- Explicitly commits/cancels pending Assignment DataGrid edits before opening the context action and before refreshing the assignment view.
- Assignment refreshes now go through one safe helper instead of refreshing the DataGrid while a ComboBox cell can still be in edit mode.
- The copied music-template assignments are immediately pushed into the active hour/period planning state; Rotation One does not need to be restarted.
- XML music-template import and Monday-to-weekday copy use the same safe refresh path.
- Playlists remain strictly isolated per station; only the standard music-template assignment is copied.

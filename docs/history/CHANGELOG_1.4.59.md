# Rotation One 1.4.59 – Jingle Station Browser & Scroll

- JINGLE PLANNING is wrapped in a full horizontal/vertical ScrollViewer, so the lower profile controls remain reachable on smaller screens.
- New jingle profiles are now explicitly created for the currently active station; creating one while "Alle zenders" is active is blocked with a clear message.
- The profile list now shows both profile name and its station/program layer.
- The station field is now a non-editable station selector with a dedicated "Koppel aan actief station" action.
- The UI shows a clear station-context banner and warns visibly about legacy global ("Alle") profiles.
- Changing the station selector refreshes the available hour/music-template choices for that station.
- Jingle minimum-rest lookup is explicitly station-scoped, preventing another station's jingle history from influencing the current station.
- Existing global jingle profiles remain readable for backwards compatibility, but new profiles are station-bound by default.

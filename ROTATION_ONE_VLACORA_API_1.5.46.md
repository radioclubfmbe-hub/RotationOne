# Rotation One VLACORA / Playout API — 1.5.46 addendum

De bestaande dynamic external resolver is backwards-compatible uitgebreid met actuele cue-metadata. Clients die de nieuwe velden niet kennen kunnen ze negeren.

Nieuwe velden in de resolve-response: `cueRevision`, `cueSource`, `cueInSeconds`, `fadeInSeconds`, `startNextSeconds`, `fadeOutSeconds`, `fadeEndSeconds`, `cueOutSeconds`.

`cueSource = mmd` betekent dat de waarden uit de companion MMD van de huidig geresolvde externe audio komen. `cueSource = safe-full-file` betekent dat Rotation One geen autoritaire actuele sidecar-cues heeft en de playoutclient zijn veilige actuele-file fallback moet gebruiken.

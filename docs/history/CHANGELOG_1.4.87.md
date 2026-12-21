# Rotation One 1.4.87 — Compile Fix + Protected TOTW

## Compilefix
- Opgelost: `CS0103` in `MainWindow.Audit186.cs` rond de bronfilter van **Niet geplaatste songs**.
- De auditcode riep `HasFolderId(...)` aan, maar die helper bestond alleen lokaal binnen `CandidateSongs(...)` en was daardoor buiten die methode niet zichtbaar.
- De audit gebruikt nu de bestaande centrale helper `SongIsInFolder(song, folder.Id)`.

## Behouden uit 1.4.86
- Protected Tune of the Week-paar: `TOTW-jingle -> TOTW-song`.
- Geen advertising, TOTH, gewone jingle, sweeper, command of ander item tussen TOTW-jingle en TOTW-song.
- Als de Tune ook een hitlijsttrack is: `nummerjingle -> TOTW-jingle -> TOTW-song`.
- Finale TOTW-controle na normale uurplanning en opnieuw na Advertising/TPI-sync.
- Song/artiest/categoriegeschiedenis en regelaudit vanuit playlists.
- Niet geplaatste songs / Song exposure met afwijsredenen en planner-evaluator.

## Buildopmerking
De 16 getoonde CS04xx/CS86xx-waarschuwingen zijn waarschuwingen en blokkeren `dotnet publish` niet. In deze fix zijn ze bewust niet functioneel gewijzigd om regressies in bestaande werkende onderdelen te vermijden.

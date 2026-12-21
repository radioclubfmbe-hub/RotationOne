# Rotation One 1.4.6 — Shared Templates & Playlist Selection

- Playlists blijven strikt per station geïsoleerd; deze logica uit 1.4.5 is bewust behouden.
- Uurtemplates en muziektemplates vormen nu een gedeelde bibliotheek: templates van een andere zender blijven zichtbaar en kunnen bewust worden toegewezen.
- In de templatebibliotheek staat het bron/eigenaar-station onder elke template zodat herkomst duidelijk blijft.
- Zoekvelden zoeken nu ook op bronstation.
- Toewijzingsrooster en handmatige templatekeuzes mogen een template uit de gedeelde bibliotheek kiezen. Automatische station-fallbacks blijven station-specifiek om ongewenste kruisbestuiving te vermijden.
- PlaylistGrid erft opnieuw de globale DataGridRow-stijl en heeft een expliciete paarse IsSelected-trigger; één of meerdere geselecteerde playlistitems zijn weer duidelijk paars.

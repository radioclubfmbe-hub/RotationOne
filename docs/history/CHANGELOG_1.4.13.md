# Rotation One 1.4.13

## Separate Hour & Music Template Week Copy

- Het contextmenu in **Templates → Toewijzingsrooster** bevat nu twee afzonderlijke acties:
  - **Uurtemplate kopiëren naar andere uren…**
  - **Muziektemplate kopiëren naar andere uren…**
- Beide acties gebruiken dezelfde veilige 7×24-weekmatrix.
- Uurtemplate-kopie wijzigt uitsluitend `PlaylistTemplate` / de kolom **Uurtemplate**.
- Muziektemplate-kopie wijzigt uitsluitend `MusicTemplate` / de kolom **Standaard muziekblok**.
- Overgang, eindminuut, Forceer en bestaande playlists blijven onaangeroerd.
- Na toepassen wordt de actieve planning direct opnieuw gekoppeld, zonder herstart.
- De veilige DataGrid edit/refresh-afhandeling uit 1.4.12 blijft behouden.

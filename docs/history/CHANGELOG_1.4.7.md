# Rotation One 1.4.7 — XML Assignment Import

- Importeert mAirList `TemplateAssignments` XML rechtstreeks in het Toewijzingsrooster.
- XML zonder station wordt uitsluitend toegepast op het station dat in het toewijzingsrooster geselecteerd is.
- Ondersteunt `Template`, `Hour` (0–23) en `Day` (1=maandag … 7=zondag).
- Template-ID wordt gekoppeld aan de originele mAirList playlisttemplate-ID in de gedeelde templatebibliotheek.
- Keuze tussen volledige vervanging van de uurtemplate-kolom of samenvoegen met het bestaande rooster.
- Muziekblok, overgang, eindminuut en Forceer blijven ongemoeid.
- Duidelijk importverslag met niet-gevonden template-ID's en ID→naam-koppelingen.
- Accepteert ook XML dat uit een browserweergave gekopieerd is met een voorloopstreepje voor de root-tag.
- Export naar hetzelfde `TemplateAssignments` XML-formaat toegevoegd voor templates met een originele mAirList-ID.
- Playlist-isolatie per station uit 1.4.5/1.4.6 blijft ongewijzigd.

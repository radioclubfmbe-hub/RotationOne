# Rotation One 1.4.40 – Assignment Schedule Save

- Nieuwe knop **Rooster opslaan** in Templates → Toewijzingsrooster.
- De knop commit eerst alle actieve DataGrid-bewerkingen en schrijft daarna het volledige rooster naar het huidige `.vmp`-project.
- Als nog geen projectbestand gekozen is, vraagt Rotation One één keer waar het project moet worden opgeslagen.
- Uurtemplate, standaard muziekblok, overgang, eindminuut en Forceer gebruiken nu expliciete TwoWay-binding zodat keuzes direct in het onderliggende rooster terechtkomen.
- Ook de algemene knop **Opslaan** commit voortaan eerst een eventuele actieve roosterbewerking.
- `SaveProjectToPath` doet dezelfde veiligheidscommit, zodat autosave/afsluiten niet met een oude celwaarde kan opslaan.
- Statusmeldingen maken duidelijk wanneer het rooster gewijzigd maar nog niet opgeslagen is.
- Maak weekmatrix en Maandag → werkdagen markeren het rooster eveneens als gewijzigd.
- Alle plannerregels en de snelle weekplanner uit 1.4.39 blijven ongewijzigd.

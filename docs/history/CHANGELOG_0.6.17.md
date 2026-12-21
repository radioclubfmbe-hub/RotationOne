# 0.6.17

- mAirList template-XML wordt nu vanaf de buitenste DBTemplateItem-wrapper gelezen, zodat TemplateID, FolderID en ItemID niet verloren gaan.
- Muziekblokken 1 t/m 4 worden ook herkend wanneer mapreferenties diep in Block1/Block2/Block3/Block4-collecties staan.
- Uurtemplates tonen `Muziekblok 1`, `Muziekblok 2`, enz. wanneer mAirList een blokindex bewaart.
- Specifieke Item-ID's worden vertaald naar artiest/titel of bestandsnaam.
- XML-inhoud en item_containercontent worden samengevoegd in plaats van dat een gedeeltelijke XML-import de containerimport overslaat.
- De knop Referentie toepassen geeft nu duidelijke feedback en accepteert selectie uit lijst, dropdown of handmatige invoer.

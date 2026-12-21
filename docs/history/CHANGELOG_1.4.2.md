# Rotation One 1.4.2 – Full Contrast Audit

- Verwijdert lokale impliciete stijlen die de donkere applicatiestijlen overschreven.
- DataGrid, TreeView en ListBox hebben altijd een expliciete donkere achtergrond en lichte tekst.
- Expliciete contraststijlen toegevoegd voor TextBlock, Label, PasswordBox, GroupBox, ContextMenu, MenuItem en DataGridCell.
- Scrollbars blijven automatisch beschikbaar zonder de kleuren van hun hostcontrol te vervangen.
- Alle XAML-bestanden statisch gecontroleerd op lichte achtergrond + witte tekstcombinaties.

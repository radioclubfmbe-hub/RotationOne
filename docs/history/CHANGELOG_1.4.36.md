# Rotation One 1.4.36 – Random Folder Compile Fix

- Fixed compiler error CS1628 in `AddRandomFolderItem`: the `ref DateTime cursor` parameter is no longer captured inside a LINQ lambda.
- Random-from-folder planning behavior is otherwise unchanged: candidates still come from the selected folder, are filtered by Rotation One rules, must fit before the next anchor, and are then chosen rule-aware/randomly.
- Version bumped from 1.4.35 to 1.4.36.

# Rotation One 1.4.21

## Compile fix
- Fixes CS0136 in `MainWindow.AdvancedPlanning.cs` during TPI advertising export.
- The local advertising title variable is now `adTitle`, avoiding a name collision with the fallback `title` variable later in the same loop.
- No functional changes to the 1.4.20 single-block advertising export.

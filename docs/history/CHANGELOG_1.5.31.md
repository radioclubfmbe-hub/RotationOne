# Rotation One 1.5.31

- Native Playout API now preserves the original/logical VMP audio path as `SourceMediaPath`, even when Rotation One Server cannot open that drive/share itself.
- Source path selection mirrors the old direct-VMP Playout One behaviour: planned `FileName` first, then song `FileName`, `ManualLocalFileName`, `LocalFileName`, with server-specific paths only as a later fallback.
- Server-side media resolution and the original VMP path are now separate values; failure of `AudioPathMappings`, allowed roots or server file access no longer erases the path sent to Playout One.
- Schedule revision hashing includes source/resolved media paths so path repairs propagate to clients.
- All 1.5.30 API cache/single-flight, TPI export verification and WPF shutdown fixes remain intact.

Recommended pair: Playout One 0.11.7.

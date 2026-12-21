# Versuz Music Planner 0.6.51

- Multitrack preview no longer opens MP3 files through a cross-thread Media Foundation COM reader.
- MP3, WAV and AIFF use dedicated NAudio readers.
- Unsupported formats retain a guarded Media Foundation fallback.
- A failing or damaged audio source is silenced instead of crashing the complete Mix Editor.

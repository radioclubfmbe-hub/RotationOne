# Versuz Music Planner 0.6.54 – Cue-Aware Mix & Database Stability

- Multitrack preview respects imported Cue In and Cue Out markers.
- Start Next markers determine the next planable item start during preview.
- Locked anchors keep their fixed playlist time.
- Fade Out is calculated against Cue Out when available.
- Waveform reader detects the actual audio container instead of trusting the file extension.
- Misnamed MP3/WAV files no longer freeze database browsing or crash waveform loading.
- LocalFileName is preferred consistently for multitrack preview.

# Rotation One 1.5.30

- Native Playout API: bulk hour/song lookup instead of repeated full-tree scans.
- Schedule single-flight/cache per station + normalized hour window; cache invalidates on generation/project/fast-playlist revision.
- Request cancellation is propagated from ASP.NET to schedule construction.
- Fast playlist overlay is batch-hydrated for audio paths and cue markers.
- TPI path pipeline corrected: local staging -> physical Server ExportRoot -> one server-to-playout mapping.
- Remote export is only reported complete after server-side existence and file-length verification.
- WPF shutdown: CompositionTarget.Rendering and UI timers are detached/stopped before HwndTarget teardown; hidden Server Client shutdown uses same path.

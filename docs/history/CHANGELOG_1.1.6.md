# Rotation One 1.1.6 – Full System Turbo

- Maximum is now the default performance profile for new projects.
- Uses all logical CPU cores by default.
- ThreadPool workers and I/O workers are pre-warmed at startup.
- Process priority is raised to AboveNormal when Windows permits it.
- Sustained low-latency GC is enabled for smoother Mix Editor playback and cursor updates.
- Default candidate pool increased to 2500 and planning variants to 15 without skipping hard rules.
- Default memory ceiling raised to 16 GB for large databases and waveform caches.
- Existing GPU waveform and cursor acceleration from 1.1.5 remains enabled.
- The application still catches permission failures so performance tuning cannot block startup.

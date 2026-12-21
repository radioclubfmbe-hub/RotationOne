# Rotation One 1.4.25 – Traffic TPI Compile Fix

- Fix CS0103 in `Services/TpiImporter.cs`: adds `System.Text.RegularExpressions` for traffic-title detection.
- Fix CS0029/CS1662 in `MainWindow.xaml.cs`: advertising duration logging now sums `Duration.TotalSeconds` instead of attempting to sum `TimeSpan` values directly.
- No functional changes to the 1.4.24 exact advertising block matching, station-specific TPI imports, period import, persistence or duration reading.

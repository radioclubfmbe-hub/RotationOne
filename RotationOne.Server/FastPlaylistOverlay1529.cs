using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>
/// Rotation One 1.5.29 – FAST PLAYLIST LANE.
///
/// A remote WPF client can publish only PlannedPlaylists (normally ~1-2 MB gzip for
/// a large production project) before the much larger full .vmp snapshot finishes.
/// This overlay is authoritative for the Playout One schedule API until a newer full
/// project is committed. It never rewrites the central .vmp by itself.
/// </summary>
sealed class FastPlaylistOverlay1529
{
    readonly object _sync = new();
    readonly string _persistPath;
    Dictionary<string, Dictionary<DateTime, Dictionary<int, WebHourResult1516>>> _hours = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, FastPlaylistStationSummary1529> _summaries = new(StringComparer.OrdinalIgnoreCase);
    string _revision = "";
    DateTime _savedUtc;
    DateTimeOffset _appliedUtc;
    bool _active;

    public FastPlaylistOverlay1529(string dataFolder, string projectPath)
    {
        Directory.CreateDirectory(dataFolder);
        _persistPath = Path.Combine(dataFolder, "fast-playlists-overlay-1.5.29.json.gz");
        TryLoadPersisted(projectPath);
    }

    public bool IsActive { get { lock (_sync) return _active; } }
    public string Revision { get { lock (_sync) return _revision; } }
    public DateTime SavedUtc { get { lock (_sync) return _savedUtc; } }
    public DateTimeOffset AppliedUtc { get { lock (_sync) return _appliedUtc; } }

    public string[] Stations()
    {
        lock (_sync) return _summaries.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public FastPlaylistStationSummary1529? Summary(string station)
    {
        lock (_sync)
            return _summaries.TryGetValue((station ?? "").Trim(), out var value) ? value : null;
    }

    /// <summary>
    /// While an overlay is active it is a COMPLETE snapshot. A missing hour therefore
    /// means "no playlist" and must not fall back to an older hour in the central .vmp.
    /// </summary>
    public WebHourResult1516 GetHour(string station, DateTime date, int hour)
    {
        lock (_sync)
        {
            var stationKey = (station ?? "").Trim();
            var h = Math.Clamp(hour, 0, 23);
            if (_active
                && _hours.TryGetValue(stationKey, out var days)
                && days.TryGetValue(date.Date, out var hours)
                && hours.TryGetValue(h, out var found))
                return CloneHour(found);

            return new WebHourResult1516
            {
                Station = stationKey,
                Date = date.Date,
                Hour = h,
                Revision = _revision,
                Exists = false,
                Items = []
            };
        }
    }

    public FastPlaylistApplyResult1529 Apply(FastPlaylistSnapshot1529 snapshot, bool persist = true)
    {
        snapshot.PlannedPlaylists ??= [];
        var nextHours = new Dictionary<string, Dictionary<DateTime, Dictionary<int, WebHourResult1516>>>(StringComparer.OrdinalIgnoreCase);
        var nextSummaries = new Dictionary<string, FastPlaylistStationSummary1529>(StringComparer.OrdinalIgnoreCase);
        var totalHours = 0;
        var totalItems = 0;

        foreach (var stationRow in snapshot.PlannedPlaylists)
        {
            var station = (stationRow.Station ?? "").Trim();
            if (string.IsNullOrWhiteSpace(station) || station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) continue;
            if (!nextHours.TryGetValue(station, out var dayMap)) nextHours[station] = dayMap = new();
            var stationItems = 0;
            var stationHours = 0;
            DateTimeOffset? untilUtc = null;

            foreach (var day in stationRow.Days ?? [])
            {
                var dayKey = day.Date.Date;
                if (!dayMap.TryGetValue(dayKey, out var hourMap)) dayMap[dayKey] = hourMap = new();
                foreach (var sourceHour in day.Hours ?? [])
                {
                    var hourStart = sourceHour.HourStart == default ? dayKey.AddHours(0) : sourceHour.HourStart;
                    var hour = Math.Clamp(hourStart.Hour, 0, 23);
                    var items = new List<WebPlaylistItem1516>();
                    var index = 0;
                    foreach (var source in sourceHour.Items ?? [])
                    {
                        var dto = source.ToWeb(index++);
                        items.Add(dto);
                        stationItems++;
                        totalItems++;
                        var localStart = dto.Start ?? dayKey.AddHours(hour);
                        if (localStart.Kind == DateTimeKind.Unspecified) localStart = DateTime.SpecifyKind(localStart, DateTimeKind.Local);
                        var endUtc = new DateTimeOffset(localStart).ToUniversalTime().AddSeconds(Math.Max(0, dto.DurationSeconds));
                        if (!untilUtc.HasValue || endUtc > untilUtc.Value) untilUtc = endUtc;
                    }
                    var hourRevision = FastRevision(station, dayKey, hour, snapshot.SavedUtc, items);
                    hourMap[hour] = new WebHourResult1516
                    {
                        Station = station,
                        Date = dayKey,
                        Hour = hour,
                        Revision = hourRevision,
                        Exists = true,
                        TemplateName = sourceHour.TemplateName ?? "",
                        MusicTemplateName = sourceHour.MusicTemplateName ?? "",
                        HourNote = "",
                        Items = items
                    };
                    stationHours++;
                    totalHours++;
                }
            }

            nextSummaries[station] = new FastPlaylistStationSummary1529(station, stationHours, stationItems, untilUtc);
        }

        var appliedUtc = DateTimeOffset.UtcNow;
        var revision = "fp-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{snapshot.SavedUtc:O}|{appliedUtc:O}|{totalHours}|{totalItems}|{string.Join(';', nextSummaries.Keys.OrderBy(x => x))}"))).ToLowerInvariant()[..20];

        lock (_sync)
        {
            _hours = nextHours;
            _summaries = nextSummaries;
            _savedUtc = snapshot.SavedUtc;
            _appliedUtc = appliedUtc;
            _revision = revision;
            _active = true;
        }

        if (persist) TryPersist(snapshot, appliedUtc);
        return new FastPlaylistApplyResult1529(revision, snapshot.SavedUtc, appliedUtc, nextSummaries.Count, totalHours, totalItems);
    }

    /// <summary>
    /// Clear the fast overlay only when the durable full-project snapshot is at least as
    /// new as the playlist snapshot. This prevents a slow older .vmp upload from erasing
    /// a newer playlist change that already reached Playout One through the fast lane.
    /// </summary>
    public bool ClearIfFullProjectAtLeast(DateTime fullProjectSavedUtc, string reason = "full project committed")
    {
        lock (_sync)
        {
            if (!_active) return true;
            var fullUtc = fullProjectSavedUtc == default ? default : fullProjectSavedUtc.ToUniversalTime();
            var overlayUtc = _savedUtc == default ? default : _savedUtc.ToUniversalTime();
            if (fullUtc != default && overlayUtc != default && fullUtc < overlayUtc) return false;

            _active = false;
            _hours = new(StringComparer.OrdinalIgnoreCase);
            _summaries = new(StringComparer.OrdinalIgnoreCase);
            _revision = "";
            _savedUtc = default;
            _appliedUtc = default;
        }
        try { if (File.Exists(_persistPath)) File.Delete(_persistPath); } catch { }
        return true;
    }

    public void Clear(string reason = "full project committed") => ClearIfFullProjectAtLeast(DateTime.MaxValue, reason);

    void TryPersist(FastPlaylistSnapshot1529 snapshot, DateTimeOffset appliedUtc)
    {
        try
        {
            var temp = _persistPath + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.SequentialScan))
            using (var gzip = new GZipStream(file, CompressionLevel.Fastest, leaveOpen: false))
                JsonSerializer.Serialize(gzip, new PersistedFastPlaylistSnapshot1529 { AppliedUtc = appliedUtc, Snapshot = snapshot });
            File.Move(temp, _persistPath, true);
        }
        catch { }
    }

    void TryLoadPersisted(string projectPath)
    {
        try
        {
            if (!File.Exists(_persistPath)) return;
            using var file = new FileStream(_persistPath, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.SequentialScan);
            using var gzip = new GZipStream(file, CompressionMode.Decompress, leaveOpen: false);
            var persisted = JsonSerializer.Deserialize<PersistedFastPlaylistSnapshot1529>(gzip);
            if (persisted?.Snapshot is null) return;

            // Compare logical SavedUtc, not filesystem write time. A slow/older full project
            // may be copied after a newer fast playlist snapshot and must not hide that snapshot.
            var projectSavedUtc = ReadProjectSavedUtc(projectPath);
            var overlaySavedUtc = persisted.Snapshot.SavedUtc == default ? default : persisted.Snapshot.SavedUtc.ToUniversalTime();
            if (projectSavedUtc != default && overlaySavedUtc != default && projectSavedUtc >= overlaySavedUtc)
            {
                try { File.Delete(_persistPath); } catch { }
                return;
            }
            Apply(persisted.Snapshot, persist: false);
        }
        catch
        {
            try { File.Delete(_persistPath); } catch { }
        }
    }

    static DateTime ReadProjectSavedUtc(string projectPath)
    {
        try
        {
            if (!File.Exists(projectPath)) return default;
            using var stream = new FileStream(projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan);
            var length = (int)Math.Min(256 * 1024, stream.Length);
            var buffer = new byte[length];
            var read = stream.Read(buffer, 0, buffer.Length);
            var text = Encoding.UTF8.GetString(buffer, 0, read);
            const string marker = "\"SavedUtc\":";
            var i = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return default;
            i += marker.Length;
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            if (i >= text.Length || text[i] != '\"') return default;
            var end = text.IndexOf('\"', i + 1);
            if (end <= i) return default;
            return DateTime.TryParse(text[(i + 1)..end], null, System.Globalization.DateTimeStyles.RoundtripKind, out var value)
                ? value.ToUniversalTime() : default;
        }
        catch { return default; }
    }

    static WebHourResult1516 CloneHour(WebHourResult1516 source) => new()
    {
        Station = source.Station,
        Date = source.Date,
        Hour = source.Hour,
        Revision = source.Revision,
        Exists = source.Exists,
        TemplateName = source.TemplateName,
        MusicTemplateName = source.MusicTemplateName,
        HourNote = source.HourNote,
        Items = source.Items.Select(CloneItem).ToList()
    };

    static WebPlaylistItem1516 CloneItem(WebPlaylistItem1516 x) => new()
    {
        Index = x.Index, SongId = x.SongId, Start = x.Start, Type = x.Type, Artist = x.Artist, Title = x.Title,
        Category = x.Category, FileName = x.FileName, DurationSeconds = x.DurationSeconds, Locked = x.Locked,
        DjNotes = x.DjNotes, PresenterText = x.PresenterText, FadeInSeconds = x.FadeInSeconds,
        FadeOutSeconds = x.FadeOutSeconds, OverlapSeconds = x.OverlapSeconds,
        StartNextOffsetSeconds = x.StartNextOffsetSeconds, GainDb = x.GainDb, Source = x.Source,
        TransitionCurve = x.TransitionCurve, IsSweeper = x.IsSweeper, SweeperBedOffsetSeconds = x.SweeperBedOffsetSeconds,
        SweeperDuckDb = x.SweeperDuckDb, Muted = x.Muted, Solo = x.Solo,
        Markers = new(x.Markers, StringComparer.OrdinalIgnoreCase), ExternalProfileId = x.ExternalProfileId,
        ExternalKind = x.ExternalKind, ExternalStatus = x.ExternalStatus, ExternalSourceFolder = x.ExternalSourceFolder,
        ExternalFilePattern = x.ExternalFilePattern, ExternalUseNewestFile = x.ExternalUseNewestFile,
        ExternalResolveAtPlayout = x.ExternalResolveAtPlayout, ExternalMaxAgeMinutes = x.ExternalMaxAgeMinutes,
        ExternalPreloadMinutes = x.ExternalPreloadMinutes, ExternalPollSeconds = x.ExternalPollSeconds,
        ExternalFallbackMode = x.ExternalFallbackMode, ExternalFallbackFileName = x.ExternalFallbackFileName,
        ExternalDjName = x.ExternalDjName, ExternalRdsText = x.ExternalRdsText,
        ExternalExpectedDurationSeconds = x.ExternalExpectedDurationSeconds
    };

    static string FastRevision(string station, DateTime date, int hour, DateTime savedUtc, IEnumerable<WebPlaylistItem1516> items)
    {
        var raw = $"{station}|{date:yyyyMMdd}|{hour}|{savedUtc:O}|" + string.Join(';', items.Select(x => $"{x.SongId}:{(x.Start.HasValue ? x.Start.Value.ToString("O") : "")}:{x.Title}:{x.StartNextOffsetSeconds:0.###}:{x.FadeOutSeconds:0.###}"));
        return "fh-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant()[..18];
    }
}

sealed class FastPlaylistSnapshot1529
{
    public DateTime SavedUtc { get; set; }
    public List<FastPlaylistStation1529> PlannedPlaylists { get; set; } = [];
}

sealed class FastPlaylistStation1529
{
    public string Station { get; set; } = "";
    public List<FastPlaylistDay1529> Days { get; set; } = [];
}

sealed class FastPlaylistDay1529
{
    public DateTime Date { get; set; }
    public List<FastPlaylistHour1529> Hours { get; set; } = [];
}

sealed class FastPlaylistHour1529
{
    public DateTime HourStart { get; set; }
    public string Station { get; set; } = "";
    public string TemplateName { get; set; } = "";
    public string MusicTemplateName { get; set; } = "";
    public string TransitionTemplateName { get; set; } = "";
    public int BoundaryMinute { get; set; } = 58;
    public bool ForceNextHour { get; set; } = true;
    public string Command { get; set; } = "NEXT HOUR";
    public List<FastPlaylistItem1529> Items { get; set; } = [];
}

sealed class FastPlaylistItem1529
{
    public long? SongId { get; set; }
    public DateTime Start { get; set; }
    public string Type { get; set; } = "Muziek";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string Station { get; set; } = "";
    public string Source { get; set; } = "Planner";
    public string FileName { get; set; } = "";
    public double DurationSeconds { get; set; }
    public bool Locked { get; set; }
    public string PresenterText { get; set; } = "";
    public string DjNotes { get; set; } = "";
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public bool Muted { get; set; }
    public bool Solo { get; set; }
    public bool IsSweeper { get; set; }
    public double SweeperDuckDb { get; set; } = -8;
    public double SweeperBedOffsetSeconds { get; set; }
    public string TransitionCurve { get; set; } = "Lineair";
    public string ExternalProfileId { get; set; } = "";
    public string ExternalKind { get; set; } = "";
    public string ExternalStatus { get; set; } = "";
    public string ExternalSourceFolder { get; set; } = "";
    public string ExternalFilePattern { get; set; } = "";
    public bool ExternalUseNewestFile { get; set; }
    public bool ExternalResolveAtPlayout { get; set; }
    public int ExternalMaxAgeMinutes { get; set; }
    public int ExternalPreloadMinutes { get; set; }
    public int ExternalPollSeconds { get; set; }
    public string ExternalFallbackMode { get; set; } = "";
    public string ExternalFallbackFileName { get; set; } = "";
    public string ExternalDjName { get; set; } = "";
    public string ExternalRdsText { get; set; } = "";
    public int ExternalExpectedDurationSeconds { get; set; }

    public WebPlaylistItem1516 ToWeb(int index) => new()
    {
        Index = index, SongId = SongId, Start = Start, Type = Type, Artist = Artist, Title = Title, Category = Category,
        FileName = FileName, DurationSeconds = DurationSeconds, Locked = Locked, PresenterText = PresenterText, DjNotes = DjNotes,
        FadeInSeconds = FadeInSeconds, FadeOutSeconds = FadeOutSeconds, OverlapSeconds = OverlapSeconds,
        StartNextOffsetSeconds = StartNextOffsetSeconds, GainDb = GainDb, Muted = Muted, Solo = Solo,
        IsSweeper = IsSweeper, SweeperDuckDb = SweeperDuckDb, SweeperBedOffsetSeconds = SweeperBedOffsetSeconds,
        TransitionCurve = TransitionCurve, Source = Source, ExternalProfileId = ExternalProfileId, ExternalKind = ExternalKind,
        ExternalStatus = ExternalStatus, ExternalSourceFolder = ExternalSourceFolder, ExternalFilePattern = ExternalFilePattern,
        ExternalUseNewestFile = ExternalUseNewestFile, ExternalResolveAtPlayout = ExternalResolveAtPlayout,
        ExternalMaxAgeMinutes = ExternalMaxAgeMinutes, ExternalPreloadMinutes = ExternalPreloadMinutes,
        ExternalPollSeconds = ExternalPollSeconds, ExternalFallbackMode = ExternalFallbackMode,
        ExternalFallbackFileName = ExternalFallbackFileName, ExternalDjName = ExternalDjName, ExternalRdsText = ExternalRdsText,
        ExternalExpectedDurationSeconds = ExternalExpectedDurationSeconds, Markers = new(StringComparer.OrdinalIgnoreCase)
    };
}

sealed class PersistedFastPlaylistSnapshot1529
{
    public DateTimeOffset AppliedUtc { get; set; }
    public FastPlaylistSnapshot1529 Snapshot { get; set; } = new();
}

sealed record FastPlaylistStationSummary1529(string Station, int HourCount, int ItemCount, DateTimeOffset? PlaylistUntilUtc);
sealed record FastPlaylistApplyResult1529(string Revision, DateTime SavedUtc, DateTimeOffset AppliedUtc, int StationCount, int HourCount, int ItemCount);

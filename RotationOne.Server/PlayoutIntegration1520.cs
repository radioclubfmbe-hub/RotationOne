using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.SignalR;

/// <summary>
/// Rotation One 1.5.23 native Playout One integration. Rotation One remains the source
/// of truth; Playout One consumes an authenticated seven-day projection and keeps its
/// own local cache so broadcast audio never depends on a live API connection.
/// </summary>
sealed class PlayoutHub1520 : Hub
{
    public static string Group(string station) => "station:" + (station ?? "").Trim().ToLowerInvariant();

    public Task JoinStation(string stationId) => Groups.AddToGroupAsync(Context.ConnectionId, Group(stationId));
    public Task LeaveStation(string stationId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(stationId));
}

sealed class PlayoutHeartbeat1520
{
    public string StationId { get; set; } = "";
    public string EngineStatus { get; set; } = "unknown";
    public string AudioStatus { get; set; } = "unknown";
    public string StreamStatus { get; set; } = "unknown";
    public string DspStatus { get; set; } = "unknown";
    public string NowPlaying { get; set; } = "";
    public string NextPlaying { get; set; } = "";
    public string InstanceId { get; set; } = "";
    public DateTimeOffset SentUtc { get; set; } = DateTimeOffset.UtcNow;
}

sealed class PlayoutPlaybackEvent1520
{
    public string StationId { get; set; } = "";
    public string ScheduleItemId { get; set; } = "";
    public string AssetId { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTimeOffset Utc { get; set; } = DateTimeOffset.UtcNow;
}

sealed record PlayoutStatusSnapshot1520(PlayoutHeartbeat1520 Heartbeat, DateTimeOffset ReceivedUtc)
{
    public bool IsFresh(int timeoutSeconds) => DateTimeOffset.UtcNow - ReceivedUtc <= TimeSpan.FromSeconds(Math.Max(10, timeoutSeconds));
}

sealed class PlayoutStatusRegistry1520
{
    readonly ConcurrentDictionary<string, PlayoutStatusSnapshot1520> _states = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentQueue<PlayoutPlaybackEvent1520> _events = new();

    public void Update(PlayoutHeartbeat1520 heartbeat)
    {
        if (string.IsNullOrWhiteSpace(heartbeat.StationId)) return;
        heartbeat.SentUtc = heartbeat.SentUtc == default ? DateTimeOffset.UtcNow : heartbeat.SentUtc;
        _states[heartbeat.StationId.Trim()] = new(heartbeat, DateTimeOffset.UtcNow);
    }

    public PlayoutStatusSnapshot1520? Get(string station) => _states.TryGetValue(station, out var value) ? value : null;

    public void AddEvent(PlayoutPlaybackEvent1520 evt)
    {
        evt.Utc = evt.Utc == default ? DateTimeOffset.UtcNow : evt.Utc;
        _events.Enqueue(evt);
        while (_events.Count > 500 && _events.TryDequeue(out _)) { }
    }
}

sealed class PlayoutAssetInfo1520
{
    public string AssetId { get; set; } = "";
    public string FileName { get; set; } = "";
    public string MediaPath { get; set; } = "";
    public long Length { get; set; }
    public DateTimeOffset LastWriteUtc { get; set; }
    public string ContentType { get; set; } = "application/octet-stream";
}

sealed class PlayoutAssetRegistry1520
{
    readonly ConcurrentDictionary<string, PlayoutAssetInfo1520> _assets = new(StringComparer.OrdinalIgnoreCase);

    public PlayoutAssetInfo1520 Register(string path)
    {
        var full = Path.GetFullPath(path);
        var file = new FileInfo(full);
        var stamp = file.Exists ? $"{file.Length}|{file.LastWriteTimeUtc.Ticks}" : "missing";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(full.ToLowerInvariant() + "|" + stamp))).ToLowerInvariant();
        var id = hash[..24];
        var info = new PlayoutAssetInfo1520
        {
            AssetId = id,
            FileName = Path.GetFileName(full),
            MediaPath = full,
            Length = file.Exists ? file.Length : 0,
            LastWriteUtc = file.Exists ? new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero) : DateTimeOffset.MinValue,
            ContentType = ContentType(full)
        };
        _assets[id] = info;
        return info;
    }

    public PlayoutAssetInfo1520? Get(string id) => _assets.TryGetValue(id, out var info) ? info : null;
    public bool TryGetPath(string id, out string path)
    {
        path = "";
        if (!_assets.TryGetValue(id, out var info) || !File.Exists(info.MediaPath)) return false;
        // 1.5.46 immutable-asset guarantee: an AssetId represents one exact file
        // revision. If a news/show producer overwrites the same source path after it
        // was registered, never serve the new bytes under the old AssetId.
        try
        {
            var current = new FileInfo(info.MediaPath);
            if (current.Length != info.Length || current.LastWriteTimeUtc.Ticks != info.LastWriteUtc.UtcDateTime.Ticks)
                return false;
        }
        catch { return false; }
        path = info.MediaPath;
        return true;
    }

    public static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".mp3" => "audio/mpeg", ".wav" => "audio/wav", ".flac" => "audio/flac", ".m4a" or ".mp4" => "audio/mp4",
        ".aac" => "audio/aac", ".ogg" => "audio/ogg", ".wma" => "audio/x-ms-wma", ".aif" or ".aiff" => "audio/aiff",
        _ => "application/octet-stream"
    };
}

sealed class PlayoutScheduleEnvelope1520
{
    public string StationId { get; set; } = "";
    public DateTimeOffset FromUtc { get; set; }
    public DateTimeOffset ToUtc { get; set; }
    public string Revision { get; set; } = "";
    // 1.5.29: generation/projectRevision are extra backwards-compatible fields.
    // Oude Playout One-clients negeren ze; 0.11.4 gebruikt ze om stale cache te voorkomen.
    public long Generation { get; set; }
    public string ProjectRevision { get; set; } = "";
    public DateTimeOffset GeneratedUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<PlayoutScheduleItem1520> Items { get; set; } = [];
}

sealed class PlayoutScheduleItem1520
{
    public string Id { get; set; } = "";
    public string StationId { get; set; } = "";
    public long? SongId { get; set; }
    public string Type { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public DateTimeOffset AirTimeUtc { get; set; }
    // 1.5.32: logical Rotation One hour that OWNS this event. This is deliberately
    // separate from AirTimeUtc: a long/overfull 13:00 log may contain events whose
    // calculated start is 14:02, but those events still belong to the 13:00 log.
    // Playout One must preserve that ownership during API cache/reloads.
    public DateTimeOffset SourceHourStartUtc { get; set; }
    public double DurationSeconds { get; set; }
    public string AssetId { get; set; } = "";
    // 1.5.31: preserve the original VMP/song audio path even when this Rotation One
    // server cannot open it. Playout One can then resolve it with the same local
    // path mappings / filename recovery that worked before the native API cache.
    public string SourceMediaPath { get; set; } = "";
    public string MediaPath { get; set; } = "";
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public string TransitionCurve { get; set; } = "Lineair";
    public bool IsSweeper { get; set; }
    public double SweeperBedOffsetSeconds { get; set; }
    public double SweeperDuckDb { get; set; }
    public bool Muted { get; set; }
    public bool Solo { get; set; }
    public Dictionary<string, double> Markers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string ExternalProfileId { get; set; } = "";
    public string ExternalKind { get; set; } = "";
    public string ExternalStatus { get; set; } = "";
    public string ExternalDjName { get; set; } = "";
    public string ExternalSourceFolder { get; set; } = "";
    public string ExternalFilePattern { get; set; } = "";
    public bool ExternalUseNewestFile { get; set; }
    public bool ExternalResolveAtPlayout { get; set; }
    public int ExternalMaxAgeMinutes { get; set; }
    public int ExternalPreloadMinutes { get; set; }
    public int ExternalPollSeconds { get; set; }
    public string ExternalFallbackMode { get; set; } = "";
    public string ExternalFallbackFileName { get; set; } = "";
    public int ExternalExpectedDurationSeconds { get; set; }
    public string ExternalRdsText { get; set; } = "";
}

sealed class PlayoutExternalResolveResult1545
{
    public bool Found { get; set; }
    public string StationId { get; set; } = "";
    public string ScheduleItemId { get; set; } = "";
    public string ExternalKind { get; set; } = "";
    public string ExternalStatus { get; set; } = "";
    public string SourceMediaPath { get; set; } = "";
    public string ResolvedPath { get; set; } = "";
    public string AssetId { get; set; } = "";
    public string FileName { get; set; } = "";
    public long Length { get; set; }
    public DateTimeOffset LastWriteUtc { get; set; }
    public double AgeMinutes { get; set; }
    public bool Stale { get; set; }
    public int MaxAgeMinutes { get; set; }
    public string FallbackMode { get; set; } = "";
    public string FallbackFileName { get; set; } = "";
    public int ExpectedDurationSeconds { get; set; }

    // 1.5.46: cue metadata is late-bound together with the current external file.
    // A companion MMD beside news/show audio is parsed here so Playout One can apply
    // the correct markers for THIS file revision instead of retaining an older item mix.
    public string CueRevision { get; set; } = "";
    public string CueSource { get; set; } = "";
    public double? CueInSeconds { get; set; }
    public double? FadeInSeconds { get; set; }
    public double? StartNextSeconds { get; set; }
    public double? FadeOutSeconds { get; set; }
    public double? FadeEndSeconds { get; set; }
    public double? CueOutSeconds { get; set; }

    public string Detail { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
}

sealed class ScheduleGeneration1529
{
    readonly string _projectPath;
    readonly object _sync = new();
    string _lastStamp = "";
    long _generation = 1;

    public ScheduleGeneration1529(string projectPath)
    {
        _projectPath = projectPath;
        _lastStamp = Stamp();
    }

    public long Current { get { lock (_sync) return _generation; } }
    public string ProjectRevision { get { lock (_sync) return _lastStamp; } }
    public DateTime ProjectSavedUtc => ReadProjectSavedUtc();

    public (bool Changed, long Generation, string ProjectRevision) ObserveProject(bool force = false)
    {
        lock (_sync)
        {
            var stamp = Stamp();
            var changed = force || !string.Equals(stamp, _lastStamp, StringComparison.Ordinal);
            if (changed)
            {
                _lastStamp = stamp;
                _generation++;
            }
            return (changed, _generation, _lastStamp);
        }
    }

    DateTime ReadProjectSavedUtc()
    {
        try
        {
            if (!File.Exists(_projectPath)) return default;
            using var stream = new FileStream(_projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan);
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

    string Stamp()
    {
        try
        {
            if (!File.Exists(_projectPath)) return "missing";
            var info = new FileInfo(_projectPath);
            using var stream = new FileStream(_projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 16 * 1024, FileOptions.SequentialScan);
            var buffer = new byte[Math.Min(16 * 1024, (int)Math.Min(int.MaxValue, stream.Length))];
            var read = stream.Read(buffer, 0, buffer.Length);
            var head = Convert.ToHexString(SHA256.HashData(buffer.AsSpan(0, read)))[..16];
            return $"{info.Length:X}-{info.LastWriteTimeUtc.Ticks:X}-{head}";
        }
        catch { return "unknown"; }
    }
}

sealed class RotationPlayoutIntegration1520
{
    readonly WebPlaylistStore1516 _store;
    readonly ServerMediaResolver1506 _mediaResolver;
    readonly ServerConfig _config;
    readonly PlayoutStatusRegistry1520 _statuses;
    readonly ServerPlanningQueue1516 _planning;
    readonly ScheduleGeneration1529 _generation1529;
    readonly FastPlaylistOverlay1529 _fastPlaylists1529;
    readonly PlayoutAssetRegistry1520 _assets = new();
    readonly object _externalSync = new();
    readonly Dictionary<string, string> _externalLocks = new(StringComparer.OrdinalIgnoreCase);
    readonly string _externalLocksPath;
    readonly object _controlSync = new();
    readonly object _scheduleSync1530 = new();
    readonly Dictionary<string, ScheduleCacheEntry1530> _scheduleCache1530 = new(StringComparer.OrdinalIgnoreCase);
    // 1.5.41: zware schedule renders worden async geserialiseerd. Wachtende requests
    // bezetten daardoor geen Kestrel worker thread/stack en veroorzaken geen thread-pool starvation.
    readonly SemaphoreSlim _scheduleRequestGate1541 = new(1, 1);
    long _mediaConfigurationRevision1533 = 1;
    DateTimeOffset _controlCachedUtc = DateTimeOffset.MinValue;
    object? _controlCached;

    sealed class ScheduleCacheEntry1530
    {
        public required string SourceRevision { get; init; }
        public required DateTimeOffset FromUtc { get; init; }
        public required DateTimeOffset ToUtc { get; init; }
        public required PlayoutScheduleEnvelope1520 Envelope { get; init; }
        public DateTimeOffset BuiltUtc { get; init; } = DateTimeOffset.UtcNow;
    }

    public RotationPlayoutIntegration1520(WebPlaylistStore1516 store, ServerMediaResolver1506 mediaResolver, ServerConfig config, PlayoutStatusRegistry1520 statuses, ServerPlanningQueue1516 planning, ScheduleGeneration1529 generation1529, FastPlaylistOverlay1529 fastPlaylists1529)
    {
        _store = store; _mediaResolver = mediaResolver; _config = config; _statuses = statuses; _planning = planning; _generation1529 = generation1529; _fastPlaylists1529 = fastPlaylists1529;
        _externalLocksPath = Path.Combine(config.DataFolder, "playout-external-locks.json");
        LoadExternalLocks();
    }

    public string[] Stations()
    {
        var result = new HashSet<string>(_store.GetStations() as string[] ?? [], StringComparer.OrdinalIgnoreCase);
        foreach (var station in _fastPlaylists1529.Stations()) result.Add(station);
        return result.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<PlayoutScheduleEnvelope1520> GetScheduleSerialized1541Async(string station, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
    {
        await _scheduleRequestGate1541.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return GetSchedule(station, fromUtc, toUtc, cancellationToken);
        }
        finally
        {
            _scheduleRequestGate1541.Release();
        }
    }

    public PlayoutScheduleEnvelope1520 GetSchedule(string station, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken cancellationToken = default)
    {
        var maxTo = fromUtc.AddDays(Math.Clamp(_config.IntegrationScheduleDays, 1, 14));
        if (toUtc <= fromUtc) toUtc = maxTo;
        if (toUtc > maxTo) toUtc = maxTo;

        // 1.5.30: use a stable hour-normalized cache window. Playout One requests a rolling
        // "now - 2h .. +7d" window, so using the exact seconds would defeat caching.
        var localFrom = fromUtc.ToLocalTime();
        var localTo = toUtc.ToLocalTime();
        var cacheLocalFrom = new DateTime(localFrom.Year, localFrom.Month, localFrom.Day, localFrom.Hour, 0, 0, DateTimeKind.Local);
        var cacheLocalTo = new DateTime(localTo.Year, localTo.Month, localTo.Day, localTo.Hour, 0, 0, DateTimeKind.Local).AddHours(1);
        var cacheFromUtc = new DateTimeOffset(cacheLocalFrom).ToUniversalTime();
        var cacheToUtc = new DateTimeOffset(cacheLocalTo).ToUniversalTime();

        var observed1529 = _generation1529.ObserveProject();
        var fastRevision = _fastPlaylists1529.IsActive ? _fastPlaylists1529.Revision : "";
        var sourceRevision = $"g{observed1529.Generation}:{observed1529.ProjectRevision}:{fastRevision}:m{Interlocked.Read(ref _mediaConfigurationRevision1533)}";
        var cacheKey = $"{station}|{cacheFromUtc:yyyyMMddHH}|{cacheToUtc:yyyyMMddHH}";

        PlayoutScheduleEnvelope1520 baseEnvelope;
        lock (_scheduleSync1530)
        {
            if (_scheduleCache1530.TryGetValue(cacheKey, out var cached)
                && cached.SourceRevision.Equals(sourceRevision, StringComparison.Ordinal)
                && DateTimeOffset.UtcNow - cached.BuiltUtc < TimeSpan.FromMinutes(10))
            {
                baseEnvelope = cached.Envelope;
            }
            else
            {
                baseEnvelope = BuildSchedule1530(station, cacheFromUtc, cacheToUtc, observed1529, cancellationToken);
                _scheduleCache1530[cacheKey] = new ScheduleCacheEntry1530
                {
                    SourceRevision = sourceRevision,
                    FromUtc = cacheFromUtc,
                    ToUtc = cacheToUtc,
                    Envelope = baseEnvelope
                };
                // Keep memory bounded. Revisions invalidate entries logically; old entries are
                // opportunistically discarded instead of accumulating during long uptimes.
                if (_scheduleCache1530.Count > 24)
                {
                    foreach (var oldKey in _scheduleCache1530.OrderBy(x => x.Value.BuiltUtc).Take(_scheduleCache1530.Count - 16).Select(x => x.Key).ToArray())
                        _scheduleCache1530.Remove(oldKey);
                }
            }
        }

        // Return only the caller's exact requested time range while reusing the expensive
        // station/hour/song resolution from the normalized cached envelope.
        var result = new PlayoutScheduleEnvelope1520
        {
            StationId = station,
            FromUtc = fromUtc,
            ToUtc = toUtc,
            GeneratedUtc = baseEnvelope.GeneratedUtc,
            Generation = baseEnvelope.Generation,
            ProjectRevision = baseEnvelope.ProjectRevision,
            Revision = baseEnvelope.Revision,
            Items = baseEnvelope.Items.Where(x => x.AirTimeUtc >= fromUtc.AddMinutes(-2) && x.AirTimeUtc < toUtc).ToList()
        };
        return result;
    }

    PlayoutScheduleEnvelope1520 BuildSchedule1530(string station, DateTimeOffset fromUtc, DateTimeOffset toUtc, (bool Changed, long Generation, string ProjectRevision) observed1529, CancellationToken cancellationToken)
    {
        var env = new PlayoutScheduleEnvelope1520
        {
            StationId = station, FromUtc = fromUtc, ToUtc = toUtc, GeneratedUtc = DateTimeOffset.UtcNow,
            Generation = observed1529.Generation, ProjectRevision = observed1529.ProjectRevision
        };
        var revisionParts = new List<string>();
        var useFastOverlay1529 = _fastPlaylists1529.IsActive;
        if (useFastOverlay1529 && !string.IsNullOrWhiteSpace(_fastPlaylists1529.Revision))
            revisionParts.Add("fast:" + _fastPlaylists1529.Revision);

        var localFrom = fromUtc.ToLocalTime();
        var localTo = toUtc.ToLocalTime();
        var cursor = new DateTime(localFrom.Year, localFrom.Month, localFrom.Day, localFrom.Hour, 0, 0, DateTimeKind.Local);
        var end = localTo.LocalDateTime;
        List<WebHourResult1516> scheduleHours;
        if (useFastOverlay1529)
        {
            scheduleHours = new List<WebHourResult1516>();
            var gather = cursor;
            var guard = 0;
            while (gather <= end && guard++ < 24 * 15)
            {
                cancellationToken.ThrowIfCancellationRequested();
                scheduleHours.Add(_fastPlaylists1529.GetHour(station, gather.Date, gather.Hour));
                gather = gather.AddHours(1);
            }
            _store.HydratePlaylistItems1530(scheduleHours.Where(x => x.Exists).SelectMany(x => x.Items), cancellationToken);
        }
        else scheduleHours = _store.GetHoursRange1530(station, cursor, end, cancellationToken);
        var bulkIndex = scheduleHours.ToDictionary(x => x.Date.Date.AddHours(x.Hour));
        var seen = 0;
        while (cursor <= end && seen++ < 24 * 15)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WebHourResult1516 hour;
            if (bulkIndex.TryGetValue(cursor.Date.AddHours(cursor.Hour), out var found)) hour = found;
            else hour = new WebHourResult1516 { Station = station, Date = cursor.Date, Hour = cursor.Hour, Exists = false, Items = [] };

            if (!string.IsNullOrWhiteSpace(hour.Revision)) revisionParts.Add(hour.Revision);
            if (hour.Exists)
            {
                foreach (var item in hour.Items)
                {
                    var localStart = item.Start ?? cursor;
                    if (localStart.Kind == DateTimeKind.Unspecified) localStart = DateTime.SpecifyKind(localStart, DateTimeKind.Local);
                    var air = new DateTimeOffset(localStart).ToUniversalTime();
                    if (air < fromUtc.AddMinutes(-2) || air >= toUtc) continue;
                    var id = StableItemId(station, cursor, item.Index, item.SongId, item.Title);
                    // 1.5.31: keep two paths deliberately separate:
                    // - sourcePath = original logical VMP/song path (old working behaviour)
                    // - serverPath = path actually reachable by Rotation One Server
                    // Never erase sourcePath just because this server cannot open it.
                    var sourcePath = ResolveSourceMediaPath1531(item, station, cursor, id, air);
                    var serverPath = ResolveServerMediaPath1531(sourcePath, item);
                    var asset = !string.IsNullOrWhiteSpace(serverPath) && File.Exists(serverPath) ? _assets.Register(serverPath) : null;
                    var sourceHourUtc = new DateTimeOffset(DateTime.SpecifyKind(cursor, DateTimeKind.Local)).ToUniversalTime();
                    env.Items.Add(new PlayoutScheduleItem1520
                    {
                        Id = id, StationId = station, SongId = item.SongId, Type = item.Type, Artist = item.Artist, Title = item.Title, Category = item.Category,
                        AirTimeUtc = air, SourceHourStartUtc = sourceHourUtc, DurationSeconds = item.DurationSeconds, AssetId = asset?.AssetId ?? "", SourceMediaPath = sourcePath, MediaPath = asset?.MediaPath ?? "",
                        FadeInSeconds = item.FadeInSeconds, FadeOutSeconds = item.FadeOutSeconds, OverlapSeconds = item.OverlapSeconds,
                        StartNextOffsetSeconds = item.StartNextOffsetSeconds, GainDb = item.GainDb, TransitionCurve = item.TransitionCurve,
                        IsSweeper = item.IsSweeper, SweeperBedOffsetSeconds = item.SweeperBedOffsetSeconds, SweeperDuckDb = item.SweeperDuckDb,
                        Muted = item.Muted, Solo = item.Solo, Markers = new(item.Markers, StringComparer.OrdinalIgnoreCase),
                        ExternalProfileId = item.ExternalProfileId, ExternalKind = item.ExternalKind, ExternalStatus = item.ExternalStatus,
                        ExternalDjName = item.ExternalDjName, ExternalSourceFolder = item.ExternalSourceFolder, ExternalFilePattern = item.ExternalFilePattern,
                        ExternalUseNewestFile = item.ExternalUseNewestFile, ExternalResolveAtPlayout = item.ExternalResolveAtPlayout,
                        ExternalMaxAgeMinutes = item.ExternalMaxAgeMinutes, ExternalPreloadMinutes = item.ExternalPreloadMinutes,
                        ExternalPollSeconds = item.ExternalPollSeconds, ExternalFallbackMode = item.ExternalFallbackMode,
                        ExternalFallbackFileName = item.ExternalFallbackFileName, ExternalExpectedDurationSeconds = item.ExternalExpectedDurationSeconds,
                        ExternalRdsText = item.ExternalRdsText
                    });
                }
            }
            cursor = cursor.AddHours(1);
        }
        env.Items = env.Items.OrderBy(x => x.AirTimeUtc).ThenBy(x => x.Id, StringComparer.Ordinal).ToList();
        revisionParts.Add("project:" + env.ProjectRevision);
        revisionParts.Add("generation:" + env.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture));
        env.Revision = RevisionFor(env, revisionParts);
        return env;
    }

    public object GetCoverage(string station)
    {
        var from = DateTimeOffset.UtcNow.AddHours(-1);
        var to = DateTimeOffset.UtcNow.AddDays(Math.Clamp(_config.IntegrationScheduleDays, 1, 14));
        var schedule = GetSchedule(station, from, to);
        var last = schedule.Items.Count == 0 ? (DateTimeOffset?)null : schedule.Items.Max(x => x.AirTimeUtc.AddSeconds(Math.Max(0, x.DurationSeconds)));
        var hours = last.HasValue ? Math.Max(0, (last.Value - DateTimeOffset.UtcNow).TotalHours) : 0;
        return new { stationId = station, revision = schedule.Revision, itemCount = schedule.Items.Count, playlistUntilUtc = last, coverageHours = Math.Round(hours, 1), coverageDays = Math.Round(hours / 24d, 2) };
    }

    public object GetCoveragePlanningPriority1541(string station)
    {
        // Geen schedule materialiseren tijdens planning. Gebruik uitsluitend het goedkope
        // revision-token en eventueel de FastPlaylist summary.
        var revision = GetRevisionToken1540(station);
        var summary = _fastPlaylists1529.IsActive ? _fastPlaylists1529.Summary(station) : null;
        var last = summary?.PlaylistUntilUtc;
        var hours = last.HasValue ? Math.Max(0, (last.Value - DateTimeOffset.UtcNow).TotalHours) : 0;
        return new
        {
            stationId = station, revision, itemCount = summary?.ItemCount ?? -1, playlistUntilUtc = last,
            coverageHours = last.HasValue ? Math.Round(hours, 1) : 0, coverageDays = last.HasValue ? Math.Round(hours / 24d, 2) : 0,
            planningPriority = true, deferred = true, utc = DateTimeOffset.UtcNow
        };
    }

    // 1.5.40: hetzelfde lichte token is ook bruikbaar voor VLACORA's gecombineerde
    // revision-endpoint. Geen 7-daagse schedule bouwen, geen media prefetch.
    public string GetRevisionToken1540(string station)
    {
        var observed = _generation1529.ObserveProject();
        var fastRevision = _fastPlaylists1529.IsActive ? _fastPlaylists1529.Revision : "";
        return $"g{observed.Generation}:{observed.ProjectRevision}"
            + (string.IsNullOrWhiteSpace(fastRevision) ? "" : ":" + fastRevision)
            + $":m{Interlocked.Read(ref _mediaConfigurationRevision1533)}";
    }

    public object GetRevision(string station)
    {
        // 1.5.29: dit endpoint is bewust ZEER licht. Playout One 0.11.4 pollt dit
        // frequent en mag daarbij niet telkens de volledige 7-daagse planning laten bouwen.
        var observed = _generation1529.ObserveProject();
        var fastRevision = _fastPlaylists1529.IsActive ? _fastPlaylists1529.Revision : "";
        var summary = _fastPlaylists1529.IsActive ? _fastPlaylists1529.Summary(station) : null;
        var revision = $"g{observed.Generation}:{observed.ProjectRevision}"
            + (string.IsNullOrWhiteSpace(fastRevision) ? "" : ":" + fastRevision)
            + $":m{Interlocked.Read(ref _mediaConfigurationRevision1533)}";
        return new
        {
            stationId = station, revision, generation = observed.Generation, projectRevision = observed.ProjectRevision,
            generatedUtc = DateTimeOffset.UtcNow, itemCount = summary?.ItemCount ?? -1, playlistUntilUtc = summary?.PlaylistUntilUtc,
            fastPlaylistOverlay = _fastPlaylists1529.IsActive, fastPlaylistRevision = fastRevision,
            // 1.5.41: de producer-priority reist mee in dezelfde goedkope revision-call.
            // Hierdoor werkt de bescherming ook wanneer Playout One op een andere pc/account draait.
            planningPriority = _planning.PlanningPriorityActive1541,
            planningJobId = _planning.CurrentJobId,
            planningQueued = _planning.QueuedCount1541,
            planningRetryWait = _planning.RetryWaitCount1541
        };
    }

    public object ResolveMedia1533(string path)
    {
        var resolved = _mediaResolver.Resolve(path);
        if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath) || !File.Exists(resolved.ResolvedPath))
            return new
            {
                found = false, originalPath = path ?? "", resolvedPath = "", assetId = "",
                status = resolved.Status, detail = resolved.Detail, matches = resolved.Matches
            };

        var asset = _assets.Register(resolved.ResolvedPath);
        return new
        {
            found = true, originalPath = path ?? "", resolvedPath = asset.MediaPath, assetId = asset.AssetId,
            status = resolved.Status, detail = resolved.Detail, matches = resolved.Matches,
            asset.Length, asset.LastWriteUtc, asset.ContentType
        };
    }

    public void InvalidateMediaConfiguration1533(string reason)
    {
        Interlocked.Increment(ref _mediaConfigurationRevision1533);
        lock (_scheduleSync1530) _scheduleCache1530.Clear();
        lock (_controlSync)
        {
            _controlCached = null;
            _controlCachedUtc = DateTimeOffset.MinValue;
        }
    }

    public PlayoutAssetInfo1520? GetAsset(string id) => _assets.Get(id);
    public bool TryGetAssetPath(string id, out string path) => _assets.TryGetPath(id, out path);

    public object GetControlCenterPlanningPriority1541()
    {
        var rows = new List<object>();
        foreach (var station in Stations())
        {
            var heartbeat = _statuses.Get(station);
            var playoutOnline = heartbeat?.IsFresh(_config.PlayoutHeartbeatTimeoutSeconds) == true;
            var stationJobs = _planning.List(100).Where(x => x.Station.Equals(station, StringComparison.OrdinalIgnoreCase) || x.Stations.Contains(station, StringComparer.OrdinalIgnoreCase)).ToList();
            var runningJob = stationJobs.FirstOrDefault(x => x.Status.Equals("Running", StringComparison.OrdinalIgnoreCase));
            var retryJob = stationJobs.FirstOrDefault(x => x.Status.Equals("RetryWait", StringComparison.OrdinalIgnoreCase));
            var lastSuccess = stationJobs.FirstOrDefault(x => x.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
            var lastFailure = stationJobs.FirstOrDefault(x => x.Status.Equals("Failed", StringComparison.OrdinalIgnoreCase));
            var warnings = new List<string> { "Planning heeft voorrang: zware playlistdekking wordt tijdelijk niet herberekend." };
            if (retryJob is not null) warnings.Add($"Planner wacht op automatische retry {retryJob.RetryCount}: {retryJob.Error}");
            if (!playoutOnline) warnings.Add("Playout One heartbeat ontbreekt");
            rows.Add(new
            {
                stationId = station, stationName = station, severity = retryJob is not null ? "warning" : "ok", rotationOnline = true, playoutOnline,
                playlistUntilUtc = (DateTimeOffset?)null, coverageHours = 0d, coverageDays = 0d,
                revision = GetRevisionToken1540(station), itemCount = -1,
                plannerStatus = runningJob is not null ? $"running {runningJob.ProgressPercent}%" : retryJob is not null ? $"retry {retryJob.RetryCount}" : "planning priority",
                plannerLastSuccessUtc = lastSuccess?.FinishedUtc, plannerLastError = retryJob?.Error ?? lastFailure?.Error ?? "",
                exportStatus = "uitgesteld tijdens planning", exportLastUtc = (DateTimeOffset?)null,
                newsStatus = "niet opnieuw gecontroleerd", newsNextUtc = (DateTimeOffset?)null, newsFileUpdatedUtc = (DateTimeOffset?)null,
                recordedShowStatus = "niet opnieuw gecontroleerd", recordedShowNextUtc = (DateTimeOffset?)null, recordedShowDj = "", recordedShowTitle = "",
                engineStatus = heartbeat?.Heartbeat.EngineStatus ?? "offline", audioStatus = heartbeat?.Heartbeat.AudioStatus ?? "unknown",
                streamStatus = heartbeat?.Heartbeat.StreamStatus ?? "unknown", dspStatus = heartbeat?.Heartbeat.DspStatus ?? "unknown",
                nowPlaying = heartbeat?.Heartbeat.NowPlaying ?? "", nextPlaying = heartbeat?.Heartbeat.NextPlaying ?? "",
                heartbeatUtc = heartbeat?.ReceivedUtc, warnings = warnings.ToArray()
            });
        }
        return new { generatedUtc = DateTimeOffset.UtcNow, planningPriority = true, stations = rows };
    }

    public object GetControlCenter()
    {
        lock (_controlSync)
        {
            if (_controlCached is not null && DateTimeOffset.UtcNow - _controlCachedUtc < TimeSpan.FromSeconds(10)) return _controlCached;
            var rows = new List<object>();
            foreach (var station in Stations())
            {
                var env = GetSchedule(station, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(Math.Clamp(_config.IntegrationScheduleDays, 1, 14)));
                var last = env.Items.Count == 0 ? (DateTimeOffset?)null : env.Items.Max(x => x.AirTimeUtc.AddSeconds(Math.Max(0, x.DurationSeconds)));
                var coverageHours = last.HasValue ? Math.Max(0, (last.Value - DateTimeOffset.UtcNow).TotalHours) : 0;
                var heartbeat = _statuses.Get(station);
                var playoutOnline = heartbeat?.IsFresh(_config.PlayoutHeartbeatTimeoutSeconds) == true;
                var stationJobs = _planning.List(100).Where(x => x.Station.Equals(station, StringComparison.OrdinalIgnoreCase) || x.Stations.Contains(station, StringComparer.OrdinalIgnoreCase)).ToList();
                var runningJob = stationJobs.FirstOrDefault(x => x.Status.Equals("Running", StringComparison.OrdinalIgnoreCase));
                var lastSuccess = stationJobs.FirstOrDefault(x => x.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase));
                var lastFailure = stationJobs.FirstOrDefault(x => x.Status.Equals("Failed", StringComparison.OrdinalIgnoreCase));
                var newsItems = env.Items.Where(x => x.ExternalKind.Equals("Nieuws", StringComparison.OrdinalIgnoreCase) || x.Type.Contains("Nieuws", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.AirTimeUtc).ToList();
                var nextNews = newsItems.FirstOrDefault(x => x.AirTimeUtc >= DateTimeOffset.UtcNow.AddMinutes(-5));
                var newsAsset = nextNews is null || string.IsNullOrWhiteSpace(nextNews.AssetId) ? null : _assets.Get(nextNews.AssetId);
                var showItems = env.Items.Where(x => x.ExternalKind.Equals("Opgenomen show", StringComparison.OrdinalIgnoreCase) || x.Type.Contains("Opgenomen show", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.AirTimeUtc).ToList();
                var nextShow = showItems.FirstOrDefault(x => x.AirTimeUtc >= DateTimeOffset.UtcNow.AddMinutes(-5));
                var showReady = nextShow is null || !string.IsNullOrWhiteSpace(nextShow.AssetId);
                var lastExportUtc = GetLatestExportUtc(station);
                var warnings = new List<string>();
                if (coverageHours < 12) warnings.Add(last.HasValue ? $"Playlist stopt binnen {coverageHours:0.0} uur" : "Geen toekomstige playlist gevonden");
                else if (coverageHours < 48) warnings.Add($"Playlistdekking nog maar {coverageHours:0} uur");
                foreach (var item in env.Items.Where(x => x.AirTimeUtc <= DateTimeOffset.UtcNow.AddHours(24) && !string.IsNullOrWhiteSpace(x.ExternalKind)))
                {
                    var dynamicMissing = string.IsNullOrWhiteSpace(item.AssetId) && !item.ExternalStatus.Equals("DYNAMISCH", StringComparison.OrdinalIgnoreCase);
                    if (dynamicMissing || item.ExternalStatus.Contains("MISSING", StringComparison.OrdinalIgnoreCase) || item.ExternalStatus.Contains("STALE", StringComparison.OrdinalIgnoreCase) || item.ExternalStatus.Contains("FOUT", StringComparison.OrdinalIgnoreCase))
                        warnings.Add($"{item.AirTimeUtc.ToLocalTime():ddd HH:mm} • {item.ExternalKind}: {item.Title} ({item.ExternalStatus})");
                }
                if (lastFailure is not null && (lastSuccess is null || lastFailure.FinishedUtc.GetValueOrDefault() > lastSuccess.FinishedUtc.GetValueOrDefault()))
                    warnings.Add($"Laatste planning mislukt: {(string.IsNullOrWhiteSpace(lastFailure.Error) ? lastFailure.Detail : lastFailure.Error)}");
                if (nextNews is not null && string.IsNullOrWhiteSpace(nextNews.AssetId) && nextNews.AirTimeUtc <= DateTimeOffset.UtcNow.AddHours(2))
                    warnings.Add($"Nieuws voor {nextNews.AirTimeUtc.ToLocalTime():HH:mm} is nog niet beschikbaar");
                if (nextShow is not null && !showReady && nextShow.AirTimeUtc <= DateTimeOffset.UtcNow.AddHours(24))
                    warnings.Add($"Opgenomen show {nextShow.Title} ({nextShow.AirTimeUtc.ToLocalTime():ddd HH:mm}) ontbreekt");
                if (!playoutOnline) warnings.Add("Playout One heartbeat ontbreekt");
                var severity = warnings.Any(x => x.Contains("Geen toekomstige", StringComparison.OrdinalIgnoreCase) || x.Contains("MISSING", StringComparison.OrdinalIgnoreCase) || x.Contains("FOUT", StringComparison.OrdinalIgnoreCase) || x.Contains("mislukt", StringComparison.OrdinalIgnoreCase) || x.Contains("ontbreekt", StringComparison.OrdinalIgnoreCase)) ? "critical"
                    : warnings.Count > 0 ? "warning" : "ok";
                rows.Add(new
                {
                    stationId = station, stationName = station, severity, rotationOnline = true, playoutOnline,
                    playlistUntilUtc = last, coverageHours = Math.Round(coverageHours, 1), coverageDays = Math.Round(coverageHours / 24d, 2),
                    revision = env.Revision, itemCount = env.Items.Count,
                    plannerStatus = runningJob is not null ? $"running {runningJob.ProgressPercent}%" : lastSuccess is not null ? "ok" : stationJobs.Count == 0 ? "geen jobs" : stationJobs[0].Status,
                    plannerLastSuccessUtc = lastSuccess?.FinishedUtc, plannerLastError = lastFailure?.Error ?? "",
                    exportStatus = lastExportUtc.HasValue ? "ok" : "geen recente export gevonden", exportLastUtc = lastExportUtc,
                    newsStatus = nextNews is null ? "niet gepland" : string.IsNullOrWhiteSpace(nextNews.AssetId) ? nextNews.ExternalStatus : "ready",
                    newsNextUtc = nextNews?.AirTimeUtc, newsFileUpdatedUtc = newsAsset?.LastWriteUtc,
                    recordedShowStatus = nextShow is null ? "niet gepland" : showReady ? "ready" : nextShow.ExternalStatus,
                    recordedShowNextUtc = nextShow?.AirTimeUtc, recordedShowDj = nextShow?.ExternalDjName ?? "", recordedShowTitle = nextShow?.Title ?? "",
                    engineStatus = heartbeat?.Heartbeat.EngineStatus ?? "offline", audioStatus = heartbeat?.Heartbeat.AudioStatus ?? "unknown",
                    streamStatus = heartbeat?.Heartbeat.StreamStatus ?? "unknown", dspStatus = heartbeat?.Heartbeat.DspStatus ?? "unknown",
                    nowPlaying = heartbeat?.Heartbeat.NowPlaying ?? "", nextPlaying = heartbeat?.Heartbeat.NextPlaying ?? "",
                    heartbeatUtc = heartbeat?.ReceivedUtc, warnings = warnings.Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToArray()
                });
            }
            _controlCached = new { generatedUtc = DateTimeOffset.UtcNow, stations = rows };
            _controlCachedUtc = DateTimeOffset.UtcNow;
            return _controlCached;
        }
    }

    DateTimeOffset? GetLatestExportUtc(string station)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_config.ExportRoot) || !Directory.Exists(_config.ExportRoot)) return null;
            var stationFolder = Path.Combine(_config.ExportRoot, station);
            IEnumerable<string> files;
            if (Directory.Exists(stationFolder))
                files = Directory.EnumerateFiles(stationFolder, "*", SearchOption.AllDirectories);
            else
                files = Directory.EnumerateFiles(_config.ExportRoot, "*", SearchOption.TopDirectoryOnly)
                    .Where(x => Path.GetFileName(x).Contains(station, StringComparison.OrdinalIgnoreCase));
            var newest = files.Select(x => { try { return File.GetLastWriteTimeUtc(x); } catch { return DateTime.MinValue; } }).DefaultIfEmpty(DateTime.MinValue).Max();
            return newest == DateTime.MinValue ? null : new DateTimeOffset(DateTime.SpecifyKind(newest, DateTimeKind.Utc));
        }
        catch { return null; }
    }

    string ResolveSourceMediaPath1531(WebPlaylistItem1516 item, string station, DateTime hour, string itemId, DateTimeOffset airUtc)
    {
        // This deliberately mirrors the pre-API VMP path authority: retain the path
        // stored on the playlist/song first. Server-side path translation is a separate
        // concern and must never destroy this value.
        var stored = !string.IsNullOrWhiteSpace(item.SourceFileName) ? item.SourceFileName : item.FileName;
        if (item.ExternalResolveAtPlayout && !string.IsNullOrWhiteSpace(item.ExternalSourceFolder))
        {
            var locked = TryGetExternalLock(itemId);
            if (!string.IsNullOrWhiteSpace(locked) && File.Exists(locked)) stored = locked;
            else
            {
                var candidate = ResolveExternalNow(item);
                if (!string.IsNullOrWhiteSpace(candidate)) stored = candidate;
                var lockMinutes = Math.Max(1, _config.ExternalItemLockMinutes);
                if (!string.IsNullOrWhiteSpace(stored) && File.Exists(stored) && airUtc - DateTimeOffset.UtcNow <= TimeSpan.FromMinutes(lockMinutes))
                    SetExternalLock(itemId, stored);
            }
        }
        if (string.IsNullOrWhiteSpace(stored) && item.SongId.HasValue) stored = _store.GetSongAudioPath1529(item.SongId);
        if (string.IsNullOrWhiteSpace(stored)) stored = _store.GetAudioPath(station, hour.Date, hour.Hour, item.Index);
        if (string.IsNullOrWhiteSpace(stored) && !string.IsNullOrWhiteSpace(item.ExternalFallbackFileName)) stored = item.ExternalFallbackFileName;
        return (stored ?? "").Trim().Trim('"');
    }

    public PlayoutExternalResolveResult1545 ResolveExternalItem1545(string station, string itemId, DateTimeOffset sourceHourStartUtc)
    {
        var result = new PlayoutExternalResolveResult1545
        {
            StationId = station ?? "",
            ScheduleItemId = itemId ?? "",
            Detail = "External item not found in the requested source hour."
        };
        if (string.IsNullOrWhiteSpace(station) || string.IsNullOrWhiteSpace(itemId)) return result;

        try
        {
            var local = sourceHourStartUtc.ToLocalTime();
            var hourStart = new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0, DateTimeKind.Local);
            WebHourResult1516 hour;
            if (_fastPlaylists1529.IsActive) hour = _fastPlaylists1529.GetHour(station, hourStart.Date, hourStart.Hour);
            else hour = _store.GetHour(station, hourStart.Date, hourStart.Hour);
            if (!hour.Exists) { result.Detail = "Source hour does not exist."; return result; }

            var item = hour.Items.FirstOrDefault(x =>
                StableItemId(station, hourStart, x.Index, x.SongId, x.Title).Equals(itemId, StringComparison.OrdinalIgnoreCase));
            if (item is null) return result;

            result.ExternalKind = item.ExternalKind ?? "";
            result.ExternalStatus = item.ExternalStatus ?? "";
            result.MaxAgeMinutes = Math.Max(0, item.ExternalMaxAgeMinutes);
            result.FallbackMode = item.ExternalFallbackMode ?? "";
            result.FallbackFileName = item.ExternalFallbackFileName ?? "";
            result.ExpectedDurationSeconds = Math.Max(0, item.ExternalExpectedDurationSeconds);

            if (!item.ExternalResolveAtPlayout)
            {
                result.Detail = "ExternalResolveAtPlayout is disabled for this item.";
                return result;
            }

            var sourcePath = ResolveExternalNow(item);
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                if (!string.IsNullOrWhiteSpace(item.ExternalFallbackFileName) && File.Exists(item.ExternalFallbackFileName))
                {
                    sourcePath = Path.GetFullPath(item.ExternalFallbackFileName);
                    result.ExternalStatus = "fallback";
                    result.Detail = "Live external source missing; configured fallback selected.";
                }
                else
                {
                    result.Detail = "No complete external audio file currently resolves from the configured folder/pattern.";
                    return result;
                }
            }

            var serverPath = ResolveServerMediaPath1531(sourcePath, item);
            if (string.IsNullOrWhiteSpace(serverPath) || !File.Exists(serverPath))
            {
                result.SourceMediaPath = sourcePath;
                result.Detail = "External source exists but is not reachable through the current server media roots.";
                return result;
            }

            var asset = _assets.Register(serverPath);
            result.Found = true;
            result.SourceMediaPath = sourcePath;
            result.ResolvedPath = asset.MediaPath;
            result.AssetId = asset.AssetId;
            result.FileName = asset.FileName;
            result.Length = asset.Length;
            result.LastWriteUtc = asset.LastWriteUtc;
            result.ContentType = asset.ContentType;
            result.AgeMinutes = asset.LastWriteUtc == DateTimeOffset.MinValue
                ? double.PositiveInfinity
                : Math.Max(0, (DateTimeOffset.UtcNow - asset.LastWriteUtc).TotalMinutes);
            result.Stale = result.MaxAgeMinutes > 0 && result.AgeMinutes > result.MaxAgeMinutes;

            var cues = ReadExternalCueMetadata1546(asset.MediaPath);
            result.CueSource = cues.Source;
            result.CueRevision = string.IsNullOrWhiteSpace(cues.Revision) ? $"safe:{asset.AssetId}" : cues.Revision;
            result.CueInSeconds = cues.CueInSeconds;
            result.FadeInSeconds = cues.FadeInSeconds;
            result.StartNextSeconds = cues.StartNextSeconds;
            result.FadeOutSeconds = cues.FadeOutSeconds;
            result.FadeEndSeconds = cues.FadeEndSeconds;
            result.CueOutSeconds = cues.CueOutSeconds;

            if (string.IsNullOrWhiteSpace(result.Detail))
                result.Detail = result.Stale
                    ? $"External audio is {result.AgeMinutes:F1} minutes old; maximum is {result.MaxAgeMinutes}. Cue source: {result.CueSource}."
                    : $"External audio resolved. Cue source: {result.CueSource}.";
            return result;
        }
        catch (Exception ex)
        {
            result.Detail = ex.GetBaseException().Message;
            return result;
        }
    }

    string ResolveServerMediaPath1531(string sourcePath, WebPlaylistItem1516 item)
    {
        if (string.IsNullOrWhiteSpace(sourcePath)) return "";
        var resolved = _mediaResolver.Resolve(sourcePath);
        if (resolved.Found && File.Exists(resolved.ResolvedPath)) return resolved.ResolvedPath;
        if (File.Exists(sourcePath)) return Path.GetFullPath(sourcePath);
        if (!string.IsNullOrWhiteSpace(item.ExternalFallbackFileName) && File.Exists(item.ExternalFallbackFileName)) return Path.GetFullPath(item.ExternalFallbackFileName);
        return "";
    }

    sealed record ExternalCueMetadata1546(
        string Source,
        string Revision,
        double? CueInSeconds,
        double? FadeInSeconds,
        double? StartNextSeconds,
        double? FadeOutSeconds,
        double? FadeEndSeconds,
        double? CueOutSeconds);

    static ExternalCueMetadata1546 ReadExternalCueMetadata1546(string mediaPath)
    {
        if (string.IsNullOrWhiteSpace(mediaPath))
            return new("safe-full-file", "", null, null, null, null, null, null);

        try
        {
            var candidates = new[]
            {
                mediaPath + ".mmd",
                Path.ChangeExtension(mediaPath, ".mmd")
            }.Distinct(StringComparer.OrdinalIgnoreCase);
            var mmd = candidates.FirstOrDefault(File.Exists);
            if (string.IsNullOrWhiteSpace(mmd))
                return new("safe-full-file", "", null, null, null, null, null, null);

            var doc = XDocument.Load(mmd, LoadOptions.None);
            var info = new FileInfo(mmd);
            var revision = $"mmd:{info.Length}:{info.LastWriteTimeUtc.Ticks}";
            return new(
                "mmd",
                revision,
                FindExternalCueMarker1546(doc, "CueIn", "TrimIn"),
                FindExternalCueMarker1546(doc, "FadeIn", "FullLevel"),
                FindExternalCueMarker1546(doc, "StartNext", "Next", "Seg"),
                FindExternalCueMarker1546(doc, "FadeOut"),
                FindExternalCueMarker1546(doc, "FadeEnd"),
                FindExternalCueMarker1546(doc, "CueOut", "TrimOut"));
        }
        catch
        {
            // Bad/mid-write sidecars are never allowed to make a bulletin unplayable.
            // Playout One will use the decoded physical duration as a safe full-file set.
            return new("safe-full-file", "", null, null, null, null, null, null);
        }
    }

    static double? FindExternalCueMarker1546(XContainer doc, params string[] names)
    {
        static string N(string? value) => new((value ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        var wanted = names.Select(N).Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var e in doc.Descendants())
        {
            var elementName = N(e.Name.LocalName);
            var typeOrName = e.Attributes().FirstOrDefault(a =>
                a.Name.LocalName.Equals("Type", StringComparison.OrdinalIgnoreCase) ||
                a.Name.LocalName.Equals("Name", StringComparison.OrdinalIgnoreCase) ||
                a.Name.LocalName.Equals("CueType", StringComparison.OrdinalIgnoreCase) ||
                a.Name.LocalName.Equals("Marker", StringComparison.OrdinalIgnoreCase))?.Value;
            if (!wanted.Contains(elementName) && !wanted.Contains(N(typeOrName))) continue;

            foreach (var attrName in new[] { "Position", "Value", "Time", "Seconds" })
            {
                var attr = e.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(attrName, StringComparison.OrdinalIgnoreCase));
                var parsed = ParseExternalCueSeconds1546(attr?.Value);
                if (parsed is not null) return parsed;
            }

            var direct = ParseExternalCueSeconds1546(e.Value);
            if (direct is not null) return direct;
            foreach (var child in e.Descendants())
            {
                var parsed = ParseExternalCueSeconds1546(child.Value);
                if (parsed is not null) return parsed;
            }
        }
        return null;
    }

    static double? ParseExternalCueSeconds1546(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) && d >= 0)
            return d;
        if (TimeSpan.TryParse(value.Trim(), CultureInfo.InvariantCulture, out var ts) && ts >= TimeSpan.Zero)
            return ts.TotalSeconds;
        return null;
    }

    static string ResolveExternalNow(WebPlaylistItem1516 item)
    {
        try
        {
            var folder = item.ExternalSourceFolder;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return "";
            var pattern = string.IsNullOrWhiteSpace(item.ExternalFilePattern) ? "*.mp3" : item.ExternalFilePattern;
            if (item.ExternalUseNewestFile)
            {
                if (!pattern.Contains('*') && !pattern.Contains('?')) pattern = "*" + Path.GetExtension(pattern);
                return Directory.GetFiles(folder, pattern, SearchOption.TopDirectoryOnly)
                    .Where(IsAudio).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() ?? "";
            }
            var exact = Path.IsPathRooted(pattern) ? pattern : Path.Combine(folder, pattern);
            return File.Exists(exact) ? exact : "";
        }
        catch { return ""; }
    }

    static bool IsAudio(string path) => Path.GetExtension(path).ToLowerInvariant() is ".mp3" or ".wav" or ".flac" or ".m4a" or ".aac" or ".ogg" or ".wma" or ".aif" or ".aiff";

    string TryGetExternalLock(string key)
    {
        lock (_externalSync) return _externalLocks.TryGetValue(key, out var value) ? value : "";
    }

    void SetExternalLock(string key, string path)
    {
        lock (_externalSync)
        {
            _externalLocks[key] = path;
            try { File.WriteAllText(_externalLocksPath, JsonSerializer.Serialize(_externalLocks, new JsonSerializerOptions { WriteIndented = true })); } catch { }
        }
    }

    void LoadExternalLocks()
    {
        lock (_externalSync)
        {
            try
            {
                if (!File.Exists(_externalLocksPath)) return;
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_externalLocksPath));
                if (loaded is null) return;
                foreach (var row in loaded.Where(x => File.Exists(x.Value))) _externalLocks[row.Key] = row.Value;
            }
            catch { }
        }
    }

    static string StableItemId(string station, DateTime hour, int index, long? songId, string title)
    {
        var raw = $"{station}|{hour:yyyyMMddHH}|{index}|{songId}|{title}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant()[..24];
    }

    static string RevisionFor(PlayoutScheduleEnvelope1520 env, IEnumerable<string> sourceRevisions)
    {
        var raw = string.Join('|', sourceRevisions.Distinct(StringComparer.Ordinal)) + "|" + string.Join(';', env.Items.Select(x => $"{x.Id}:{x.AssetId}:{x.SourceMediaPath}:{x.MediaPath}:{x.SourceHourStartUtc:O}:{x.AirTimeUtc:O}:{x.StartNextOffsetSeconds:0.###}:{x.FadeOutSeconds:0.###}"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant()[..24];
    }
}

sealed class RotationProjectWatch1520 : BackgroundService
{
    readonly ServerConfig _config;
    readonly IHubContext<PlayoutHub1520> _hub;
    readonly WebPlaylistStore1516 _store;
    readonly ScheduleGeneration1529 _generation;
    readonly FastPlaylistOverlay1529 _fastPlaylists;
    readonly ILogger<RotationProjectWatch1520> _logger;
    DateTime _writeUtc = DateTime.MinValue;
    long _length = -1;

    public RotationProjectWatch1520(ServerConfig config, IHubContext<PlayoutHub1520> hub, WebPlaylistStore1516 store, ScheduleGeneration1529 generation, FastPlaylistOverlay1529 fastPlaylists, ILogger<RotationProjectWatch1520> logger)
    { _config = config; _hub = hub; _store = store; _generation = generation; _fastPlaylists = fastPlaylists; _logger = logger; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (File.Exists(_config.ProjectPath))
                {
                    var info = new FileInfo(_config.ProjectPath);
                    // ObserveProject gebruikt in 1.5.29 ook een hash van de projectheader
                    // (SavedUtc staat daar), zodat dezelfde lengte/timestamp niet meer tot
                    // een onzichtbare playlistwijziging kan leiden.
                    var observed = _generation.ObserveProject();
                    if (_writeUtc != DateTime.MinValue && observed.Changed)
                    {
                        // Een planner/webedit die het centrale project rechtstreeks wijzigt is
                        // nieuwer en autoritair; een nog actieve remote playlist-overlay mag
                        // die nieuwe planning niet blijven afdekken.
                        // Een oudere full-save kan later op disk aankomen dan een nieuwere fast
                        // playlist snapshot. Alleen logisch nieuwere/even nieuwe SavedUtc mag de
                        // overlay uitschakelen; anders blijft Playout One de nieuwste planning zien.
                        var fullOwnsSchedule = _fastPlaylists.ClearIfFullProjectAtLeast(_generation.ProjectSavedUtc, "central project changed");
                        _store.InvalidateProjectCache1529();
                        var payload = new { stationId = "*", generation = observed.Generation, projectRevision = observed.ProjectRevision, fullProjectOwnsSchedule = fullOwnsSchedule, fastPlaylistOverlayActive = _fastPlaylists.IsActive, reason = "central project changed", utc = DateTimeOffset.UtcNow };
                        await _hub.Clients.All.SendAsync("SchedulePublished", payload, stoppingToken);
                        await _hub.Clients.All.SendAsync("ForceFullSync", payload, stoppingToken);
                        _logger.LogInformation("Rotation One project changed; Playout One full sync generation {Generation} published.", observed.Generation);
                    }
                    _writeUtc = info.LastWriteTimeUtc; _length = info.Length;
                }
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Could not inspect Rotation One project for playout notifications."); }
            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

/// <summary>
/// 1.5.40 – read-mostly VLACORA/RadioHub catalogue API.
///
/// Rotation One remains source of truth. This service exposes the existing VMP
/// music folders/songs and RankedLists without introducing a second database.
/// Reads are cached per project-file stamp. Chart writes share the exact same
/// mutation gate as the existing web playlist editor, create a backup and use
/// an atomic replace.
/// </summary>
sealed class HubCatalogApi1540
{
    readonly ServerConfig _config;
    readonly WebPlaylistStore1516 _webStore;
    readonly object _sync = new();
    readonly JsonSerializerOptions _json = new() { WriteIndented = false };
    JsonObject? _cachedProject;
    string _cachedStamp = "";
    string _cachedChartsRevision = "";
    string _cachedMusicRevision = "";

    public HubCatalogApi1540(ServerConfig config, WebPlaylistStore1516 webStore)
    {
        _config = config;
        _webStore = webStore;
    }

    public HubDomainRevisions1540 GetRevisions(string station)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            return new HubDomainRevisions1540
            {
                StationId = station,
                Project = ProjectStamp(),
                Music = _cachedMusicRevision,
                Charts = _cachedChartsRevision,
                GeneratedUtc = DateTimeOffset.UtcNow
            };
        }
    }

    public object GetMusicFolders(string station)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            var activeByFolder = new Dictionary<long, int>();
            foreach (var song in Array(root, "Songs").OfType<JsonObject>())
            {
                if (!StationActive(song, station)) continue;
                foreach (var id in FolderIds(song))
                    activeByFolder[id] = activeByFolder.TryGetValue(id, out var count) ? count + 1 : 1;
            }

            var rows = Array(root, "LocalFolders").OfType<JsonObject>()
                .Select(folder =>
                {
                    var id = L(folder, "Id");
                    return new HubMusicFolder1540
                    {
                        Id = id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        ParentId = NullableLong(folder["ParentId"])?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        Name = S(folder, "Name"),
                        FullPath = FirstNonEmpty(S(folder, "FullPath"), S(folder, "Name")),
                        SongCount = (int)Math.Max(0, L(folder, "SongCount")),
                        StationActiveSongCount = activeByFolder.TryGetValue(id, out var count) ? count : 0,
                        IsSchedulingCategory = B(folder, "IsSchedulingCategory", true),
                        Notes = S(folder, "Notes")
                    };
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.Name) || !string.IsNullOrWhiteSpace(x.FullPath))
                .OrderBy(x => x.FullPath, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new { stationId = station, revision = _cachedMusicRevision, folders = rows };
        }
    }

    public object GetMusicFolderSongs(string station, string folderId, int limit)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            var folder = ResolveFolder(root, folderId);
            if (folder is null) return new HubNotFound1540($"Muziekmap '{folderId}' bestaat niet in het actieve Rotation One-project.");
            var id = L(folder, "Id");
            var fullPath = FirstNonEmpty(S(folder, "FullPath"), S(folder, "Name"));
            var max = Math.Clamp(limit <= 0 ? 5000 : limit, 1, 10000);
            var songs = new List<HubMusicSong1540>();
            foreach (var song in Array(root, "Songs").OfType<JsonObject>())
            {
                if (!BelongsToFolder(song, id, fullPath)) continue;
                songs.Add(ToSong(song, station));
                if (songs.Count >= max) break;
            }
            return new
            {
                stationId = station,
                revision = _cachedMusicRevision,
                folder = new { id = id.ToString(), name = S(folder, "Name"), fullPath },
                totalReturned = songs.Count,
                truncated = songs.Count >= max,
                songs
            };
        }
    }

    public object GetMusicSong(string station, long songId)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            var song = Array(root, "Songs").OfType<JsonObject>().FirstOrDefault(x => L(x, "Id") == songId);
            if (song is null) return new HubNotFound1540($"Song '{songId}' bestaat niet in het actieve Rotation One-project.");
            return new { stationId = station, revision = _cachedMusicRevision, song = ToSong(song, station, includeDetails: true) };
        }
    }

    public object GetCharts(string station)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            var groups = ChartGroups(root);
            var result = groups.Select(group =>
            {
                var ordered = group.Lists.OrderByDescending(ChartSortDate).ThenByDescending(x => S(x, "Name"), StringComparer.OrdinalIgnoreCase).ToList();
                var current = ordered.FirstOrDefault(x => IsEditionActive(x, DateTime.Today)) ?? ordered.FirstOrDefault();
                return new HubChart1540
                {
                    Id = group.Id,
                    Name = group.Name,
                    Size = ordered.Count == 0 ? 0 : ordered.Max(ChartSize),
                    EditionCount = ordered.Count,
                    CurrentEditionId = current is null ? "" : S(current, "Id"),
                    Revision = HashChartGroup(group.Lists)
                };
            }).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return new { stationId = station, revision = _cachedChartsRevision, charts = result };
        }
    }

    public object GetChartEditions(string station, string chartId)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            var group = ChartGroups(root).FirstOrDefault(x => x.Id.Equals(chartId, StringComparison.OrdinalIgnoreCase));
            if (group is null) return new HubNotFound1540($"Hitlijst '{chartId}' bestaat niet.");
            var editions = group.Lists.OrderByDescending(ChartSortDate).Select(ToChartEditionSummary).ToList();
            return new { stationId = station, chartId = group.Id, chartName = group.Name, revision = HashChartGroup(group.Lists), editions };
        }
    }

    public object GetChartEdition(string station, string chartId, string editionId)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            var group = ChartGroups(root).FirstOrDefault(x => x.Id.Equals(chartId, StringComparison.OrdinalIgnoreCase));
            if (group is null) return new HubNotFound1540($"Hitlijst '{chartId}' bestaat niet.");
            var edition = group.Lists.FirstOrDefault(x => S(x, "Id").Equals(editionId, StringComparison.OrdinalIgnoreCase));
            if (edition is null) return new HubNotFound1540($"Hitlijsteditie '{editionId}' bestaat niet.");
            return ToChartEditionDetail(station, group, edition);
        }
    }

    public object GetChartRevision(string station)
    {
        lock (_sync)
        {
            var root = ReadProject();
            EnsureDomainRevisions(root);
            return new { stationId = station, revision = _cachedChartsRevision, generatedUtc = DateTimeOffset.UtcNow };
        }
    }

    public async Task<HubChartWriteResult1540> UpdateChartEditionAsync(string station, string chartId, string editionId, HubChartEditionWriteRequest1540 request, string editor, CancellationToken cancellationToken)
    {
        await _webStore.MutationGate1534.WaitAsync(cancellationToken);
        try
        {
            lock (_sync)
            {
                var root = ReadProject(force: true);
                var group = ChartGroups(root).FirstOrDefault(x => x.Id.Equals(chartId, StringComparison.OrdinalIgnoreCase));
                if (group is null) return HubChartWriteResult1540.Fail($"Hitlijst '{chartId}' bestaat niet.", 404);
                var edition = group.Lists.FirstOrDefault(x => S(x, "Id").Equals(editionId, StringComparison.OrdinalIgnoreCase));
                if (edition is null) return HubChartWriteResult1540.Fail($"Hitlijsteditie '{editionId}' bestaat niet.", 404);

                var currentRevision = HashChart(edition);
                if (!string.IsNullOrWhiteSpace(request.BaseRevision)
                    && !request.BaseRevision.Equals(currentRevision, StringComparison.Ordinal))
                    return HubChartWriteResult1540.Conflict(currentRevision, "De hitlijst is ondertussen gewijzigd in Rotation One. Herlaad de editie vóór je opnieuw opslaat.");

                request.Entries ??= [];
                if (request.Entries.Count == 0) return HubChartWriteResult1540.Fail("Een hitlijsteditie moet minstens één positie bevatten.", 400);
                if (request.Entries.Count > 500) return HubChartWriteResult1540.Fail("Rotation One ondersteunt maximaal 500 hitlijstposities per editie.", 400);
                var positions = request.Entries.Select((x, i) => x.Position > 0 ? x.Position : i + 1).ToList();
                if (positions.Any(x => x < 1 || x > 500) || positions.Distinct().Count() != positions.Count)
                    return HubChartWriteResult1540.Fail("Hitlijstposities moeten uniek en tussen 1 en 500 zijn.", 400);

                if (request.ValidFrom.HasValue) edition["BroadcastDate"] = request.ValidFrom.Value.Date;
                else if (request.PublishDate.HasValue) edition["BroadcastDate"] = request.PublishDate.Value.Date;
                if (request.ValidTo.HasValue) edition["BroadcastEndDate"] = request.ValidTo.Value.Date;
                var size = Math.Clamp(request.Size > 0 ? request.Size : positions.Max(), 1, 500);
                edition["ChartSize"] = size;

                var existing = Array(edition, "Entries").OfType<JsonObject>()
                    .GroupBy(x => (int)L(x, "Key")).ToDictionary(x => x.Key, x => x.First());
                var newEntries = new JsonArray();
                foreach (var row in request.Entries.OrderBy(x => x.Position > 0 ? x.Position : int.MaxValue))
                {
                    var pos = row.Position > 0 ? row.Position : newEntries.Count + 1;
                    JsonObject item;
                    if (existing.TryGetValue(pos, out var old)) item = old.DeepClone().AsObject();
                    else item = new JsonObject();

                    item["Order"] = Math.Max(1, size + 1 - pos);
                    item["Key"] = pos;
                    item["Artist"] = row.Artist ?? "";
                    item["Title"] = row.Title ?? "";
                    item["Notes"] = row.Notes ?? "";
                    item["PreviousPosition"] = row.PreviousPosition.HasValue ? JsonValue.Create(row.PreviousPosition.Value) : null;
                    item["WeeksInChart"] = Math.Max(1, row.Weeks <= 0 ? 1 : row.Weeks);
                    item["PeakPosition"] = Math.Clamp(row.Peak <= 0 ? pos : row.Peak, 1, 500);
                    item["Selected"] = true;
                    if (row.SongId.HasValue)
                    {
                        item["SongId"] = row.SongId.Value;
                        var song = Array(root, "Songs").OfType<JsonObject>().FirstOrDefault(x => L(x, "Id") == row.SongId.Value);
                        if (song is not null) ApplyStableSongLink(item, song);
                    }
                    else item["SongId"] = null;
                    newEntries.Add(item);
                }
                edition["Entries"] = newEntries;

                CreateBackup("vlacora-chart");
                AtomicSave(root);
                _webStore.InvalidateProjectCache1529();
                InvalidateCache();
                var reloaded = ReadProject(force: true);
                var updated = FindEdition(reloaded, chartId, editionId);
                var revision = updated is null ? ProjectStamp() : HashChart(updated);
                AppendHistory(editor, station, chartId, editionId, $"Hitlijsteditie bijgewerkt via Integration API • {request.Entries.Count} posities");
                return HubChartWriteResult1540.Success(revision, request.Entries.Count);
            }
        }
        catch (Exception ex)
        {
            return HubChartWriteResult1540.Fail(ex.Message, 500);
        }
        finally
        {
            _webStore.MutationGate1534.Release();
        }
    }

    JsonObject? FindEdition(JsonObject root, string chartId, string editionId)
    {
        var group = ChartGroups(root).FirstOrDefault(x => x.Id.Equals(chartId, StringComparison.OrdinalIgnoreCase));
        return group?.Lists.FirstOrDefault(x => S(x, "Id").Equals(editionId, StringComparison.OrdinalIgnoreCase));
    }

    void ApplyStableSongLink(JsonObject entry, JsonObject song)
    {
        entry["LinkedArtist"] = S(song, "Artist");
        entry["LinkedTitle"] = S(song, "Title");
        entry["LinkedFileName"] = S(song, "FileName");
        entry["LinkedLocalFileName"] = FirstNonEmpty(S(song, "LocalFileName"), S(song, "ManualLocalFileName"));
        entry["LinkedIsrc"] = S(song, "Isrc");
        entry["LinkedSpotifyId"] = S(song, "SpotifyId");
        entry["LinkedFolderPath"] = S(song, "AllFolders");
        entry["MatchStatus"] = "Gekoppeld via VLACORA API";
        entry["MatchedDisplay"] = $"{S(song, "Artist")} – {S(song, "Title")}";
        entry["MatchMethod"] = "SongId + stable metadata";
        entry["MatchConfidence"] = 100;
    }

    HubMusicSong1540 ToSong(JsonObject song, string station, bool includeDetails = false)
    {
        var profile = StationProfile(song, station);
        return new HubMusicSong1540
        {
            Id = L(song, "Id").ToString(System.Globalization.CultureInfo.InvariantCulture),
            Artist = S(song, "Artist"),
            Title = S(song, "Title"),
            ItemType = S(song, "ItemType", "Muziek"),
            Category = S(song, "Category"),
            AllFolders = S(song, "AllFolders"),
            FolderIdsCsv = S(song, "FolderIdsCsv"),
            DurationSeconds = D(song, "DurationSeconds"),
            Active = B(song, "Active", true),
            StationActive = profile is null ? B(song, "Active", true) : B(profile, "Active", true),
            StationCategory = profile is null ? S(song, "Category") : FirstNonEmpty(S(profile, "PrimaryCategory"), S(song, "Category")),
            Energy = (int)L(song, "Energy"),
            Mood = S(song, "Mood"),
            Genre = S(song, "Genre"),
            Language = S(song, "Language"),
            Year = (int)L(song, "Year"),
            Bpm = (int)L(song, "Bpm"),
            Isrc = S(song, "Isrc"),
            SpotifyId = S(song, "SpotifyId"),
            SpotifyImageUrl = S(song, "SpotifyImageUrl"),
            CueMarkers = includeDetails ? Array(song, "Markers").Select(x => x?.DeepClone()).Where(x => x is not null).Cast<JsonNode>().ToList() : []
        };
    }

    JsonObject? StationProfile(JsonObject song, string station)
        => Array(song, "StationProfiles").OfType<JsonObject>().FirstOrDefault(x => S(x, "StationName").Equals(station, StringComparison.OrdinalIgnoreCase));

    bool StationActive(JsonObject song, string station)
    {
        var profile = StationProfile(song, station);
        return profile is null ? B(song, "Active", true) : B(profile, "Active", true);
    }

    static IEnumerable<long> FolderIds(JsonObject song)
    {
        foreach (var part in S(song, "FolderIdsCsv").Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (long.TryParse(part, out var id)) yield return id;
    }

    static bool BelongsToFolder(JsonObject song, long id, string fullPath)
    {
        if (FolderIds(song).Contains(id)) return true;
        if (string.IsNullOrWhiteSpace(fullPath)) return false;
        return S(song, "AllFolders").Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(x => x.Equals(fullPath, StringComparison.OrdinalIgnoreCase));
    }

    static JsonObject? ResolveFolder(JsonObject root, string folderId)
    {
        var decoded = Uri.UnescapeDataString(folderId ?? "");
        if (long.TryParse(decoded, out var id))
            return Array(root, "LocalFolders").OfType<JsonObject>().FirstOrDefault(x => L(x, "Id") == id);
        return Array(root, "LocalFolders").OfType<JsonObject>().FirstOrDefault(x =>
            S(x, "FullPath").Equals(decoded, StringComparison.OrdinalIgnoreCase)
            || S(x, "Name").Equals(decoded, StringComparison.OrdinalIgnoreCase));
    }

    static List<HubChartGroupInternal1540> ChartGroups(JsonObject root)
    {
        return Array(root, "RankedLists").OfType<JsonObject>()
            .GroupBy(x => ChartFamilyName(x), StringComparer.OrdinalIgnoreCase)
            .Where(x => !string.IsNullOrWhiteSpace(x.Key))
            .Select(x => new HubChartGroupInternal1540 { Name = x.Key, Id = ChartFamilyId(x.Key), Lists = x.ToList() })
            .ToList();
    }

    static string ChartFamilyName(JsonObject list)
        => B(list, "IsWeeklyChart", false) ? FirstNonEmpty(S(list, "ChartName"), S(list, "Name")) : FirstNonEmpty(S(list, "Name"), S(list, "ChartName"));

    static string ChartFamilyId(string name)
    {
        var normalized = new string((name ?? "").Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        while (normalized.Contains("--", StringComparison.Ordinal)) normalized = normalized.Replace("--", "-", StringComparison.Ordinal);
        normalized = normalized.Trim('-');
        if (normalized.Length > 48) normalized = normalized[..48].TrimEnd('-');
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((name ?? "").Trim().ToLowerInvariant()))).ToLowerInvariant()[..8];
        return (string.IsNullOrWhiteSpace(normalized) ? "chart" : normalized) + "-" + hash;
    }

    static int ChartSize(JsonObject list)
    {
        var configured = (int)L(list, "ChartSize");
        return configured > 0 ? Math.Clamp(configured, 1, 500) : Math.Clamp(Array(list, "Entries").Count, 1, 500);
    }

    static DateTime ChartSortDate(JsonObject list)
    {
        var broadcast = ParseDate(list["BroadcastDate"]);
        if (broadcast.HasValue) return broadcast.Value.Date;
        var year = (int)L(list, "ChartYear");
        var week = (int)L(list, "ChartWeek");
        try
        {
            if (year > 0 && week > 0) return System.Globalization.ISOWeek.ToDateTime(year, Math.Clamp(week, 1, System.Globalization.ISOWeek.GetWeeksInYear(year)), DayOfWeek.Monday);
        }
        catch { }
        return ParseDate(list["ImportedAt"]) ?? DateTime.MinValue;
    }

    static bool IsEditionActive(JsonObject list, DateTime date)
    {
        var start = ParseDate(list["BroadcastDate"])?.Date;
        var end = ParseDate(list["BroadcastEndDate"])?.Date;
        if (start.HasValue && end.HasValue) return date.Date >= start.Value && date.Date <= end.Value;
        if (start.HasValue) return date.Date == start.Value;
        return false;
    }

    static HubChartEditionSummary1540 ToChartEditionSummary(JsonObject list)
    {
        var start = ParseDate(list["BroadcastDate"])?.Date;
        var end = ParseDate(list["BroadcastEndDate"])?.Date;
        if (!end.HasValue && start.HasValue && B(list, "IsWeeklyChart", false)) end = start.Value.AddDays(6);
        return new HubChartEditionSummary1540
        {
            Id = S(list, "Id"),
            ChartId = ChartFamilyId(ChartFamilyName(list)),
            Label = EditionLabel(list),
            PublishDate = start,
            ValidFrom = start,
            ValidTo = end,
            Status = "published",
            Size = ChartSize(list),
            Revision = HashChart(list),
            PreviousEditionId = S(list, "PreviousEditionId")
        };
    }

    static object ToChartEditionDetail(string station, HubChartGroupInternal1540 group, JsonObject list)
    {
        var summary = ToChartEditionSummary(list);
        var entries = Array(list, "Entries").OfType<JsonObject>()
            .OrderBy(x => L(x, "Key") <= 0 ? long.MaxValue : L(x, "Key"))
            .Select((entry, index) => new HubChartEntry1540
            {
                Id = $"{summary.Id}:{(L(entry, "Key") > 0 ? L(entry, "Key") : index + 1)}",
                Position = (int)(L(entry, "Key") > 0 ? L(entry, "Key") : index + 1),
                PreviousPosition = NullableLong(entry["PreviousPosition"]) is { } pp ? (int?)pp : null,
                SongId = NullableLong(entry["SongId"])?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Artist = S(entry, "Artist"),
                Title = S(entry, "Title"),
                Weeks = Math.Max(1, (int)L(entry, "WeeksInChart")),
                Peak = Math.Max(1, (int)(L(entry, "PeakPosition") > 0 ? L(entry, "PeakPosition") : L(entry, "Key"))),
                Notes = S(entry, "Notes"),
                Movement = Movement(entry)
            }).ToList();
        return new
        {
            stationId = station,
            id = summary.Id,
            chartId = group.Id,
            chartName = group.Name,
            label = summary.Label,
            publishDate = summary.PublishDate,
            validFrom = summary.ValidFrom,
            validTo = summary.ValidTo,
            status = summary.Status,
            size = summary.Size,
            revision = summary.Revision,
            previousEditionId = summary.PreviousEditionId,
            entries
        };
    }

    static string EditionLabel(JsonObject list)
    {
        if (!B(list, "IsWeeklyChart", false)) return FirstNonEmpty(S(list, "Name"), "Editie");
        var name = FirstNonEmpty(S(list, "ChartName"), S(list, "Name"), "Hitlijst");
        var year = (int)L(list, "ChartYear");
        var week = (int)L(list, "ChartWeek");
        return year > 0 && week > 0 ? $"{name} – week {week:00}/{year}" : name;
    }

    static string Movement(JsonObject entry)
    {
        var previous = NullableLong(entry["PreviousPosition"]);
        var current = (int)L(entry, "Key");
        if (!previous.HasValue) return B(entry, "IsReEntry", false) ? "RE" : "NEW";
        var delta = previous.Value - current;
        return delta == 0 ? "=" : delta > 0 ? $"+{delta}" : delta.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    void EnsureDomainRevisions(JsonObject root)
    {
        var stamp = ProjectStamp();
        if (_cachedChartsRevision.Length > 0 && _cachedMusicRevision.Length > 0 && _cachedStamp == stamp) return;
        _cachedChartsRevision = HashChartGroup(Array(root, "RankedLists").OfType<JsonObject>().ToList());
        _cachedMusicRevision = HashMusic(root);
        _cachedStamp = stamp;
    }

    static string HashChart(JsonObject list) => HashChartGroup([list]);

    static string HashChartGroup(IEnumerable<JsonObject> lists)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var list in lists.OrderBy(x => S(x, "Id"), StringComparer.OrdinalIgnoreCase))
        {
            AddHash(hash, S(list, "Id")); AddHash(hash, ChartFamilyName(list)); AddHash(hash, S(list, "ChartYear")); AddHash(hash, S(list, "ChartWeek"));
            AddHash(hash, S(list, "BroadcastDate")); AddHash(hash, S(list, "BroadcastEndDate")); AddHash(hash, S(list, "ChartSize"));
            foreach (var entry in Array(list, "Entries").OfType<JsonObject>().OrderBy(x => L(x, "Key")))
            {
                AddHash(hash, S(entry, "Key")); AddHash(hash, S(entry, "SongId")); AddHash(hash, S(entry, "Artist")); AddHash(hash, S(entry, "Title"));
                AddHash(hash, S(entry, "PreviousPosition")); AddHash(hash, S(entry, "WeeksInChart")); AddHash(hash, S(entry, "PeakPosition")); AddHash(hash, S(entry, "Notes"));
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()[..20];
    }

    static string HashMusic(JsonObject root)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var folder in Array(root, "LocalFolders").OfType<JsonObject>().OrderBy(x => L(x, "Id")))
        {
            AddHash(hash, S(folder, "Id")); AddHash(hash, S(folder, "ParentId")); AddHash(hash, S(folder, "Name")); AddHash(hash, S(folder, "FullPath")); AddHash(hash, S(folder, "SongCount"));
        }
        foreach (var song in Array(root, "Songs").OfType<JsonObject>().OrderBy(x => L(x, "Id")))
        {
            AddHash(hash, S(song, "Id")); AddHash(hash, S(song, "Artist")); AddHash(hash, S(song, "Title")); AddHash(hash, S(song, "AllFolders")); AddHash(hash, S(song, "FolderIdsCsv")); AddHash(hash, S(song, "Active"));
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()[..20];
    }

    static void AddHash(IncrementalHash hash, string? value)
    {
        var bytes = Encoding.UTF8.GetBytes((value ?? "") + "\u001f");
        hash.AppendData(bytes);
    }

    JsonObject ReadProject(bool force = false)
    {
        if (!File.Exists(_config.ProjectPath)) throw new FileNotFoundException("Centraal Rotation One-project niet gevonden.", _config.ProjectPath);
        var stamp = ProjectStamp();
        if (!force && _cachedProject is not null && _cachedStamp == stamp) return _cachedProject;
        using var input = new FileStream(_config.ProjectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1024 * 256, FileOptions.SequentialScan);
        var root = JsonNode.Parse(input)?.AsObject() ?? throw new InvalidDataException("Het centrale .vmp-project bevat geen geldig JSON-object.");
        _cachedProject = root;
        _cachedStamp = stamp;
        _cachedChartsRevision = "";
        _cachedMusicRevision = "";
        return root;
    }

    string ProjectStamp()
    {
        if (!File.Exists(_config.ProjectPath)) return "missing";
        var info = new FileInfo(_config.ProjectPath);
        return $"{info.Length:X}-{info.LastWriteTimeUtc.Ticks:X}-{HeaderSignature(_config.ProjectPath)}";
    }

    static string HeaderSignature(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 16 * 1024, FileOptions.SequentialScan);
            var buffer = new byte[Math.Min(16 * 1024, (int)Math.Min(int.MaxValue, stream.Length))];
            var read = stream.Read(buffer, 0, buffer.Length);
            return Convert.ToHexString(SHA256.HashData(buffer.AsSpan(0, read)))[..16];
        }
        catch { return "unknown"; }
    }

    void InvalidateCache()
    {
        _cachedProject = null;
        _cachedStamp = "";
        _cachedChartsRevision = "";
        _cachedMusicRevision = "";
    }

    void AtomicSave(JsonObject root)
    {
        var temp = _config.ProjectPath + ".hub1540.tmp";
        using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.SequentialScan))
        {
            JsonSerializer.Serialize(output, root, _json);
            output.Flush(true);
        }
        using (var verify = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.SequentialScan))
        {
            var probe = JsonSerializer.Deserialize<HubProjectSyntaxProbe1540>(verify);
            if (probe is null || string.IsNullOrWhiteSpace(probe.SaveFormatVersion))
                throw new InvalidDataException("De VLACORA API-save is geen geldig Rotation One-project.");
        }
        File.Move(temp, _config.ProjectPath, true);
    }

    void CreateBackup(string tag)
    {
        if (!File.Exists(_config.ProjectPath)) return;
        Directory.CreateDirectory(_config.BackupFolder);
        var name = Path.GetFileNameWithoutExtension(_config.ProjectPath);
        var path = Path.Combine(_config.BackupFolder, $"{name}_{tag}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.vmp");
        File.Copy(_config.ProjectPath, path, true);
        foreach (var old in Directory.EnumerateFiles(_config.BackupFolder, $"{name}_{tag}_*.vmp").OrderByDescending(File.GetLastWriteTimeUtc).Skip(20))
            try { File.Delete(old); } catch { }
    }

    void AppendHistory(string editor, string station, string chartId, string editionId, string detail)
    {
        try
        {
            Directory.CreateDirectory(_config.DataFolder);
            var row = new JsonObject
            {
                ["Utc"] = DateTimeOffset.UtcNow,
                ["Editor"] = string.IsNullOrWhiteSpace(editor) ? "Integration API" : editor,
                ["Station"] = station,
                ["Domain"] = "charts",
                ["ChartId"] = chartId,
                ["EditionId"] = editionId,
                ["Detail"] = detail
            };
            File.AppendAllText(Path.Combine(_config.DataFolder, "integration-history.jsonl"), row.ToJsonString() + Environment.NewLine);
        }
        catch { }
    }

    static JsonArray Array(JsonObject o, string name) => o[name] as JsonArray ?? new JsonArray();
    static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
    static string S(JsonObject o, string name, string fallback = "")
    {
        try { return o[name]?.GetValue<string>() ?? fallback; } catch { return o[name]?.ToString() ?? fallback; }
    }
    static long L(JsonObject o, string name)
    {
        try { return o[name]?.GetValue<long>() ?? 0; } catch { return long.TryParse(o[name]?.ToString(), out var value) ? value : 0; }
    }
    static long? NullableLong(JsonNode? node)
    {
        if (node is null) return null;
        try { return node.GetValue<long>(); } catch { return long.TryParse(node.ToString(), out var value) ? value : null; }
    }
    static double D(JsonObject o, string name)
    {
        try { return o[name]?.GetValue<double>() ?? 0; } catch { return double.TryParse(o[name]?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 0; }
    }
    static bool B(JsonObject o, string name, bool fallback)
    {
        try { return o[name]?.GetValue<bool>() ?? fallback; } catch { return bool.TryParse(o[name]?.ToString(), out var value) ? value : fallback; }
    }
    static DateTime? ParseDate(JsonNode? node)
    {
        if (node is null) return null;
        try { return node.GetValue<DateTime>(); } catch { return DateTime.TryParse(node.ToString(), out var value) ? value : null; }
    }
}

sealed class HubProjectSyntaxProbe1540 { public string SaveFormatVersion { get; set; } = ""; }
sealed record HubNotFound1540(string Error);
sealed class HubDomainRevisions1540
{
    public string StationId { get; set; } = "";
    public string Project { get; set; } = "";
    public string Music { get; set; } = "";
    public string Charts { get; set; } = "";
    public DateTimeOffset GeneratedUtc { get; set; }
}
sealed class HubMusicFolder1540
{
    public string Id { get; set; } = "";
    public string? ParentId { get; set; }
    public string Name { get; set; } = "";
    public string FullPath { get; set; } = "";
    public int SongCount { get; set; }
    public int StationActiveSongCount { get; set; }
    public bool IsSchedulingCategory { get; set; }
    public string Notes { get; set; } = "";
}
sealed class HubMusicSong1540
{
    public string Id { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string ItemType { get; set; } = "";
    public string Category { get; set; } = "";
    public string AllFolders { get; set; } = "";
    public string FolderIdsCsv { get; set; } = "";
    public double DurationSeconds { get; set; }
    public bool Active { get; set; }
    public bool StationActive { get; set; }
    public string StationCategory { get; set; } = "";
    public int Energy { get; set; }
    public string Mood { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Language { get; set; } = "";
    public int Year { get; set; }
    public int Bpm { get; set; }
    public string Isrc { get; set; } = "";
    public string SpotifyId { get; set; } = "";
    public string SpotifyImageUrl { get; set; } = "";
    public List<JsonNode> CueMarkers { get; set; } = [];
}
sealed class HubChartGroupInternal1540
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<JsonObject> Lists { get; set; } = [];
}
sealed class HubChart1540
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Size { get; set; }
    public int EditionCount { get; set; }
    public string CurrentEditionId { get; set; } = "";
    public string Revision { get; set; } = "";
}
sealed class HubChartEditionSummary1540
{
    public string Id { get; set; } = "";
    public string ChartId { get; set; } = "";
    public string Label { get; set; } = "";
    public DateTime? PublishDate { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string Status { get; set; } = "published";
    public int Size { get; set; }
    public string Revision { get; set; } = "";
    public string PreviousEditionId { get; set; } = "";
}
sealed class HubChartEntry1540
{
    public string Id { get; set; } = "";
    public int Position { get; set; }
    public int? PreviousPosition { get; set; }
    public string? SongId { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public int Weeks { get; set; }
    public int Peak { get; set; }
    public string Notes { get; set; } = "";
    public string Movement { get; set; } = "";
}
sealed class HubChartEditionWriteRequest1540
{
    public string BaseRevision { get; set; } = "";
    public string Label { get; set; } = "";
    public DateTime? PublishDate { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string Status { get; set; } = "published";
    public int Size { get; set; }
    public string ProgramName { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<HubChartEntryWrite1540> Entries { get; set; } = [];
}
sealed class HubChartEntryWrite1540
{
    public string Id { get; set; } = "";
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? SongId { get; set; }
    public int Position { get; set; }
    public int? PreviousPosition { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public int Weeks { get; set; } = 1;
    public int Peak { get; set; }
    public string Notes { get; set; } = "";
}
sealed class HubChartWriteResult1540
{
    public bool Ok { get; set; }
    public bool HasConflict { get; set; }
    public int StatusCode { get; set; } = 200;
    public string Revision { get; set; } = "";
    public string Message { get; set; } = "";
    public int EntryCount { get; set; }
    public static HubChartWriteResult1540 Success(string revision, int count) => new() { Ok = true, Revision = revision, EntryCount = count, Message = "Hitlijst opgeslagen in Rotation One." };
    public static HubChartWriteResult1540 Fail(string message, int statusCode) => new() { Ok = false, StatusCode = statusCode, Message = message };
    public static HubChartWriteResult1540 Conflict(string revision, string message) => new() { Ok = false, HasConflict = true, StatusCode = 409, Revision = revision, Message = message };
}

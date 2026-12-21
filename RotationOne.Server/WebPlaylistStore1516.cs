using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using VersuzMusicPlanner.Models;

sealed class WebPlaylistStore1516
{
    readonly string _projectPath;
    readonly string _dataFolder;
    readonly string _backupFolder;
    readonly object _sync = new();
    // 1.5.34: alle centrale .vmp-mutaties delen één korte gate. Een planningjob houdt
    // deze alleen vast bij snapshot/publish, nooit tijdens het eigenlijke plannen.
    public SemaphoreSlim MutationGate1534 { get; } = new(1, 1);
    static readonly JsonSerializerOptions CaseInsensitiveJsonOptions = new() { PropertyNameCaseInsensitive = true };
    readonly JsonSerializerOptions _json = new() { WriteIndented = false };
    readonly string _hourNotesPath;
    readonly string _historyPath;
    // 1.5.22: het productieproject kan honderden MB groot zijn. De webclient houdt daarom
    // één JSON-project in RAM en herlaadt uitsluitend wanneer het bestand extern wijzigt.
    JsonObject? _cachedProject1519;
    string _cachedProjectFullPath1519 = "";
    long _cachedProjectLength1519 = -1;
    DateTime _cachedProjectWriteUtc1519 = DateTime.MinValue;
    string _cachedProjectHeadSignature1529 = "";

    // 1.5.28 SAFE RESTORE: de station-dropdown mag nooit het volledige productieproject
    // van honderden MB als JsonObject hoeven te materialiseren. Deze kleine cache wordt
    // rechtstreeks uit hetzelfde 1.5.23-projectformaat opgebouwd.
    string[]? _cachedStations1528;
    long _cachedStationsLength1528 = -1;
    DateTime _cachedStationsWriteUtc1528 = DateTime.MinValue;
    string _cachedStationsHeadSignature1529 = "";

    public WebPlaylistStore1516(string projectPath, string dataFolder, string backupFolder)
    {
        _projectPath = projectPath;
        _dataFolder = dataFolder;
        _backupFolder = backupFolder;
        Directory.CreateDirectory(_dataFolder);
        Directory.CreateDirectory(_backupFolder);
        _hourNotesPath = Path.Combine(_dataFolder, "web-hour-notes.json");
        _historyPath = Path.Combine(_dataFolder, "web-playlist-history.jsonl");
    }

    // 1.5.29: expliciete cache-invalidation voor uploads/plannerwrites.
    // We vertrouwen niet langer uitsluitend op lengte + LastWriteTimeUtc, omdat een
    // atomische replace op sommige Windows/filesystem-combinaties dezelfde metadata kan
    // opleveren. Daardoor kon de Playout API een oude JsonObject-cache blijven serveren.
    public void InvalidateProjectCache1529()
    {
        lock (_sync)
        {
            _cachedProject1519 = null;
            _cachedProjectFullPath1519 = "";
            _cachedProjectLength1519 = -1;
            _cachedProjectWriteUtc1519 = DateTime.MinValue;
            _cachedProjectHeadSignature1529 = "";
            _cachedStations1528 = null;
            _cachedStationsLength1528 = -1;
            _cachedStationsWriteUtc1528 = DateTime.MinValue;
            _cachedStationsHeadSignature1529 = "";
        }
    }

    // 1.5.42: tijdens serverplanning mag de webcache geen tweede 200-300+ MB JsonObject
    // naast de planner/publish-DOM vasthouden. Alleen referenties worden losgelaten;
    // de centrale .vmp op disk verandert hierdoor uiteraard niet.
    public void ReleasePlanningMemory1542(bool forceGc = false)
    {
        InvalidateProjectCache1529();
        if (!forceGc) return;
        try
        {
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: false);
            GC.WaitForPendingFinalizers();
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: false);
        }
        catch { }
    }

    public string ProjectStamp1529()
    {
        lock (_sync)
        {
            if (!File.Exists(_projectPath)) return "missing";
            var info = new FileInfo(_projectPath);
            return $"{info.Length:X}-{info.LastWriteTimeUtc.Ticks:X}-{ComputeHeaderSignature1529(_projectPath)}";
        }
    }

    public int GetPlanningVariants1535()
    {
        lock (_sync)
        {
            try
            {
                var root = ReadProject();
                if (root["Settings"] is not JsonObject settings) return 5;
                var value = (int)L(settings, "PlanningVariants");
                return Math.Clamp(value <= 0 ? 5 : value, 1, 50);
            }
            catch { return 5; }
        }
    }

    public object GetStations()
    {
        lock (_sync)
        {
            if (!File.Exists(_projectPath)) throw new FileNotFoundException("Centraal Rotation One-project niet gevonden.", _projectPath);
            var info = new FileInfo(_projectPath);
            var headSignature1529 = ComputeHeaderSignature1529(_projectPath);
            if (_cachedStations1528 is not null
                && _cachedStationsLength1528 == info.Length
                && _cachedStationsWriteUtc1528 == info.LastWriteTimeUtc
                && string.Equals(_cachedStationsHeadSignature1529, headSignature1529, StringComparison.Ordinal))
                return _cachedStations1528;

            // Belangrijk: deze DTO bevat bewust GEEN songdata, playlisturen of templateinhoud.
            // System.Text.Json valideert/doorloopt het bestand maar slaat alle onbekende zware
            // secties over. Daardoor blijft de online stationkiezer werken bij 200-300+ MB VMP.
            using var input = new FileStream(_projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 256, FileOptions.SequentialScan);
            var index = JsonSerializer.Deserialize<StationDiscoveryProject1528>(input, CaseInsensitiveJsonOptions)
                        ?? new StationDiscoveryProject1528();
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var station in index.Stations ?? [])
            {
                var name = (station.Name ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(name) && !name.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) result.Add(name);
            }
            foreach (var station in index.PlannedPlaylists ?? [])
            {
                var name = (station.Station ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(name) && !name.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) result.Add(name);
            }
            var rows = result.OrderBy(x => x).ToArray();
            _cachedStations1528 = rows;
            _cachedStationsLength1528 = info.Length;
            _cachedStationsWriteUtc1528 = info.LastWriteTimeUtc;
            _cachedStationsHeadSignature1529 = headSignature1529;
            return rows;
        }
    }

    public WebHourResult1516 GetHour(string station, DateTime date, int hour)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var revision = ComputeRevision();
            var hourNode = FindHour(root, station, date, hour);
            var items = new List<WebPlaylistItem1516>();
            if (hourNode?["Items"] is JsonArray array)
            {
                for (var i = 0; i < array.Count; i++)
                    if (array[i] is JsonObject item) items.Add(ToDto(root, item, i));
            }
            return new WebHourResult1516
            {
                Station = station,
                Date = date.Date,
                Hour = Math.Clamp(hour, 0, 23),
                Revision = revision,
                Exists = hourNode is not null,
                TemplateName = hourNode is null ? "" : S(hourNode, "TemplateName"),
                MusicTemplateName = hourNode is null ? "" : S(hourNode, "MusicTemplateName"),
                HourNote = ReadHourNote(station, date, hour),
                Items = items
            };
        }
    }

    // 1.5.30: bulk schedule read for the native Playout API. The old GetSchedule path
    // called GetHour for every hour and then repeatedly searched the entire Songs array per
    // playlist item. On large production projects that multiplied work dramatically.
    // This method locks/reads the project once, builds a SongId index once, walks the wanted
    // station/day/hour tree once and returns all requested hours in one pass.
    public List<WebHourResult1516> GetHoursRange1530(string station, DateTime localFrom, DateTime localTo, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var revision = ComputeRevision();
            var result = new List<WebHourResult1516>();
            var fromHour = new DateTime(localFrom.Year, localFrom.Month, localFrom.Day, localFrom.Hour, 0, 0, DateTimeKind.Local);
            var toHour = new DateTime(localTo.Year, localTo.Month, localTo.Day, localTo.Hour, 0, 0, DateTimeKind.Local);
            var songIndex = BuildSongIndex1530(root);

            JsonObject? stationNode = null;
            foreach (var raw in root["PlannedPlaylists"]?.AsArray() ?? new JsonArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (raw is JsonObject st && S(st, "Station").Equals(station, StringComparison.OrdinalIgnoreCase))
                { stationNode = st; break; }
            }

            var byHour = new Dictionary<DateTime, JsonObject>();
            if (stationNode is not null)
            {
                foreach (var dayRaw in stationNode["Days"]?.AsArray() ?? new JsonArray())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (dayRaw is not JsonObject day) continue;
                    var dayDate = ParseDate(day["Date"])?.Date;
                    if (!dayDate.HasValue || dayDate.Value < fromHour.Date || dayDate.Value > toHour.Date) continue;
                    foreach (var hourRaw in day["Hours"]?.AsArray() ?? new JsonArray())
                    {
                        if (hourRaw is not JsonObject h) continue;
                        var hourStart = ParseDate(h["HourStart"]);
                        if (!hourStart.HasValue) continue;
                        var key = new DateTime(hourStart.Value.Year, hourStart.Value.Month, hourStart.Value.Day, hourStart.Value.Hour, 0, 0, DateTimeKind.Local);
                        if (key >= fromHour && key <= toHour) byHour[key] = h;
                    }
                }
            }

            for (var cursor = fromHour; cursor <= toHour; cursor = cursor.AddHours(1))
            {
                cancellationToken.ThrowIfCancellationRequested();
                byHour.TryGetValue(cursor, out var hourNode);
                var items = new List<WebPlaylistItem1516>();
                if (hourNode?["Items"] is JsonArray array)
                {
                    for (var i = 0; i < array.Count; i++)
                        if (array[i] is JsonObject item) items.Add(ToDto1530(root, songIndex, item, i));
                }
                result.Add(new WebHourResult1516
                {
                    Station = station,
                    Date = cursor.Date,
                    Hour = cursor.Hour,
                    Revision = revision,
                    Exists = hourNode is not null,
                    TemplateName = hourNode is null ? "" : S(hourNode, "TemplateName"),
                    MusicTemplateName = hourNode is null ? "" : S(hourNode, "MusicTemplateName"),
                    HourNote = ReadHourNote(station, cursor.Date, cursor.Hour),
                    Items = items
                });
            }
            return result;
        }
    }

    public PlanningSnapshot1534 CreatePlanningSnapshot1534(string snapshotPath, ServerPlanningJob1516 job)
    {
        MutationGate1534.Wait();
        try
        {
            lock (_sync)
            {
                if (!File.Exists(_projectPath)) throw new FileNotFoundException("Centraal Rotation One-project niet gevonden.", _projectPath);
                var revision = ProjectStamp1529();
                var folder = Path.GetDirectoryName(snapshotPath);
                if (!string.IsNullOrWhiteSpace(folder)) Directory.CreateDirectory(folder);
                var temp = snapshotPath + ".tmp";
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }

                using (var input = new FileStream(_projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1024 * 1024, FileOptions.SequentialScan))
                using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024, FileOptions.SequentialScan))
                {
                    input.CopyTo(output, 1024 * 1024);
                    output.Flush(true);
                }
                using (var verify = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.SequentialScan))
                {
                    var probe = JsonSerializer.Deserialize<ProjectSyntaxProbe1528>(verify);
                    if (probe is null || string.IsNullOrWhiteSpace(probe.SaveFormatVersion))
                        throw new InvalidDataException("De server kon geen geldige planningsnapshot van het centrale project maken.");
                }
                File.Move(temp, snapshotPath, true);

                // Uurrevisions worden alleen gebruikt om exact dezelfde playlisturen te beschermen.
                // 1.5.42: hiervoor materialiseren we UITSLUITEND PlannedPlaylists. De enorme
                // Songs/templates-secties worden streaming overgeslagen en blijven niet als
                // tweede full-project JsonObject in RAM tijdens de planning staan.
                var root = ReadPlanningOnlyRoot1542();
                var hourRevisions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var target in PlanningTargets1534(job))
                {
                    var key = HourKey(target.Station, target.Date, target.Hour);
                    hourRevisions[key] = ComputeHourRevision1534(FindHour(root, target.Station, target.Date, target.Hour));
                }
                return new PlanningSnapshot1534(snapshotPath, revision, DateTime.UtcNow, hourRevisions);
            }
        }
        finally { MutationGate1534.Release(); }
    }

    public PlanningPublishResult1534 PublishPlanningResult1534(string plannedProjectPath, ServerPlanningJob1516 job, string editor)
    {
        MutationGate1534.Wait();
        try
        {
            lock (_sync)
            {
                if (!File.Exists(_projectPath)) throw new FileNotFoundException("Het centrale Rotation One-project ontbreekt.", _projectPath);

                // 1.5.42: eerst de kleine BEST-uurfragmenten gebruiken. Daardoor hoeft de
                // server NIET tegelijk de volledige berekende snapshot én het actuele project
                // als JsonObject in RAM te houden. Oude 1.5.41-jobs zonder checkpointmap vallen
                // veilig terug op het vroegere snapshotpad.
                var checkpoint = TryReadBestPlanningCheckpoints1542(plannedProjectPath, job);
                List<(string Station, DateTime Date, int Hour, JsonObject Node)> plannedHours;
                if (checkpoint.Exists)
                {
                    plannedHours = checkpoint.Hours;
                }
                else
                {
                    if (!File.Exists(plannedProjectPath)) throw new FileNotFoundException("De berekende planningsnapshot ontbreekt.", plannedProjectPath);
                    JsonObject plannedRoot;
                    using (var input = new FileStream(plannedProjectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 256, FileOptions.SequentialScan))
                        plannedRoot = JsonNode.Parse(input)?.AsObject() ?? throw new InvalidDataException("De berekende planning bevat geen geldig projectobject.");
                    var targets = PlanningTargets1534(job).ToList();
                    plannedHours = new List<(string Station, DateTime Date, int Hour, JsonObject Node)>();
                    foreach (var target in targets)
                    {
                        var hourNode = FindHour(plannedRoot, target.Station, target.Date, target.Hour);
                        if (hourNode is null)
                            throw new InvalidDataException($"De planner leverde geen resultaat voor {target.Station} {target.Date:dd/MM/yyyy} {target.Hour:00}:00. Niets is gepubliceerd.");
                        plannedHours.Add((target.Station, target.Date, target.Hour, hourNode.DeepClone().AsObject()));
                    }
                    plannedRoot = null!;
                }

                // Laat een eventueel eerder gecachet full-project los vóór we de enige nog
                // noodzakelijke actuele project-DOM laden. Dit is de kern van de 97%-OOM-fix.
                ReleasePlanningMemory1542(false);
                var revisionBefore = ProjectStamp1529();
                var currentRoot = ReadProject();
                var publishable = new List<(string Station, DateTime Date, int Hour, JsonObject Node)>();
                var conflicts = new List<string>();
                foreach (var row in plannedHours)
                {
                    var key = HourKey(row.Station, row.Date, row.Hour);
                    var currentHourRevision = ComputeHourRevision1534(FindHour(currentRoot, row.Station, row.Date, row.Hour));
                    var snapshotHourRevision = job.TargetHourRevisions.TryGetValue(key, out var expected) ? expected : "";
                    if (!string.Equals(currentHourRevision, snapshotHourRevision, StringComparison.OrdinalIgnoreCase))
                    {
                        conflicts.Add(key);
                        continue;
                    }
                    publishable.Add(row);
                }

                if (publishable.Count > 0)
                {
                    CreateBackup();
                    foreach (var row in publishable)
                        ReplaceHour1534(currentRoot, row.Station, row.Date, row.Hour, row.Node);
                    currentRoot["SavedUtc"] = JsonValue.Create(DateTime.UtcNow);
                    AtomicSave(currentRoot);
                }
                var revisionAfter = ProjectStamp1529();
                AppendAdministrativeHistory(editor, "server-planning-publish",
                    $"job {job.Id} • snapshot {ShortRevision1534(job.SnapshotRevision)} • {publishable.Count} uur gemerged • {conflicts.Count} conflicturen behouden • checkpoint={checkpoint.Exists} • voor {ShortRevision1534(revisionBefore)} → na {ShortRevision1534(revisionAfter)}");

                // AtomicSave bewaart normaliter de DOM als webcache. Bij een planningpublish
                // willen we die juist loslaten zodat het geheugen na de zware commit terugvalt.
                InvalidateProjectCache1529();
                return new PlanningPublishResult1534(revisionBefore, revisionAfter, publishable.Count, conflicts.Count, conflicts);
            }
        }
        finally { MutationGate1534.Release(); }
    }

    sealed record PlanningCheckpointRead1542(bool Exists, List<(string Station, DateTime Date, int Hour, JsonObject Node)> Hours);

    PlanningCheckpointRead1542 TryReadBestPlanningCheckpoints1542(string plannedProjectPath, ServerPlanningJob1516 job)
    {
        var suffix = ".snapshot.vmp";
        var basePath = plannedProjectPath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? plannedProjectPath[..^suffix.Length]
            : plannedProjectPath;
        var root = basePath + ".checkpoints";
        var best = Path.Combine(root, "best");
        if (!Directory.Exists(root)) return new(false, new());
        if (!Directory.Exists(best))
            throw new InvalidDataException("Planningcheckpointmap bestaat, maar de BEST-map ontbreekt. De job wordt niet met oude snapshoturen gepubliceerd.");

        var byKey = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(best, "*.hour.json", SearchOption.AllDirectories))
        {
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.SequentialScan);
            var node = JsonNode.Parse(input)?.AsObject();
            if (node is null) continue;
            var station = S(node, "Station");
            var dt = ParseDate(node["HourStart"]);
            if (string.IsNullOrWhiteSpace(station) || !dt.HasValue) continue;
            byKey[HourKey(station, dt.Value.Date, dt.Value.Hour)] = node;
        }

        var rows = new List<(string Station, DateTime Date, int Hour, JsonObject Node)>();
        foreach (var target in PlanningTargets1534(job))
        {
            var key = HourKey(target.Station, target.Date, target.Hour);
            if (!byKey.TryGetValue(key, out var node))
                throw new InvalidDataException($"BEST-uurcheckpoint ontbreekt voor {target.Station} {target.Date:dd/MM/yyyy} {target.Hour:00}:00. Niets wordt gepubliceerd; automatische retry kan veilig hervatten.");
            rows.Add((target.Station, target.Date, target.Hour, node.DeepClone().AsObject()));
        }
        return new(true, rows);
    }

    IEnumerable<(string Station, DateTime Date, int Hour)> PlanningTargets1534(ServerPlanningJob1516 job)
    {
        var stations = job.Kind.Equals("MultiStation", StringComparison.OrdinalIgnoreCase) && job.Stations.Count > 0
            ? job.Stations
            : new List<string> { job.Station };
        foreach (var station in stations.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            for (var date = job.StartDate.Date; date <= job.EndDate.Date; date = date.AddDays(1))
            {
                var first = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase) || job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase)
                    ? Math.Clamp(job.StartHour, 0, 23) : 0;
                var last = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase) ? first
                    : job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(job.EndHour, first, 23) : 23;
                for (var hour = first; hour <= last; hour++) yield return (station, date, hour);
            }
        }
    }

    static void ReplaceHour1534(JsonObject root, string station, DateTime date, int hour, JsonObject replacement)
    {
        if (root["PlannedPlaylists"] is not JsonArray stations) root["PlannedPlaylists"] = stations = new JsonArray();
        var stationNode = stations.OfType<JsonObject>().FirstOrDefault(x => S(x, "Station").Equals(station, StringComparison.OrdinalIgnoreCase));
        if (stationNode is null)
        {
            stationNode = new JsonObject { ["Station"] = station, ["Days"] = new JsonArray() };
            stations.Add(stationNode);
        }
        if (stationNode["Days"] is not JsonArray days) stationNode["Days"] = days = new JsonArray();
        var dayNode = days.OfType<JsonObject>().FirstOrDefault(x => ParseDate(x["Date"])?.Date == date.Date);
        if (dayNode is null)
        {
            dayNode = new JsonObject { ["Date"] = JsonValue.Create(date.Date), ["Hours"] = new JsonArray() };
            days.Add(dayNode);
        }
        if (dayNode["Hours"] is not JsonArray hours) dayNode["Hours"] = hours = new JsonArray();
        var replaceIndex = -1;
        for (var i = 0; i < hours.Count; i++)
        {
            if (hours[i] is not JsonObject existing) continue;
            var dt = ParseDate(existing["HourStart"]);
            if (dt.HasValue && dt.Value.Hour == Math.Clamp(hour, 0, 23)) { replaceIndex = i; break; }
        }
        replacement["HourStart"] = JsonValue.Create(date.Date.AddHours(Math.Clamp(hour, 0, 23)));
        replacement["Station"] = station;
        if (replaceIndex >= 0) hours[replaceIndex] = replacement; else hours.Add(replacement);

        var orderedHours = hours.OfType<JsonObject>().OrderBy(x => ParseDate(x["HourStart"]) ?? DateTime.MaxValue).Select(x => (JsonNode)x).ToList();
        hours.Clear(); foreach (var node in orderedHours) hours.Add(node);
        var orderedDays = days.OfType<JsonObject>().OrderBy(x => ParseDate(x["Date"]) ?? DateTime.MaxValue).Select(x => (JsonNode)x).ToList();
        days.Clear(); foreach (var node in orderedDays) days.Add(node);
    }

    static string ComputeHourRevision1534(JsonObject? hour)
    {
        if (hour is null) return "<missing>";
        var bytes = System.Text.Encoding.UTF8.GetBytes(hour.ToJsonString());
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    static string ShortRevision1534(string? revision)
    {
        var value = (revision ?? "").Trim();
        return value.Length <= 12 ? value : value[..12];
    }

    public object GetPlanningRefresh(ServerPlanningJob1516 job)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var stationNames = job.Kind.Equals("MultiStation", StringComparison.OrdinalIgnoreCase) && job.Stations.Count > 0
                ? job.Stations
                : new List<string> { job.Station };
            var hours = new List<JsonObject>();
            foreach (var station in stationNames.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                for (var date = job.StartDate.Date; date <= job.EndDate.Date; date = date.AddDays(1))
                {
                    var first = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase) || job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase)
                        ? Math.Clamp(job.StartHour, 0, 23) : 0;
                    var last = job.Kind.Equals("Hour", StringComparison.OrdinalIgnoreCase) ? first
                        : job.Kind.Equals("Range", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(job.EndHour, first, 23) : 23;
                    for (var hour = first; hour <= last; hour++)
                    {
                        var found = FindHour(root, station, date, hour);
                        if (found is null) continue;
                        var clone = found.DeepClone().AsObject();
                        clone["Station"] = station;
                        hours.Add(clone);
                    }
                }
            }
            return new { revision = ComputeRevision(), hours };
        }
    }


    // 1.5.22: browserbeheer voor uurtemplates/muziekblokken en grote playlistperiodes.
    public object GetTemplates(string? station)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var wanted = (station ?? "").Trim();
            bool Visible(JsonObject o)
            {
                var st = S(o, "StationName", "Alle zenders");
                return string.IsNullOrWhiteSpace(wanted) || wanted.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)
                    || st.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) || st.Equals(wanted, StringComparison.OrdinalIgnoreCase);
            }
            var hours = (root["HourTemplates"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>().Where(Visible).Select(x => x.DeepClone()).ToArray();
            var music = (root["MusicBlocks"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>().Where(Visible).Select(x => x.DeepClone()).ToArray();
            return new { revision = ComputeRevision(), station = wanted, hourTemplates = hours, musicBlocks = music };
        }
    }

    public WebEditResult1516 SaveTemplate(WebTemplateSaveRequest1522 req, string editor)
    {
        MutationGate1534.Wait();
        try
        {
        lock (_sync)
        {
            if (!File.Exists(_projectPath)) return WebEditResult1516.Fail("Het centrale project bestaat niet.");
            var currentRevision = ComputeRevision();
            if (!string.IsNullOrWhiteSpace(req.BaseRevision) && !currentRevision.Equals(req.BaseRevision, StringComparison.OrdinalIgnoreCase))
                return WebEditResult1516.Conflict(currentRevision, "Het project is ondertussen gewijzigd. Herlaad de templates voordat je opslaat.");

            JsonObject template;
            try { template = JsonNode.Parse(req.Template.GetRawText())?.AsObject() ?? throw new InvalidDataException(); }
            catch { return WebEditResult1516.Fail("De template-inhoud is geen geldig JSON-object."); }

            var kind = (req.Kind ?? "").Trim().ToLowerInvariant();
            var arrayName = kind is "hour" or "hourtemplate" ? "HourTemplates" : kind is "music" or "musicblock" ? "MusicBlocks" : "";
            if (string.IsNullOrWhiteSpace(arrayName)) return WebEditResult1516.Fail("Onbekend templatetype.");
            var name = S(template, "Name").Trim();
            if (string.IsNullOrWhiteSpace(name)) return WebEditResult1516.Fail("Een template moet een naam hebben.");
            if (string.IsNullOrWhiteSpace(S(template, "StationName"))) template["StationName"] = "Alle zenders";
            var id = L(template, "Id");
            if (id == 0) { id = -DateTime.UtcNow.Ticks; template["Id"] = id; }
            if (arrayName == "HourTemplates" && template["Elements"] is not JsonArray) template["Elements"] = new JsonArray();
            if (arrayName == "MusicBlocks" && template["Positions"] is not JsonArray) template["Positions"] = new JsonArray();

            var root = ReadProject();
            if (root[arrayName] is not JsonArray array) root[arrayName] = array = new JsonArray();
            var index = -1;
            for (var i = 0; i < array.Count; i++)
            {
                if (array[i] is not JsonObject row) continue;
                if ((id != 0 && L(row, "Id") == id) || (S(row, "Name").Equals(name, StringComparison.OrdinalIgnoreCase) && S(row, "StationName", "Alle zenders").Equals(S(template, "StationName", "Alle zenders"), StringComparison.OrdinalIgnoreCase))) { index = i; break; }
            }
            CreateBackup();
            if (index >= 0) array[index] = template; else array.Add(template);
            AtomicSave(root);
            var revision = ComputeRevision();
            AppendAdministrativeHistory(editor, "template-save", $"{arrayName}: {name}");
            return new WebEditResult1516 { Ok = true, Revision = revision, Message = $"Template '{name}' centraal opgeslagen." };
        }
    
        }
        finally { MutationGate1534.Release(); }
    }

    public WebRangeDeleteResult1522 DeleteRange(WebPlaylistDeleteRangeRequest1522 req, string editor)
    {
        MutationGate1534.Wait();
        try
        {
        lock (_sync)
        {
            if (!File.Exists(_projectPath)) return WebRangeDeleteResult1522.Fail("Het centrale project bestaat niet.");
            if (string.IsNullOrWhiteSpace(req.Station)) return WebRangeDeleteResult1522.Fail("Kies een station.");
            var currentRevision = ComputeRevision();
            if (!string.IsNullOrWhiteSpace(req.BaseRevision) && !currentRevision.Equals(req.BaseRevision, StringComparison.OrdinalIgnoreCase))
                return WebRangeDeleteResult1522.Conflict(currentRevision, "Het project is ondertussen gewijzigd. Herlaad eerst.");

            var start = req.StartDate.Date.AddHours(Math.Clamp(req.StartHour, 0, 23));
            var end = req.EndDate.Date.AddHours(Math.Clamp(req.EndHour, 0, 23)).AddHours(1).AddTicks(-1);
            if (end < start) return WebRangeDeleteResult1522.Fail("De einddatum/-tijd ligt vóór de start.");
            if ((end - start).TotalDays > 62) return WebRangeDeleteResult1522.Fail("Verwijder maximaal 62 dagen per bewerking.");

            var root = ReadProject();
            var removedHours = 0; var removedItems = 0;
            foreach (var st in (root["PlannedPlaylists"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
            {
                if (!S(st, "Station").Equals(req.Station, StringComparison.OrdinalIgnoreCase)) continue;
                if (st["Days"] is not JsonArray days) continue;
                for (var di = days.Count - 1; di >= 0; di--)
                {
                    if (days[di] is not JsonObject day || day["Hours"] is not JsonArray hours) continue;
                    for (var hi = hours.Count - 1; hi >= 0; hi--)
                    {
                        if (hours[hi] is not JsonObject hour) continue;
                        var dt = ParseDate(hour["HourStart"]);
                        if (!dt.HasValue || dt.Value < start || dt.Value > end) continue;
                        removedItems += (hour["Items"] as JsonArray)?.Count ?? 0;
                        hours.RemoveAt(hi); removedHours++;
                    }
                    if (hours.Count == 0) days.RemoveAt(di);
                }
            }
            if (removedHours == 0) return new WebRangeDeleteResult1522 { Ok = true, Revision = currentRevision, Message = "In deze periode stonden geen playlists.", RemovedHours = 0, RemovedItems = 0 };
            CreateBackup(); AtomicSave(root);
            var revision = ComputeRevision();
            AppendAdministrativeHistory(editor, "playlist-range-delete", $"{req.Station}: {start:dd/MM/yyyy HH}:00 → {end:dd/MM/yyyy HH}:59 • {removedHours} uren / {removedItems} items");
            return new WebRangeDeleteResult1522 { Ok = true, Revision = revision, Message = $"{removedHours} playlisturen verwijderd ({removedItems} items).", RemovedHours = removedHours, RemovedItems = removedItems };
        }
    
        }
        finally { MutationGate1534.Release(); }
    }

    // 1.5.35: server-side TPI refresh. The browser only sends station + period.
    // All .tpi files and all audio-duration checks have already been resolved on RotationOne.Server.
    public WebTrafficRefreshResult1535 RefreshAdvertising1535(
        WebTrafficRefreshRequest1535 req,
        IReadOnlyList<PlaylistItem> imported,
        IReadOnlyList<string> files,
        IReadOnlyList<string> warnings,
        string serverFolder,
        string editor)
    {
        MutationGate1534.Wait();
        try
        {
            lock (_sync)
            {
                if (!File.Exists(_projectPath)) return WebTrafficRefreshResult1535.Fail("Het centrale project bestaat niet.");
                var station = (req.Station ?? "").Trim();
                if (string.IsNullOrWhiteSpace(station)) return WebTrafficRefreshResult1535.Fail("Kies een station.");
                var start = req.StartDate.Date;
                var end = req.EndDate.Date;
                if (end < start) (start, end) = (end, start);
                if ((end - start).TotalDays > 62) return WebTrafficRefreshResult1535.Fail("Ververs maximaal 63 dagen TPI per opdracht.");

                var root = ReadProject();
                if (root["Traffic"] is not JsonArray traffic) root["Traffic"] = traffic = new JsonArray();

                // Replace only dates for which the server actually imported new TPI spots.
                // Missing/empty TPI days deliberately keep the old cache and old playlist commercials.
                var refreshedDates = imported.Select(x => x.Start.Date).ToHashSet();
                var removedCache = 0;
                for (var i = traffic.Count - 1; i >= 0; i--)
                {
                    if (traffic[i] is not JsonObject row) continue;
                    var dt = ParseDate(row["Start"]);
                    if (!dt.HasValue || !refreshedDates.Contains(dt.Value.Date)) continue;
                    var rowStation = S(row, "Station");
                    if (!string.IsNullOrWhiteSpace(rowStation) && !rowStation.Equals(station, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!IsAdvertisingRelated1535(row)) continue;
                    traffic.RemoveAt(i);
                    removedCache++;
                }
                foreach (var item in imported.OrderBy(x => x.Start)) traffic.Add(ToTrafficJson1535(item, station));

                var sourceByHour = imported
                    .Where(x => x.Start.Date >= start && x.Start.Date <= end)
                    .GroupBy(x => (x.Start.Date, Hour: (x.TrafficBlockStart ?? x.Start).Hour))
                    .ToDictionary(g => g.Key, g => g.GroupBy(x => Math.Max(1, x.TrafficBlockNumber)).ToDictionary(b => b.Key, b => b.OrderBy(x => x.Start).ToList()));

                var blocksReplaced = 0;
                var spotsInserted = 0;
                var missingBlocks = 0;
                var hoursTouched = 0;
                var localWarnings = warnings.ToList();

                foreach (var stationNode in (root["PlannedPlaylists"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
                {
                    if (!S(stationNode, "Station").Equals(station, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var day in (stationNode["Days"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
                    {
                        var dayDate = ParseDate(day["Date"])?.Date;
                        if (!dayDate.HasValue || dayDate.Value < start || dayDate.Value > end) continue;
                        foreach (var hourNode in (day["Hours"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
                        {
                            var hourStart = ParseDate(hourNode["HourStart"]);
                            if (!hourStart.HasValue) continue;
                            if (!sourceByHour.TryGetValue((hourStart.Value.Date, hourStart.Value.Hour), out var sourceBlocks))
                            {
                                // No new TPI for this hour: keep the currently planned commercials intact.
                                var expectedWithoutSource = ExpectedAdvertisingBlocks1535(root, station, hourNode);
                                missingBlocks += expectedWithoutSource.Count;
                                continue;
                            }
                            if (hourNode["Items"] is not JsonArray items) continue;
                            var expectedBlocks = ExpectedAdvertisingBlocks1535(root, station, hourNode);
                            foreach (var templateBlock in expectedBlocks)
                            {
                                if (!sourceBlocks.TryGetValue(templateBlock, out var source) || source.Count == 0)
                                {
                                    missingBlocks++;
                                    continue;
                                }

                                var group = items.OfType<JsonObject>()
                                    .Where(x => IsAdvertisingRelated1535(x) && AdvertisingBlockNumber1535(x) == templateBlock)
                                    .OrderBy(x => ParseDate(x["Start"]) ?? DateTime.MaxValue)
                                    .ToList();
                                if (group.Count == 0)
                                {
                                    missingBlocks++;
                                    localWarnings.Add($"{station} {hourStart.Value:dd/MM HH}:00 • Advertising blok {templateBlock}: geen bestaand playlistblok/placeholder gevonden; muziekplanning bewust niet verplaatst.");
                                    continue;
                                }

                                bool Imaging(JsonObject x)
                                {
                                    var type = S(x, "Type");
                                    var cat = S(x, "Category");
                                    var src = S(x, "Source");
                                    return type.Equals("Jingle", StringComparison.OrdinalIgnoreCase)
                                           || cat.Contains("Advertising imaging", StringComparison.OrdinalIgnoreCase)
                                           || src.Contains("Pub In", StringComparison.OrdinalIgnoreCase)
                                           || src.Contains("Pub Out", StringComparison.OrdinalIgnoreCase);
                                }

                                var replaceable = group.Where(x => !Imaging(x)).ToList();
                                DateTime insertAt;
                                DateTime oldEnd;
                                if (replaceable.Count > 0)
                                {
                                    insertAt = replaceable.Min(x => ParseDate(x["Start"]) ?? hourStart.Value);
                                    oldEnd = replaceable.Max(x => (ParseDate(x["Start"]) ?? insertAt).AddSeconds(Math.Max(0, D(x, "DurationSeconds"))));
                                }
                                else
                                {
                                    var pubIn = group.Where(Imaging).OrderBy(x => ParseDate(x["Start"]) ?? DateTime.MaxValue).FirstOrDefault(x => S(x, "Source").Contains("Pub In", StringComparison.OrdinalIgnoreCase));
                                    insertAt = pubIn is null
                                        ? group.Min(x => ParseDate(x["Start"]) ?? hourStart.Value)
                                        : (ParseDate(pubIn["Start"]) ?? hourStart.Value).AddSeconds(Math.Max(0, D(pubIn, "DurationSeconds")));
                                    oldEnd = insertAt;
                                }

                                foreach (var old in replaceable) items.Remove(old);
                                var inserted = new List<JsonObject>();
                                var cursor = insertAt;
                                foreach (var spot in source)
                                {
                                    var node = ToTrafficJson1535(spot, station);
                                    node["Start"] = cursor;
                                    node["Type"] = "Advertising";
                                    node["Category"] = "Advertising";
                                    node["Locked"] = true;
                                    node["TemplateAdvertisingBlockNumber"] = templateBlock;
                                    var notes = S(node, "Notes");
                                    node["Notes"] = (string.IsNullOrWhiteSpace(notes) ? "" : notes + " • ") + $"AdvertisingBlock={templateBlock} • SourceTpiBlock={Math.Max(1, spot.TrafficBlockNumber)}";
                                    items.Add(node);
                                    inserted.Add(node);
                                    cursor = cursor.AddSeconds(Math.Max(0, spot.Duration.TotalSeconds));
                                }

                                var delta = cursor - oldEnd;
                                if (Math.Abs(delta.TotalMilliseconds) > 1)
                                {
                                    foreach (var later in items.OfType<JsonObject>().Where(x => !inserted.Contains(x)).ToList())
                                    {
                                        var startAt = ParseDate(later["Start"]);
                                        if (startAt.HasValue && startAt.Value >= oldEnd)
                                            later["Start"] = startAt.Value.Add(delta);
                                    }
                                }
                                SortHourItems1535(items);
                                blocksReplaced++;
                                spotsInserted += source.Count;
                            }
                            if (expectedBlocks.Count > 0) hoursTouched++;
                        }
                    }
                }

                CreateBackup();
                AtomicSave(root);
                var revision = ComputeRevision();
                AppendAdministrativeHistory(editor, "tpi-advertising-refresh",
                    $"{station}: {start:dd/MM/yyyy} → {end:dd/MM/yyyy} • servermap {serverFolder} • {files.Count} TPI • {blocksReplaced} blokken • {spotsInserted} spots");
                return new WebTrafficRefreshResult1535
                {
                    Ok = true,
                    Revision = revision,
                    Message = $"TPI reclame ververst: {files.Count} bestand(en), {blocksReplaced} blok(ken), {spotsInserted} spot(s).",
                    Station = station,
                    StartDate = start,
                    EndDate = end,
                    ServerFolder = serverFolder,
                    FilesRead = files.Count,
                    ImportedSpots = imported.Count,
                    RemovedCachedSpots = removedCache,
                    HoursTouched = hoursTouched,
                    BlocksReplaced = blocksReplaced,
                    SpotsInserted = spotsInserted,
                    MissingBlocks = missingBlocks,
                    Warnings = localWarnings.Distinct().Take(200).ToList()
                };
            }
        }
        finally { MutationGate1534.Release(); }
    }

    static JsonObject ToTrafficJson1535(PlaylistItem item, string station) => new()
    {
        ["SongId"] = item.SongId.HasValue ? JsonValue.Create(item.SongId.Value) : null,
        ["Start"] = item.Start,
        ["Type"] = string.IsNullOrWhiteSpace(item.Type) ? "Advertising" : item.Type,
        ["Artist"] = item.Artist,
        ["Title"] = item.Title,
        ["Category"] = string.IsNullOrWhiteSpace(item.Category) ? "Advertising" : item.Category,
        ["Station"] = station,
        ["Source"] = string.IsNullOrWhiteSpace(item.Source) ? "Advert" : item.Source,
        ["FileName"] = item.FileName,
        ["TrafficBlockNumber"] = Math.Max(1, item.TrafficBlockNumber),
        ["TemplateAdvertisingBlockNumber"] = item.TemplateAdvertisingBlockNumber,
        ["TrafficBlockStart"] = item.TrafficBlockStart.HasValue ? JsonValue.Create(item.TrafficBlockStart.Value) : null,
        ["TrafficSourceFile"] = item.TrafficSourceFile,
        ["DurationSeconds"] = Math.Max(0, item.Duration.TotalSeconds),
        ["Locked"] = true,
        ["Notes"] = item.Notes,
        ["PresenterText"] = item.PresenterText,
        ["DjNotes"] = item.DjNotes,
        ["FadeInSeconds"] = item.FadeInSeconds,
        ["FadeOutSeconds"] = item.FadeOutSeconds,
        ["OverlapSeconds"] = item.OverlapSeconds,
        ["StartNextOffsetSeconds"] = item.StartNextOffsetSeconds,
        ["GainDb"] = item.GainDb,
        ["Muted"] = item.Muted,
        ["Solo"] = item.Solo,
        ["IsSweeper"] = item.IsSweeper,
        ["SweeperDuckDb"] = item.SweeperDuckDb,
        ["SweeperBedOffsetSeconds"] = item.SweeperBedOffsetSeconds,
        ["TransitionCurve"] = item.TransitionCurve
    };

    static bool IsAdvertisingRelated1535(JsonObject item)
    {
        var type = S(item, "Type");
        var category = S(item, "Category");
        var source = S(item, "Source");
        var notes = S(item, "Notes");
        return type.Contains("Advert", StringComparison.OrdinalIgnoreCase)
               || type.Contains("Commercial", StringComparison.OrdinalIgnoreCase)
               || category.Contains("Advert", StringComparison.OrdinalIgnoreCase)
               || source.Contains("Advert", StringComparison.OrdinalIgnoreCase)
               || notes.Contains("AdvertisingBlock=", StringComparison.OrdinalIgnoreCase);
    }

    static int AdvertisingBlockNumber1535(JsonObject item)
    {
        var template = (int)L(item, "TemplateAdvertisingBlockNumber");
        if (template > 0) return template;
        var traffic = (int)L(item, "TrafficBlockNumber");
        if (traffic > 0) return traffic;
        var text = S(item, "Notes") + " " + S(item, "Title");
        var m = Regex.Match(text, @"(?:AdvertisingBlock\s*=|Advertising\s+blok\s+)(?<n>\d+)", RegexOptions.IgnoreCase);
        return m.Success && int.TryParse(m.Groups["n"].Value, out var n) ? Math.Max(1, n) : 0;
    }

    static List<int> ExpectedAdvertisingBlocks1535(JsonObject root, string station, JsonObject hourNode)
    {
        var result = new HashSet<int>();
        foreach (var item in (hourNode["Items"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
        {
            if (!IsAdvertisingRelated1535(item)) continue;
            var n = AdvertisingBlockNumber1535(item);
            if (n > 0) result.Add(n);
        }
        var templateName = S(hourNode, "TemplateName");
        if (!string.IsNullOrWhiteSpace(templateName))
        {
            var candidates = (root["HourTemplates"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>()
                .Where(x => S(x, "Name").Equals(templateName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => S(x, "StationName", "Alle zenders").Equals(station, StringComparison.OrdinalIgnoreCase));
            var template = candidates.FirstOrDefault(x => S(x, "StationName", "Alle zenders").Equals(station, StringComparison.OrdinalIgnoreCase)
                                                     || S(x, "StationName", "Alle zenders").Equals("Alle zenders", StringComparison.OrdinalIgnoreCase));
            if (template?["Elements"] is JsonArray elements)
            {
                foreach (var element in elements.OfType<JsonObject>().Where(x => S(x, "Type").Equals("Advertising", StringComparison.OrdinalIgnoreCase)))
                {
                    var n = (int)L(element, "AdvertisingBlock");
                    result.Add(Math.Max(1, n));
                }
            }
        }
        return result.OrderBy(x => x).ToList();
    }

    static void SortHourItems1535(JsonArray items)
    {
        var ordered = items.OfType<JsonObject>()
            .OrderBy(x => ParseDate(x["Start"]) ?? DateTime.MaxValue)
            .Select(x => (JsonNode)x)
            .ToList();
        items.Clear();
        foreach (var row in ordered) items.Add(row);
    }

    public object SearchLibrary(string query, string? type, int limit)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var q = (query ?? "").Trim();
            var wantedType = (type ?? "").Trim();
            limit = Math.Clamp(limit, 1, 100);
            var rows = new List<object>();
            foreach (var node in root["Songs"]?.AsArray() ?? new JsonArray())
            {
                if (node is not JsonObject song) continue;
                if (!B(song, "Active", true)) continue;
                var itemType = S(song, "ItemType", "Muziek");
                if (!string.IsNullOrWhiteSpace(wantedType) && !wantedType.Equals("Alle", StringComparison.OrdinalIgnoreCase)
                    && !itemType.Equals(wantedType, StringComparison.OrdinalIgnoreCase)) continue;
                var artist = S(song, "Artist");
                var title = S(song, "Title");
                var category = S(song, "Category");
                var folders = S(song, "AllFolders");
                if (!string.IsNullOrWhiteSpace(q)
                    && !(artist.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || title.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || category.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || folders.Contains(q, StringComparison.OrdinalIgnoreCase))) continue;
                rows.Add(new
                {
                    id = L(song, "Id"), artist, title, category, itemType, folders,
                    durationSeconds = D(song, "DurationSeconds"),
                    fileName = FirstNonEmpty(S(song, "ServerFileName"), S(song, "FileName"))
                });
                if (rows.Count >= limit) break;
            }
            return rows;
        }
    }

    public WebEditResult1516 Edit(WebPlaylistEditRequest1516 req, string editor)
    {
        MutationGate1534.Wait();
        try
        {
        lock (_sync)
        {
            if (!File.Exists(_projectPath)) return WebEditResult1516.Fail("Het centrale project bestaat niet.");
            var currentRevision = ComputeRevision();
            if (!string.IsNullOrWhiteSpace(req.BaseRevision)
                && !currentRevision.Equals(req.BaseRevision, StringComparison.OrdinalIgnoreCase))
                return WebEditResult1516.Conflict(currentRevision, "De playlist is ondertussen gewijzigd. Herlaad het uur voordat je opnieuw opslaat.");

            var root = ReadProject();
            var hourNode = FindHour(root, req.Station, req.Date, req.Hour);
            if (hourNode is null) return WebEditResult1516.Fail("Dit uur bestaat nog niet in de centrale planning.");
            if (hourNode["Items"] is not JsonArray items) hourNode["Items"] = items = new JsonArray();

            var action = (req.Action ?? "").Trim().ToLowerInvariant();
            string detail;
            switch (action)
            {
                case "move":
                    if (!ValidIndex(items, req.Index) || !ValidIndex(items, req.TargetIndex)) return WebEditResult1516.Fail("Ongeldige positie.");
                    var moved = items[req.Index];
                    items.RemoveAt(req.Index);
                    var target = Math.Clamp(req.TargetIndex, 0, items.Count);
                    items.Insert(target, moved);
                    detail = $"item verplaatst {req.Index + 1} → {target + 1}";
                    break;

                case "delete":
                    if (!ValidIndex(items, req.Index)) return WebEditResult1516.Fail("Ongeldige positie.");
                    var deletedTitle = items[req.Index] is JsonObject d ? $"{S(d, "Artist")} - {S(d, "Title")}".Trim(' ', '-') : "item";
                    items.RemoveAt(req.Index);
                    detail = $"verwijderd: {deletedTitle}";
                    break;

                case "note":
                    if (!ValidIndex(items, req.Index) || items[req.Index] is not JsonObject noteItem) return WebEditResult1516.Fail("Ongeldige positie.");
                    noteItem["DjNotes"] = req.DjNotes ?? "";
                    noteItem["PresenterText"] = req.PresenterText ?? "";
                    detail = $"DJ-/presentatietekst aangepast op positie {req.Index + 1}";
                    break;

                case "mix":
                    if (!ValidIndex(items, req.Index) || items[req.Index] is not JsonObject mixItem) return WebEditResult1516.Fail("Ongeldige positie.");
                    // A = outgoing. In de desktop Mix Editor horen Fade Out, Start Next,
                    // gain/mute/solo bij A; Fade In/Overlap/Curve horen bij het inkomende B-item.
                    mixItem["FadeOutSeconds"] = Clamp(req.FadeOutSeconds, 0, 60);
                    mixItem["StartNextOffsetSeconds"] = Clamp(req.StartNextOffsetSeconds, 0, 600);
                    mixItem["GainDb"] = Clamp(req.GainDb, -24, 24);
                    if (req.Muted.HasValue) mixItem["Muted"] = req.Muted.Value;
                    if (req.Solo.HasValue) mixItem["Solo"] = req.Solo.Value;

                    var incomingEdited = false;
                    if (ValidIndex(items, req.IncomingIndex) && items[req.IncomingIndex] is JsonObject incomingItem)
                    {
                        var incomingIsSweeper = B(incomingItem, "IsSweeper", false)
                                                || S(incomingItem, "Type").Contains("sweeper", StringComparison.OrdinalIgnoreCase);
                        if (!incomingIsSweeper)
                        {
                            incomingItem["FadeInSeconds"] = Clamp(req.IncomingFadeInSeconds ?? req.FadeInSeconds, 0, 60);
                            incomingItem["OverlapSeconds"] = Clamp(req.IncomingOverlapSeconds ?? req.OverlapSeconds, 0, 60);
                            if (req.IncomingGainDb.HasValue) incomingItem["GainDb"] = Clamp(req.IncomingGainDb, -24, 24);
                            var incomingCurve = req.IncomingTransitionCurve ?? req.TransitionCurve;
                            if (!string.IsNullOrWhiteSpace(incomingCurve)) incomingItem["TransitionCurve"] = incomingCurve.Trim();
                            if (req.IncomingMuted.HasValue) incomingItem["Muted"] = req.IncomingMuted.Value;
                            if (req.IncomingSolo.HasValue) incomingItem["Solo"] = req.IncomingSolo.Value;
                            incomingEdited = true;
                        }
                    }

                    // 1.5.35: in Rotation One (net als in Playout One) horen sweeper-offset en
                    // ducking bij het sweeper-item zelf. De oude webeditor schreef deze waarden
                    // ten onrechte op song A, waardoor Playout One ze niet betrouwbaar kon gebruiken.
                    var editedSweepers = 0;
                    foreach (var sweeperEdit in req.Sweepers ?? [])
                    {
                        if (!ValidIndex(items, sweeperEdit.Index) || items[sweeperEdit.Index] is not JsonObject sweeperItem) continue;
                        var isSweeper = B(sweeperItem, "IsSweeper", false)
                                        || S(sweeperItem, "Type").Contains("sweeper", StringComparison.OrdinalIgnoreCase);
                        if (!isSweeper) continue;
                        sweeperItem["IsSweeper"] = true;
                        sweeperItem["SweeperBedOffsetSeconds"] = Clamp(sweeperEdit.OffsetSeconds, -60, 120);
                        sweeperItem["SweeperDuckDb"] = Clamp(sweeperEdit.DuckDb, -36, 0);
                        editedSweepers++;
                    }
                    // Backward compatibility for older 1.5.35 web payloads: if no explicit
                    // sweeper list is supplied, apply the legacy fields to the first following sweeper.
                    if (editedSweepers == 0 && (req.SweeperBedOffsetSeconds.HasValue || req.SweeperDuckDb.HasValue))
                    {
                        for (var si = req.Index + 1; si < items.Count; si++)
                        {
                            if (items[si] is not JsonObject sweeperItem) continue;
                            var isSweeper = B(sweeperItem, "IsSweeper", false)
                                            || S(sweeperItem, "Type").Contains("sweeper", StringComparison.OrdinalIgnoreCase);
                            if (!isSweeper) break;
                            sweeperItem["IsSweeper"] = true;
                            if (req.SweeperBedOffsetSeconds.HasValue) sweeperItem["SweeperBedOffsetSeconds"] = Clamp(req.SweeperBedOffsetSeconds, -60, 120);
                            if (req.SweeperDuckDb.HasValue) sweeperItem["SweeperDuckDb"] = Clamp(req.SweeperDuckDb, -36, 0);
                            editedSweepers = 1;
                            break;
                        }
                    }
                    detail = $"web mix/segue aangepast op positie {req.Index + 1}" + (incomingEdited ? $" → {req.IncomingIndex + 1}" : "") + (editedSweepers > 0 ? $" • {editedSweepers} sweeper(s)" : "");
                    break;

                case "insert":
                    var song = FindSong(root, req.SongId);
                    if (song is null) return WebEditResult1516.Fail("Item niet gevonden in de centrale bibliotheek.");
                    var insertIndex = Math.Clamp(req.TargetIndex < 0 ? items.Count : req.TargetIndex, 0, items.Count);
                    items.Insert(insertIndex, NewPlaylistItem(song, req.Station, req.Date, req.Hour));
                    detail = $"bibliotheekitem toegevoegd op positie {insertIndex + 1}";
                    break;

                case "hournote":
                    SaveHourNote(req.Station, req.Date, req.Hour, req.HourNote ?? "", editor);
                    AppendHistory(editor, req, "uurnotitie aangepast");
                    return new WebEditResult1516 { Ok = true, Revision = currentRevision, Message = "Uurnotitie opgeslagen." };

                default:
                    return WebEditResult1516.Fail("Onbekende webbewerking.");
            }

            RecalculateStarts(hourNode, req.Date, req.Hour);
            CreateBackup();
            AtomicSave(root);
            var revision = ComputeRevision();
            AppendHistory(editor, req, detail);
            return new WebEditResult1516 { Ok = true, Revision = revision, Message = detail };
        }
    
        }
        finally { MutationGate1534.Release(); }
    }

    public object History(string station, DateTime date, int hour, int limit)
    {
        lock (_sync)
        {
            if (!File.Exists(_historyPath)) return Array.Empty<object>();
            var key = HourKey(station, date, hour);
            var result = new List<JsonObject>();
            foreach (var line in File.ReadLines(_historyPath).Reverse())
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    if (JsonNode.Parse(line) is not JsonObject obj) continue;
                    if (!S(obj, "HourKey").Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
                    result.Add(obj);
                    if (result.Count >= Math.Clamp(limit, 1, 100)) break;
                }
                catch { }
            }
            return result;
        }
    }

    sealed class ProjectSyntaxProbe1528
    {
        public string SaveFormatVersion { get; set; } = "";
    }

    sealed class StationDiscoveryProject1528
    {
        public List<StationDiscoveryRow1528> Stations { get; set; } = [];
        public List<PlannedStationDiscoveryRow1528> PlannedPlaylists { get; set; } = [];
    }

    sealed class StationDiscoveryRow1528
    {
        public string Name { get; set; } = "";
    }

    sealed class PlannedStationDiscoveryRow1528
    {
        public string Station { get; set; } = "";
    }

    sealed class PlanningOnlyProject1542
    {
        public JsonArray? PlannedPlaylists { get; set; }
    }

    JsonObject ReadPlanningOnlyRoot1542()
    {
        if (!File.Exists(_projectPath)) throw new FileNotFoundException("Centraal Rotation One-project niet gevonden.", _projectPath);
        using var input = new FileStream(_projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            1024 * 256, FileOptions.SequentialScan);
        var projection = JsonSerializer.Deserialize<PlanningOnlyProject1542>(input, CaseInsensitiveJsonOptions)
            ?? new PlanningOnlyProject1542();
        return new JsonObject
        {
            ["PlannedPlaylists"] = projection.PlannedPlaylists ?? new JsonArray()
        };
    }

    JsonObject ReadProject()
    {
        if (!File.Exists(_projectPath)) throw new FileNotFoundException("Centraal Rotation One-project niet gevonden.", _projectPath);
        var info = new FileInfo(_projectPath);
        var headSignature1529 = ComputeHeaderSignature1529(_projectPath);
        if (_cachedProject1519 is not null
            && string.Equals(_cachedProjectFullPath1519, info.FullName, StringComparison.OrdinalIgnoreCase)
            && _cachedProjectLength1519 == info.Length
            && _cachedProjectWriteUtc1519 == info.LastWriteTimeUtc
            && string.Equals(_cachedProjectHeadSignature1529, headSignature1529, StringComparison.Ordinal))
            return _cachedProject1519;

        // 1.5.28: zelfde JsonObject-model als 1.5.23, maar zonder eerst een gigantische
        // UTF-16 string te maken. Dit verandert de inhoudelijke mapping niet.
        using var input = new FileStream(_projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 256, FileOptions.SequentialScan);
        var parsed = JsonNode.Parse(input)?.AsObject()
                     ?? throw new InvalidDataException("Het centrale .vmp-project bevat geen geldig JSON-object.");
        RememberProjectCache1519(parsed);
        return parsed;
    }

    void RememberProjectCache1519(JsonObject root)
    {
        try
        {
            var info = new FileInfo(_projectPath);
            info.Refresh();
            _cachedProject1519 = root;
            _cachedProjectFullPath1519 = info.FullName;
            _cachedProjectLength1519 = info.Exists ? info.Length : -1;
            _cachedProjectWriteUtc1519 = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
            _cachedProjectHeadSignature1529 = info.Exists ? ComputeHeaderSignature1529(info.FullName) : "";
        }
        catch
        {
            _cachedProject1519 = root;
            _cachedProjectFullPath1519 = _projectPath;
            _cachedProjectLength1519 = -1;
            _cachedProjectWriteUtc1519 = DateTime.MinValue;
        }
    }


    static string ComputeHeaderSignature1529(string path)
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


    static JsonObject? FindHour(JsonObject root, string station, DateTime date, int hour)
    {
        foreach (var stationNode in root["PlannedPlaylists"]?.AsArray() ?? new JsonArray())
        {
            if (stationNode is not JsonObject st || !S(st, "Station").Equals(station, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var dayNode in st["Days"]?.AsArray() ?? new JsonArray())
            {
                if (dayNode is not JsonObject day || ParseDate(day["Date"])?.Date != date.Date) continue;
                foreach (var hourRaw in day["Hours"]?.AsArray() ?? new JsonArray())
                {
                    if (hourRaw is not JsonObject h) continue;
                    var dt = ParseDate(h["HourStart"]);
                    if (dt.HasValue && dt.Value.Hour == Math.Clamp(hour, 0, 23)) return h;
                }
            }
        }
        return null;
    }

    static JsonObject? FindSong(JsonObject root, long? id)
    {
        if (!id.HasValue) return null;
        return (root["Songs"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>().FirstOrDefault(x => L(x, "Id") == id.Value);
    }

    static JsonObject NewPlaylistItem(JsonObject song, string station, DateTime date, int hour)
    {
        var fileName = FirstNonEmpty(S(song, "ServerFileName"), S(song, "FileName"));
        return new JsonObject
        {
            ["SongId"] = L(song, "Id"), ["Start"] = date.Date.AddHours(hour), ["Type"] = S(song, "ItemType", "Muziek"),
            ["Artist"] = S(song, "Artist"), ["Title"] = S(song, "Title"), ["Category"] = S(song, "Category"), ["Station"] = station,
            ["Source"] = "Web", ["FileName"] = fileName, ["DurationSeconds"] = Math.Max(0, D(song, "DurationSeconds")), ["Locked"] = false,
            ["Notes"] = "", ["PresenterText"] = "", ["DjNotes"] = "", ["IntroText"] = "", ["OutroText"] = "",
            ["FadeInSeconds"] = 0, ["FadeOutSeconds"] = 0, ["OverlapSeconds"] = 0, ["StartNextOffsetSeconds"] = 0,
            ["GainDb"] = D(song, "GainDb"), ["Muted"] = false, ["Solo"] = false, ["IsSweeper"] = false, ["TransitionCurve"] = "Lineair"
        };
    }

    // 1.5.35: web timing volgt exact hetzelfde eigenaarsmodel als de desktop/Playout One mixeditor.
    // Overlap hoort bij het INKOMENDE primaire item (B); sweepers zijn overlays en mogen de
    // primaire muziek-/playlistketen dus niet opschuiven.
    static void RecalculateStarts(JsonObject hourNode, DateTime date, int hour)
    {
        if (hourNode["Items"] is not JsonArray items) return;
        var rows = items.OfType<JsonObject>().ToList();
        if (rows.Count == 0) return;

        var hourStart = date.Date.AddHours(Math.Clamp(hour, 0, 23));
        static bool IsSweeper1535(JsonObject item)
            => B(item, "IsSweeper", false)
               || S(item, "Type").Contains("sweeper", StringComparison.OrdinalIgnoreCase);

        // Pass 1: alleen primaire items vormen de chronologische keten. De overlap van B
        // bepaalt waar B begint ten opzichte van A, zoals in de desktop mixeditor.
        JsonObject? previousPrimary = null;
        foreach (var item in rows)
        {
            if (IsSweeper1535(item)) continue;

            if (previousPrimary is null)
            {
                item["Start"] = hourStart;
            }
            else
            {
                var previousStart = ParseDate(previousPrimary["Start"]) ?? hourStart;
                var previousDuration = Math.Max(0, D(previousPrimary, "DurationSeconds"));
                var incomingOverlap = Math.Clamp(D(item, "OverlapSeconds"), 0, previousDuration);
                item["Start"] = previousStart.AddSeconds(Math.Max(0, previousDuration - incomingOverlap));
            }

            previousPrimary = item;
        }

        // Pass 2: sweepers zijn overlays. Hun offset is relatief aan de eerstvolgende
        // primaire song (B), precies zoals Playout One ze in de segue-timeline legt.
        for (var i = 0; i < rows.Count; i++)
        {
            var sweeper = rows[i];
            if (!IsSweeper1535(sweeper)) continue;

            JsonObject? nextPrimary = null;
            for (var j = i + 1; j < rows.Count; j++)
            {
                if (IsSweeper1535(rows[j])) continue;
                nextPrimary = rows[j];
                break;
            }

            var offsetSeconds = Math.Clamp(D(sweeper, "SweeperBedOffsetSeconds"), -300, 600);
            if (nextPrimary is not null)
            {
                var incomingStart = ParseDate(nextPrimary["Start"]) ?? hourStart;
                sweeper["Start"] = incomingStart.AddSeconds(offsetSeconds);
                continue;
            }

            // Een losse sweeper aan het einde krijgt een veilige fallback op het einde van
            // het vorige primaire item, zonder andere items te verschuiven.
            JsonObject? priorPrimary = null;
            for (var j = i - 1; j >= 0; j--)
            {
                if (IsSweeper1535(rows[j])) continue;
                priorPrimary = rows[j];
                break;
            }
            if (priorPrimary is not null)
            {
                var priorStart = ParseDate(priorPrimary["Start"]) ?? hourStart;
                var priorDuration = Math.Max(0, D(priorPrimary, "DurationSeconds"));
                sweeper["Start"] = priorStart.AddSeconds(priorDuration + offsetSeconds);
            }
            else
            {
                sweeper["Start"] = hourStart.AddSeconds(offsetSeconds);
            }
        }
    }

    static Dictionary<long, JsonObject> BuildSongIndex1530(JsonObject root)
    {
        var result = new Dictionary<long, JsonObject>();
        foreach (var song in (root["Songs"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
        {
            var id = L(song, "Id");
            if (id != 0 && !result.ContainsKey(id)) result[id] = song;
        }
        return result;
    }

    WebPlaylistItem1516 ToDto(JsonObject root, JsonObject x, int index)
        => ToDto1530(root, BuildSongIndex1530(root), x, index);

    WebPlaylistItem1516 ToDto1530(JsonObject root, IReadOnlyDictionary<long, JsonObject> songIndex, JsonObject x, int index)
    {
        var songId = NullableLong(x["SongId"]);
        JsonObject? song = null;
        if (songId.HasValue) songIndex.TryGetValue(songId.Value, out song);
        var markers = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (song?["CueMarkers"] is JsonArray cueMarkers)
        {
            foreach (var raw in cueMarkers.OfType<JsonObject>())
            {
                var name = S(raw, "Name").Trim();
                if (string.IsNullOrWhiteSpace(name)) continue;
                markers[name] = Math.Max(0, D(raw, "Seconds"));
            }
        }
        // ServerFileName is a server-side convenience field. SourceFileName deliberately
        // mirrors the old direct-VMP Playout One order: planned FileName first, then the
        // song's original FileName/ManualLocal/Local path. This value may remain useful
        // even when Rotation One Server cannot open that drive/share itself.
        var sourcePath = FirstNonEmpty(S(x, "FileName"));
        if (string.IsNullOrWhiteSpace(sourcePath) && song is not null)
            sourcePath = FirstNonEmpty(S(song, "FileName"), S(song, "ManualLocalFileName"), S(song, "LocalFileName"), S(song, "ServerFileName"));

        var itemPath = FirstNonEmpty(S(x, "ServerFileName"), S(x, "FileName"));
        if (string.IsNullOrWhiteSpace(itemPath) && song is not null)
            itemPath = FirstNonEmpty(S(song, "ServerFileName"), S(song, "ManualLocalFileName"), S(song, "LocalFileName"), S(song, "FileName"));
        return new WebPlaylistItem1516
        {
            Index = index,
            SongId = songId,
            Start = ParseDate(x["Start"]),
            Type = S(x, "Type", "Muziek"), Artist = S(x, "Artist"), Title = S(x, "Title"), Category = S(x, "Category"), FileName = itemPath, SourceFileName = sourcePath,
            DurationSeconds = D(x, "DurationSeconds"), Locked = B(x, "Locked", false), DjNotes = S(x, "DjNotes"), PresenterText = S(x, "PresenterText"),
            FadeInSeconds = D(x, "FadeInSeconds"), FadeOutSeconds = D(x, "FadeOutSeconds"), OverlapSeconds = D(x, "OverlapSeconds"),
            StartNextOffsetSeconds = D(x, "StartNextOffsetSeconds"), GainDb = D(x, "GainDb"), Source = S(x, "Source"),
            TransitionCurve = S(x, "TransitionCurve", "Lineair"),
            IsSweeper = B(x, "IsSweeper", false) || S(x, "Type").Contains("sweeper", StringComparison.OrdinalIgnoreCase),
            SweeperBedOffsetSeconds = D(x, "SweeperBedOffsetSeconds"), SweeperDuckDb = D(x, "SweeperDuckDb"),
            Muted = B(x, "Muted", false), Solo = B(x, "Solo", false), Markers = markers,
            ExternalProfileId = S(x, "ExternalProfileId"), ExternalKind = S(x, "ExternalKind"), ExternalStatus = S(x, "ExternalStatus"),
            ExternalSourceFolder = S(x, "ExternalSourceFolder"), ExternalFilePattern = S(x, "ExternalFilePattern"), ExternalUseNewestFile = B(x, "ExternalUseNewestFile", false),
            ExternalResolveAtPlayout = B(x, "ExternalResolveAtPlayout", false), ExternalMaxAgeMinutes = (int)D(x, "ExternalMaxAgeMinutes"), ExternalPreloadMinutes = (int)D(x, "ExternalPreloadMinutes"),
            ExternalPollSeconds = (int)D(x, "ExternalPollSeconds"), ExternalFallbackMode = S(x, "ExternalFallbackMode"), ExternalFallbackFileName = S(x, "ExternalFallbackFileName"),
            ExternalDjName = S(x, "ExternalDjName"), ExternalRdsText = S(x, "ExternalRdsText"), ExternalExpectedDurationSeconds = (int)D(x, "ExternalExpectedDurationSeconds")
        };
    }

    // 1.5.30: hydrate compact fast-overlay items in one indexed pass instead of doing
    // one linear Songs-array lookup per missing filename/marker set.
    public void HydratePlaylistItems1530(IEnumerable<WebPlaylistItem1516> items, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var songIndex = BuildSongIndex1530(root);
            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!item.SongId.HasValue || !songIndex.TryGetValue(item.SongId.Value, out var song)) continue;
                if (string.IsNullOrWhiteSpace(item.SourceFileName))
                    item.SourceFileName = FirstNonEmpty(S(song, "FileName"), S(song, "ManualLocalFileName"), S(song, "LocalFileName"), S(song, "ServerFileName"));
                if (string.IsNullOrWhiteSpace(item.FileName))
                    item.FileName = FirstNonEmpty(S(song, "ServerFileName"), S(song, "ManualLocalFileName"), S(song, "LocalFileName"), S(song, "FileName"));
                if (item.Markers.Count == 0 && song["CueMarkers"] is JsonArray cueMarkers)
                {
                    foreach (var raw in cueMarkers.OfType<JsonObject>())
                    {
                        var name = S(raw, "Name").Trim();
                        if (!string.IsNullOrWhiteSpace(name)) item.Markers[name] = Math.Max(0, D(raw, "Seconds"));
                    }
                }
            }
        }
    }

    public string GetAudioPath(string station, DateTime date, int hour, int index)
    {
        lock (_sync)
        {
            var root = ReadProject();
            var hourNode = FindHour(root, station, date, hour);
            if (hourNode?["Items"] is not JsonArray items || !ValidIndex(items, index) || items[index] is not JsonObject item) return "";
            var direct = FirstNonEmpty(S(item, "ServerFileName"), S(item, "FileName"));
            if (!string.IsNullOrWhiteSpace(direct)) return direct;
            var song = FindSong(root, NullableLong(item["SongId"]));
            return song is null ? "" : FirstNonEmpty(S(song, "ServerFileName"), S(song, "ManualLocalFileName"), S(song, "LocalFileName"), S(song, "FileName"));
        }
    }

    // 1.5.29 FAST PLAYLIST LANE: overlay-items hebben mogelijk nog geen FileName of
    // cue markers in hun kleine playlistpayload. Resolveer die dan stabiel via SongId
    // tegen de centrale songdatabase in het .vmp, niet via een oude playlistindex.
    public string GetSongAudioPath1529(long? songId)
    {
        lock (_sync)
        {
            var song = FindSong(ReadProject(), songId);
            return song is null ? "" : FirstNonEmpty(S(song, "ServerFileName"), S(song, "ManualLocalFileName"), S(song, "LocalFileName"), S(song, "FileName"));
        }
    }

    public Dictionary<string, double> GetSongMarkers1529(long? songId)
    {
        lock (_sync)
        {
            var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var song = FindSong(ReadProject(), songId);
            if (song?["CueMarkers"] is not JsonArray cueMarkers) return result;
            foreach (var raw in cueMarkers.OfType<JsonObject>())
            {
                var name = S(raw, "Name").Trim();
                if (!string.IsNullOrWhiteSpace(name)) result[name] = Math.Max(0, D(raw, "Seconds"));
            }
            return result;
        }
    }

    void AtomicSave(JsonObject root)
    {
        var temp = _projectPath + ".webedit.tmp";
        using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.SequentialScan))
        {
            JsonSerializer.Serialize(output, root, _json);
            output.Flush(true);
        }
        using (var verify = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.SequentialScan))
        {
            var probe = JsonSerializer.Deserialize<ProjectSyntaxProbe1528>(verify);
            if (probe is null || string.IsNullOrWhiteSpace(probe.SaveFormatVersion))
                throw new InvalidDataException("De webedit-save is geen geldig Rotation One-project.");
        }
        File.Move(temp, _projectPath, true);
        RememberProjectCache1519(root);
        _cachedStations1528 = null;
    }

    void CreateBackup()
    {
        if (!File.Exists(_projectPath)) return;
        Directory.CreateDirectory(_backupFolder);
        var name = Path.GetFileNameWithoutExtension(_projectPath);
        var path = Path.Combine(_backupFolder, $"{name}_web_{DateTime.Now:yyyyMMdd_HHmmss_fff}.vmp");
        File.Copy(_projectPath, path, true);
        foreach (var old in Directory.EnumerateFiles(_backupFolder, $"{name}_web_*.vmp").OrderByDescending(File.GetLastWriteTimeUtc).Skip(20))
            try { File.Delete(old); } catch { }
    }

    string ComputeRevision()
    {
        if (!File.Exists(_projectPath)) return "";
        // Optimistic-lock revision only needs to change when the central project changes.
        // Hashing a 250+ MB VMP on every web request made simple playlist browsing unnecessarily slow.
        var info = new FileInfo(_projectPath);
        return $"{info.Length:X}-{info.LastWriteTimeUtc.Ticks:X}";
    }


    string ReadHourNote(string station, DateTime date, int hour)
    {
        var all = ReadHourNotes();
        return all.TryGetValue(HourKey(station, date, hour), out var note) ? note.Text : "";
    }

    void SaveHourNote(string station, DateTime date, int hour, string text, string editor)
    {
        var all = ReadHourNotes();
        all[HourKey(station, date, hour)] = new HourNote1516 { Text = text, Editor = editor, UpdatedUtc = DateTime.UtcNow };
        File.WriteAllText(_hourNotesPath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
    }

    Dictionary<string, HourNote1516> ReadHourNotes()
    {
        try
        {
            if (!File.Exists(_hourNotesPath)) return new(StringComparer.OrdinalIgnoreCase);
            return JsonSerializer.Deserialize<Dictionary<string, HourNote1516>>(File.ReadAllText(_hourNotesPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                   ?? new(StringComparer.OrdinalIgnoreCase);
        }
        catch { return new(StringComparer.OrdinalIgnoreCase); }
    }

    void AppendHistory(string editor, WebPlaylistEditRequest1516 req, string detail)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_historyPath)!);
            var row = new JsonObject
            {
                ["Utc"] = DateTime.UtcNow, ["Editor"] = editor, ["HourKey"] = HourKey(req.Station, req.Date, req.Hour),
                ["Action"] = req.Action, ["Detail"] = detail
            };
            File.AppendAllText(_historyPath, row.ToJsonString() + Environment.NewLine);
        }
        catch { }
    }


    void AppendAdministrativeHistory(string editor, string action, string detail)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_historyPath)!);
            var row = new JsonObject { ["Utc"] = DateTime.UtcNow, ["Editor"] = editor, ["HourKey"] = "ADMIN", ["Action"] = action, ["Detail"] = detail };
            File.AppendAllText(_historyPath, row.ToJsonString() + Environment.NewLine);
        }
        catch { }
    }

    static string HourKey(string station, DateTime date, int hour) => $"{station}|{date:yyyy-MM-dd}|{Math.Clamp(hour, 0, 23):00}";
    static bool ValidIndex(JsonArray a, int i) => i >= 0 && i < a.Count;
    static double Clamp(double? value, double min, double max) => Math.Clamp(value ?? 0, min, max);
    static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";

    static string S(JsonObject o, string name, string fallback = "")
    {
        try { return o[name]?.GetValue<string>() ?? fallback; } catch { return o[name]?.ToString() ?? fallback; }
    }
    static long L(JsonObject o, string name)
    {
        try { return o[name]?.GetValue<long>() ?? 0; } catch { return long.TryParse(o[name]?.ToString(), out var v) ? v : 0; }
    }
    static long? NullableLong(JsonNode? n)
    {
        if (n is null) return null;
        try { return n.GetValue<long>(); } catch { return long.TryParse(n.ToString(), out var v) ? v : null; }
    }
    static double D(JsonObject o, string name)
    {
        try { return o[name]?.GetValue<double>() ?? 0; } catch { return double.TryParse(o[name]?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0; }
    }
    static bool B(JsonObject o, string name, bool fallback)
    {
        try { return o[name]?.GetValue<bool>() ?? fallback; } catch { return bool.TryParse(o[name]?.ToString(), out var v) ? v : fallback; }
    }
    static DateTime? ParseDate(JsonNode? n)
    {
        if (n is null) return null;
        try { return n.GetValue<DateTime>(); } catch { return DateTime.TryParse(n.ToString(), out var d) ? d : null; }
    }

    sealed class HourNote1516
    {
        public string Text { get; set; } = "";
        public string Editor { get; set; } = "";
        public DateTime UpdatedUtc { get; set; }
    }
}

readonly record struct PlanningSnapshot1534(string Path, string Revision, DateTime CreatedUtc, Dictionary<string, string> TargetHourRevisions);
readonly record struct PlanningPublishResult1534(string RevisionBeforePublish, string RevisionAfterPublish, int PublishedHours, int SkippedConflictHours, List<string> ConflictHours);

sealed class WebPlaylistEditRequest1516
{
    public string Station { get; set; } = "";
    public DateTime Date { get; set; }
    public int Hour { get; set; }
    public string BaseRevision { get; set; } = "";
    public string Action { get; set; } = "";
    public int Index { get; set; } = -1;
    public int TargetIndex { get; set; } = -1;
    // 1.5.35 Mix Editor: B is saved independently, matching the desktop/Playout One model.
    public int IncomingIndex { get; set; } = -1;
    public long? SongId { get; set; }
    public string? DjNotes { get; set; }
    public string? PresenterText { get; set; }
    public string? HourNote { get; set; }
    public double? FadeInSeconds { get; set; }
    public double? FadeOutSeconds { get; set; }
    public double? OverlapSeconds { get; set; }
    public double? StartNextOffsetSeconds { get; set; }
    public double? GainDb { get; set; }
    public string? TransitionCurve { get; set; }
    public double? IncomingFadeInSeconds { get; set; }
    public double? IncomingOverlapSeconds { get; set; }
    public double? IncomingGainDb { get; set; }
    public string? IncomingTransitionCurve { get; set; }
    public bool? IncomingMuted { get; set; }
    public bool? IncomingSolo { get; set; }
    public double? SweeperBedOffsetSeconds { get; set; }
    public double? SweeperDuckDb { get; set; }
    // 1.5.35: alle sweepers tussen A en B kunnen afzonderlijk worden verschoven/geduckt.
    public List<WebSweeperMixEdit1535> Sweepers { get; set; } = new();
    public bool? Muted { get; set; }
    public bool? Solo { get; set; }
}

sealed class WebSweeperMixEdit1535
{
    public int Index { get; set; } = -1;
    public double OffsetSeconds { get; set; }
    public double DuckDb { get; set; } = -8;
}


sealed class WebTemplateSaveRequest1522
{
    public string Kind { get; set; } = "HourTemplate";
    public string BaseRevision { get; set; } = "";
    public JsonElement Template { get; set; }
}

sealed class WebPlaylistDeleteRangeRequest1522
{
    public string Station { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int StartHour { get; set; }
    public int EndHour { get; set; } = 23;
    public string BaseRevision { get; set; } = "";
}

sealed class WebRangeDeleteResult1522
{
    public bool Ok { get; set; }
    public bool HasConflict { get; set; }
    public string Revision { get; set; } = "";
    public string Message { get; set; } = "";
    public int RemovedHours { get; set; }
    public int RemovedItems { get; set; }
    public static WebRangeDeleteResult1522 Fail(string message) => new() { Ok = false, Message = message };
    public static WebRangeDeleteResult1522 Conflict(string revision, string message) => new() { Ok = false, HasConflict = true, Revision = revision, Message = message };
}

sealed class WebTrafficRefreshRequest1535
{
    public string Station { get; set; } = "";
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime EndDate { get; set; } = DateTime.Today;
}

sealed class WebTrafficRefreshResult1535
{
    public bool Ok { get; set; }
    public string Revision { get; set; } = "";
    public string Message { get; set; } = "";
    public string Station { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string ServerFolder { get; set; } = "";
    public int FilesRead { get; set; }
    public int ImportedSpots { get; set; }
    public int RemovedCachedSpots { get; set; }
    public int HoursTouched { get; set; }
    public int BlocksReplaced { get; set; }
    public int SpotsInserted { get; set; }
    public int MissingBlocks { get; set; }
    public List<string> Warnings { get; set; } = new();
    public static WebTrafficRefreshResult1535 Fail(string message) => new() { Ok = false, Message = message };
}

sealed class ForcePlayoutSyncRequest1522
{
    public string StationId { get; set; } = "*";
}

sealed class WebHourResult1516
{
    public string Station { get; set; } = "";
    public DateTime Date { get; set; }
    public int Hour { get; set; }
    public string Revision { get; set; } = "";
    public bool Exists { get; set; }
    public string TemplateName { get; set; } = "";
    public string MusicTemplateName { get; set; } = "";
    public string HourNote { get; set; } = "";
    public List<WebPlaylistItem1516> Items { get; set; } = new();
}

sealed class WebPlaylistItem1516
{
    public int Index { get; set; }
    public long? SongId { get; set; }
    public DateTime? Start { get; set; }
    public string Type { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string FileName { get; set; } = "";
    // Original/logical path in the central VMP. Kept separate from ServerFileName-based
    // resolution so native API mode can reproduce the former direct-VMP path behaviour.
    public string SourceFileName { get; set; } = "";
    public double DurationSeconds { get; set; }
    public bool Locked { get; set; }
    public string DjNotes { get; set; } = "";
    public string PresenterText { get; set; } = "";
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double OverlapSeconds { get; set; }
    public double StartNextOffsetSeconds { get; set; }
    public double GainDb { get; set; }
    public string Source { get; set; } = "";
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
}

sealed class WebEditResult1516
{
    public bool Ok { get; set; }
    public bool HasConflict { get; set; }
    public string Revision { get; set; } = "";
    public string Message { get; set; } = "";
    public static WebEditResult1516 Fail(string message) => new() { Ok = false, Message = message };
    public static WebEditResult1516 Conflict(string revision, string message) => new() { Ok = false, HasConflict = true, Revision = revision, Message = message };
}

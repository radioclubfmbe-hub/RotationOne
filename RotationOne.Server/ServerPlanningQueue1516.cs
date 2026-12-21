using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

class ServerPlanningJobRequest1516
{
    public string Kind { get; set; } = "Hour";
    public string Station { get; set; } = "";
    public List<string> Stations { get; set; } = new();
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime EndDate { get; set; } = DateTime.Today;
    public int StartHour { get; set; }
    public int EndHour { get; set; } = 23;
    // 1.5.35: 0 = projectstandaard; web kan per job expliciet 1..50 playlistvarianten kiezen.
    public int PlaylistVersions { get; set; }
    public bool ReplaceExisting { get; set; } = true;
    public string RequestedBy { get; set; } = "";
    public string ProjectPath { get; set; } = "";
}

sealed class ServerPlanningJob1516 : ServerPlanningJobRequest1516
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Status { get; set; } = "Queued";
    public int ProgressPercent { get; set; }
    public string Detail { get; set; } = "Wacht op serverplanner";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? StartedUtc { get; set; }
    public DateTime? FinishedUtc { get; set; }
    public string Error { get; set; } = "";
    public string ResultFile { get; set; } = "";
    public string SnapshotRevision { get; set; } = "";
    public DateTime? SnapshotUtc { get; set; }
    public string ProjectRevisionBeforePublish { get; set; } = "";
    public string PublishedRevision { get; set; } = "";
    public bool ProjectChangedDuringPlanning { get; set; }
    public int PublishedHours { get; set; }
    public int SkippedConflictHours { get; set; }
    public List<string> ConflictHours { get; set; } = new();
    public Dictionary<string, string> TargetHourRevisions { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // 1.5.41: resource-/hostfouten worden automatisch opnieuw geprobeerd. De laatste
    // concrete fout en fase blijven zichtbaar in desktop/web in plaats van alleen
    // "Serverplanning mislukt" te tonen.
    public int AttemptCount { get; set; }
    public int RetryCount { get; set; }
    public DateTime? NextRetryUtc { get; set; }
    public DateTime? LastFailureUtc { get; set; }
    public string LastFailureStage { get; set; } = "";
    public int LastAttemptProgressPercent { get; set; }
    public int CheckpointHoursSaved { get; set; }
    public int CheckpointHoursTotal { get; set; }
    public int CheckpointDaysCompleted { get; set; }
    public int CheckpointDaysTotal { get; set; }
    public int ResumedCheckpointHours { get; set; }
    public string LastCheckpoint { get; set; } = "";
    // 1.5.47: interne CPU-cap voor een geïsoleerde station-shard. Niet afkomstig uit de publieke request.
    public int PlannerCpuCoresOverride1547 { get; set; }
}

sealed class ServerPlanningWorkerResult1516
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int PlannedHours { get; set; }
    public int PlannedDays { get; set; }
    public int CheckpointHours { get; set; }
}

sealed class ServerPlanningProgress1516
{
    public int ProgressPercent { get; set; }
    public string Detail { get; set; } = "";
    public DateTime Utc { get; set; }
    public int CheckpointHoursSaved { get; set; }
    public int CheckpointHoursTotal { get; set; }
    public int CheckpointDaysCompleted { get; set; }
    public int CheckpointDaysTotal { get; set; }
    public int ResumedCheckpointHours { get; set; }
    public string LastCheckpoint { get; set; } = "";
}

sealed class ServerPlanningQueue1516 : IDisposable
{
    static readonly string ServerVersion1544 = ReadServerVersion1544();
    static string ReadServerVersion1544()
    {
        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
    }

    readonly ServerConfig _config;
    readonly WebPlaylistStore1516 _projectStore1534;
    readonly string _folder;
    readonly string _logsFolder1541;
    readonly string _workerExe;
    readonly ConcurrentDictionary<string, ServerPlanningJob1516> _jobs = new(StringComparer.OrdinalIgnoreCase);
    readonly ConcurrentQueue<string> _queue = new();
    readonly SemaphoreSlim _signal = new(0);
    readonly CancellationTokenSource _shutdown = new();
    readonly object _processSync = new();
    Process? _currentProcess; // 1.5.28: persistent warm planner host
    StreamWriter? _plannerHostInput1519;
    string _currentJobId = "";
    readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    readonly string _planningPriorityLock1541 = Path.Combine(Path.GetTempPath(), "RotationOne-Planning-Priority.lock");

    public bool IsBusy => _jobs.Values.Any(x => x.Status.Equals("Running", StringComparison.OrdinalIgnoreCase));
    // 1.5.41: queued jobs mogen meteen de planner krijgen, maar een job die minuten in
    // retry-backoff staat blokkeert Playout One niet onnodig. Vlak voor de retry wordt
    // de status opnieuw Queued en gaat de planning-priority lease weer aan.
    public bool PlanningPriorityActive1541 => _jobs.Values.Any(x =>
        x.Status.Equals("Running", StringComparison.OrdinalIgnoreCase) ||
        x.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase));
    public int QueuedCount1541 => _jobs.Values.Count(x => x.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase));
    public int RetryWaitCount1541 => _jobs.Values.Count(x => x.Status.Equals("RetryWait", StringComparison.OrdinalIgnoreCase));
    public string CurrentJobId => _currentJobId;
    public event Action<ServerPlanningJob1516>? JobCompleted;

    public ServerPlanningQueue1516(ServerConfig config, WebPlaylistStore1516 projectStore1534)
    {
        _config = config;
        _projectStore1534 = projectStore1534;
        _folder = Path.Combine(config.DataFolder, "PlanningJobs");
        _logsFolder1541 = Path.Combine(config.DataFolder, "Logs");
        Directory.CreateDirectory(_folder);
        Directory.CreateDirectory(_logsFolder1541);
        _workerExe = Path.Combine(AppContext.BaseDirectory, "ServerClient", "RotationOne.ServerClient.exe");
        RecoverJobs();
        _ = Task.Run(PumpAsync);
        _ = Task.Run(PlanningPriorityLeasePump1541Async);
        // 1.5.34: houd alleen het plannerproces warm. Projectdata wordt per job uit één vaste
        // server-snapshot geladen; de live centrale .vmp blijft vrij voor andere gebruikers.
        if (File.Exists(_workerExe))
            _ = Task.Run(() => { try { EnsurePlannerHost1519(); } catch { } });
    }

    public ServerPlanningJob1516 Enqueue(ServerPlanningJobRequest1516 request, string requestedBy)
    {
        var start = request.StartDate.Date;
        var end = request.EndDate.Date;
        if (end < start) (start, end) = (end, start);
        var kind = NormalizeKind(request.Kind);
        var job = new ServerPlanningJob1516
        {
            Kind = kind,
            Station = request.Station?.Trim() ?? "",
            Stations = (request.Stations ?? new()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            StartDate = start,
            EndDate = end,
            StartHour = Math.Clamp(request.StartHour, 0, 23),
            EndHour = Math.Clamp(request.EndHour, 0, 23),
            PlaylistVersions = request.PlaylistVersions <= 0 ? 0 : Math.Clamp(request.PlaylistVersions, 1, 50),
            ReplaceExisting = request.ReplaceExisting,
            RequestedBy = requestedBy,
            ProjectPath = _config.ProjectPath,
            Status = "Queued",
            ProgressPercent = 0,
            Detail = "Wacht op Rotation One serverplanner",
            CreatedUtc = DateTime.UtcNow
        };
        if (job.EndHour < job.StartHour) (job.StartHour, job.EndHour) = (job.EndHour, job.StartHour);
        _jobs[job.Id] = job;
        Persist(job);
        Log1541(job, "ENQUEUE", $"kind={job.Kind} station={job.Station} from={job.StartDate:yyyy-MM-dd} {job.StartHour:00}:00 to={job.EndDate:yyyy-MM-dd} {job.EndHour:00}:59 versions={job.PlaylistVersions}");
        TouchPlanningPriorityLock1541();
        _queue.Enqueue(job.Id);
        _signal.Release();
        return Clone(job);
    }

    public List<ServerPlanningJob1516> List(int max = 100)
        => _jobs.Values.OrderByDescending(x => x.CreatedUtc).Take(Math.Clamp(max, 1, 500)).Select(Clone).ToList();

    public ServerPlanningJob1516? Get(string id)
        => _jobs.TryGetValue(id ?? "", out var job) ? Clone(job) : null;

    public bool Cancel(string id)
    {
        if (!_jobs.TryGetValue(id ?? "", out var job)) return false;
        if (job.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase) ||
            job.Status.Equals("RetryWait", StringComparison.OrdinalIgnoreCase))
        {
            job.Status = "Cancelled";
            job.Detail = job.NextRetryUtc.HasValue ? "Automatische retry geannuleerd" : "Geannuleerd vóór start";
            job.NextRetryUtc = null;
            job.FinishedUtc = DateTime.UtcNow;
            Persist(job);
            return true;
        }
        if (job.Status.Equals("Running", StringComparison.OrdinalIgnoreCase) && string.Equals(_currentJobId, id, StringComparison.OrdinalIgnoreCase))
        {
            StopPlannerHost1519();
            job.Status = "Cancelled";
            job.Detail = "Serverplanning geannuleerd";
            job.FinishedUtc = DateTime.UtcNow;
            Persist(job);
            return true;
        }
        return false;
    }

    async Task PumpAsync()
    {
        while (!_shutdown.IsCancellationRequested)
        {
            try { await _signal.WaitAsync(_shutdown.Token); }
            catch (OperationCanceledException) { break; }
            while (_queue.TryDequeue(out var id))
            {
                if (!_jobs.TryGetValue(id, out var job)) continue;
                if (!job.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase)) continue;
                await RunJobAsync(job, _shutdown.Token);
            }
        }
    }

    async Task RunJobAsync(ServerPlanningJob1516 job, CancellationToken token)
    {
        var failureStage1541 = "preflight";
        if (!File.Exists(_workerExe))
        {
            FailPermanent1541(job, "RotationOne.ServerClient.exe ontbreekt. Bouw/kopieer de volledige Server-map van dezelfde Rotation One-release als de server.", failureStage1541);
            return;
        }
        if (!File.Exists(_config.ProjectPath))
        {
            FailPermanent1541(job, "Centraal .vmp-project ontbreekt: " + _config.ProjectPath, failureStage1541);
            return;
        }

        job.AttemptCount++;
        job.NextRetryUtc = null;
        job.FinishedUtc = null;
        job.LastAttemptProgressPercent = 0;

        var jobPath = PathFor(job.Id);
        var progressPath = jobPath + ".progress.json";
        var resultPath = jobPath + ".result.json";
        var snapshotPath = jobPath + ".snapshot.vmp";
        TryDelete(progressPath); TryDelete(resultPath); TryDelete(snapshotPath);

        failureStage1541 = "snapshot";
        // 1.5.43: planning is producer. Laat een eventueel groot web-JsonObject los vóór
        // snapshot/plannerstart zodat de worker en de API-cache niet tegelijk honderden MB
        // projectdata vasthouden.
        _projectStore1534.ReleasePlanningMemory1542(false);
        // 1.5.34: één consistente snapshot per job. De centrale server blijft ondertussen
        // bewerkbaar. De worker krijgt NOOIT het live .vmp-pad als schrijfdoel.
        PlanningSnapshot1534 snapshot;
        try
        {
            snapshot = _projectStore1534.CreatePlanningSnapshot1534(snapshotPath, job);
        }
        catch (Exception ex)
        {
            var root = ex.GetBaseException();
            var detail = root.Message;
            if (root is OutOfMemoryException || IsMemoryPressureFailure1542(detail))
            {
                _projectStore1534.ReleasePlanningMemory1542(true);
                Log1541(job, "MEMORY_RECOVERY", $"snapshot • {detail}");
            }
            RetryOrFail1541(job, detail, failureStage1541, IsRetryablePlanningFailure1541(detail, failureStage1541));
            TryDelete(snapshotPath);
            return;
        }
        job.ProjectPath = snapshot.Path;
        job.SnapshotRevision = snapshot.Revision;
        job.SnapshotUtc = snapshot.CreatedUtc;
        job.TargetHourRevisions = snapshot.TargetHourRevisions;
        job.Status = "Running";
        job.ProgressPercent = 1;
        job.Detail = $"Poging {job.AttemptCount} • snapshot {ShortRevision1534(job.SnapshotRevision)} vastgelegd • planner starten…";
        job.StartedUtc = DateTime.UtcNow;
        job.Error = "";
        job.ResultFile = resultPath;
        Persist(job);
        Log1541(job, "START", $"attempt={job.AttemptCount} snapshot={job.SnapshotRevision}");
        _currentJobId = job.Id;

        try
        {
            if (ShouldRunParallelStations1547(job))
            {
                failureStage1541 = "planner-parallel-stations";
                await RunParallelStations1547Async(job, jobPath, resultPath, token);
            }
            else
            {
                failureStage1541 = "planner-host";
                var host = EnsurePlannerHost1519();
            TryBoostPlannerHost1541(host);
            failureStage1541 = "planner-run";
            StreamWriter input;
            lock (_processSync)
            {
                input = _plannerHostInput1519 ?? throw new InvalidOperationException("De invoer van de warme serverplanner is niet beschikbaar.");
            }
            await input.WriteLineAsync(jobPath);
            await input.FlushAsync();

            DateTime lastProgressWrite = DateTime.MinValue;
            while (!File.Exists(resultPath))
            {
                token.ThrowIfCancellationRequested();
                if (job.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)) return;
                if (host.HasExited)
                    throw new InvalidOperationException($"De warme serverplanner is onverwacht gestopt (exitcode {host.ExitCode}). De volgende job start automatisch een nieuw plannergeheugen.");

                if (File.Exists(progressPath))
                {
                    try
                    {
                        var write = File.GetLastWriteTimeUtc(progressPath);
                        if (write != lastProgressWrite)
                        {
                            lastProgressWrite = write;
                            var progress = JsonSerializer.Deserialize<ServerPlanningProgress1516>(await File.ReadAllTextAsync(progressPath, token), _json);
                            if (progress is not null)
                            {
                                job.ProgressPercent = Math.Clamp(progress.ProgressPercent, 1, 99);
                                job.LastAttemptProgressPercent = job.ProgressPercent;
                                job.Detail = progress.Detail ?? job.Detail;
                                job.CheckpointHoursSaved = Math.Max(job.CheckpointHoursSaved, progress.CheckpointHoursSaved);
                                job.CheckpointHoursTotal = Math.Max(job.CheckpointHoursTotal, progress.CheckpointHoursTotal);
                                job.CheckpointDaysCompleted = Math.Max(job.CheckpointDaysCompleted, progress.CheckpointDaysCompleted);
                                job.CheckpointDaysTotal = Math.Max(job.CheckpointDaysTotal, progress.CheckpointDaysTotal);
                                job.ResumedCheckpointHours = Math.Max(job.ResumedCheckpointHours, progress.ResumedCheckpointHours);
                                if (!string.IsNullOrWhiteSpace(progress.LastCheckpoint)) job.LastCheckpoint = progress.LastCheckpoint;
                                Persist(job);
                            }
                        }
                    }
                    catch { }
                }
                await Task.Delay(250, token);
            }
            }

            ServerPlanningWorkerResult1516? workerResult = null;
            try { workerResult = JsonSerializer.Deserialize<ServerPlanningWorkerResult1516>(await File.ReadAllTextAsync(resultPath, token), _json); } catch { }
            if (workerResult?.Success == true)
            {
                job.ProgressPercent = 97;
                job.LastAttemptProgressPercent = 97;
                if (workerResult.CheckpointHours > 0)
                {
                    job.CheckpointHoursSaved = Math.Max(job.CheckpointHoursSaved, workerResult.CheckpointHours);
                    job.CheckpointHoursTotal = Math.Max(job.CheckpointHoursTotal, workerResult.CheckpointHours);
                    job.LastCheckpoint = "BEST checkpointset compleet";
                }
                failureStage1541 = "publish-finalize";
                job.Detail = "Berekende playlisturen veilig in het actuele serverproject mergen…";
                Persist(job);

                // 1.5.41: de laatste 3% hoeft bij een tijdelijke file/commit-fout niet
                // opnieuw een hele dag/week te berekenen. Publiceren krijgt eerst vier
                // korte lokale retries op dezelfde voltooide jobsnapshot.
                var published = await PublishWithRetry1541Async(job, token);
                job.ProjectRevisionBeforePublish = published.RevisionBeforePublish;
                job.PublishedRevision = published.RevisionAfterPublish;
                job.ProjectChangedDuringPlanning = !string.Equals(job.SnapshotRevision, published.RevisionBeforePublish, StringComparison.OrdinalIgnoreCase);
                job.PublishedHours = published.PublishedHours;
                job.SkippedConflictHours = published.SkippedConflictHours;
                job.ConflictHours = published.ConflictHours;
                job.Status = "Completed";
                job.ProgressPercent = 100;
                var baseMessage = string.IsNullOrWhiteSpace(workerResult.Message) ? "Serverplanning klaar" : workerResult.Message;
                var conflictText = job.SkippedConflictHours > 0 ? $" • {job.SkippedConflictHours} uur niet overschreven wegens gelijktijdige playlistbewerking" : "";
                job.Detail = job.ProjectChangedDuringPlanning
                    ? $"{baseMessage} • snapshot {ShortRevision1534(job.SnapshotRevision)} • project wijzigde intussen naar {ShortRevision1534(job.ProjectRevisionBeforePublish)} • {job.PublishedHours} playlisturen gemerged{conflictText}"
                    : $"{baseMessage} • snapshot {ShortRevision1534(job.SnapshotRevision)} • {job.PublishedHours} playlisturen gepubliceerd{conflictText}";
                job.FinishedUtc = DateTime.UtcNow;
                job.NextRetryUtc = null;
                job.Error = "";
                Persist(job);
                Log1541(job, "COMPLETED", $"publishedHours={job.PublishedHours} revision={job.PublishedRevision} conflicts={job.SkippedConflictHours}");
                try { JobCompleted?.Invoke(Clone(job)); } catch { }
            }
            else
            {
                var message = workerResult?.Message ?? "De warme serverplanner gaf geen geldig resultaat terug.";
                if (IsMemoryPressureFailure1542(message))
                {
                    // Een OOM/guard-page retry moet met een verse plannerhost beginnen;
                    // anders herhalen we dezelfde gefragmenteerde heap/stack-reservering.
                    StopPlannerHost1519();
                    _projectStore1534.ReleasePlanningMemory1542(true);
                    Log1541(job, "MEMORY_RECOVERY", $"planner-result • checkpoint={job.CheckpointHoursSaved}/{job.CheckpointHoursTotal} • {message}");
                }
                RetryOrFail1541(job, message, "planner-result", IsRetryablePlanningFailure1541(message, "planner-result"));
            }
        }
        catch (OperationCanceledException)
        {
            if (!job.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                job.Status = "Cancelled";
                job.Detail = "Server wordt afgesloten";
                job.FinishedUtc = DateTime.UtcNow;
                Persist(job);
            }
        }
        catch (Exception ex)
        {
            // Een gecrashte/hangende plannerhost moet schoon opnieuw starten. Een pure
            // publish-finalize fout zit in RotationOne.Server zelf en hoeft de warme host
            // niet onnodig weg te gooien.
            if (!failureStage1541.Equals("publish-finalize", StringComparison.OrdinalIgnoreCase)) StopPlannerHost1519();
            var root = ex.GetBaseException();
            if (root is OutOfMemoryException || IsMemoryPressureFailure1542(root.Message))
            {
                StopPlannerHost1519();
                _projectStore1534.ReleasePlanningMemory1542(true);
                Log1541(job, "MEMORY_RECOVERY", $"stage={failureStage1541} checkpoint={job.CheckpointHoursSaved}/{job.CheckpointHoursTotal} • {root.Message}");
            }
            if (!job.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                var detail = string.IsNullOrWhiteSpace(root.Message) ? ex.ToString() : root.Message;
                RetryOrFail1541(job, detail, failureStage1541, IsRetryablePlanningFailure1541(detail, failureStage1541));
            }
        }
        finally
        {
            _currentJobId = "";
            // De projectsnapshot kan honderden MB groot zijn en is na publish/fout niet meer
            // nodig. Jobmetadata + resultaat/progress blijven klein beschikbaar voor diagnose.
            TryDelete(snapshotPath);
        }
    }

    sealed record ParallelStationShard1547(string Station, string JobPath, ServerPlanningWorkerResult1516 Result);

    bool ShouldRunParallelStations1547(ServerPlanningJob1516 job)
    {
        if (!job.Kind.Equals("MultiStation", StringComparison.OrdinalIgnoreCase)) return false;
        var count = job.Stations.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        if (count < 2 || _config.ParallelPlanningStations < 2) return false;
        return ResolveParallelStationWorkers1547(job, count) > 1;
    }

    int ResolveParallelStationWorkers1547(ServerPlanningJob1516 job, int stationCount)
    {
        var desired = Math.Clamp(_config.ParallelPlanningStations, 1, Math.Min(4, Math.Max(1, stationCount)));
        desired = Math.Min(desired, Math.Max(1, Environment.ProcessorCount));
        if (desired <= 1) return 1;

        // 1.5.47: eerdere releases konden rond 97% onder geheugen-/stackdruk komen. Een
        // parallelle stationplanner mag die fout niet opnieuw introduceren. We schatten
        // daarom conservatief hoeveel volledige plannerprocessen naast elkaar passen.
        try
        {
            var snapshotBytes = new FileInfo(job.ProjectPath).Length;
            var snapshotMb = Math.Max(1d, snapshotBytes / 1024d / 1024d);
            var availableMb = Math.Max(1024d, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024d / 1024d);
            var safeBudgetMb = availableMb * 0.55d;
            var estimatedPerWorkerMb = Math.Max(900d, snapshotMb * 4.5d);
            var byMemory = Math.Max(1, (int)Math.Floor(safeBudgetMb / estimatedPerWorkerMb));
            desired = Math.Min(desired, byMemory);
        }
        catch { }
        return Math.Max(1, desired);
    }

    async Task RunParallelStations1547Async(ServerPlanningJob1516 job, string parentJobPath, string parentResultPath, CancellationToken token)
    {
        var stations = job.Stations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (stations.Count < 2) throw new InvalidOperationException("Parallelle stationplanning vereist minstens twee stations.");

        var parallelism = ResolveParallelStationWorkers1547(job, stations.Count);
        if (parallelism < 2) throw new InvalidOperationException("Parallelle stationplanning werd gestart zonder voldoende veilige worker-capaciteit.");
        var cpuPerWorker = Math.Max(1, Environment.ProcessorCount / parallelism);
        var dayCount = Math.Max(1, (job.EndDate.Date - job.StartDate.Date).Days + 1);
        var expectedHours = checked(stations.Count * dayCount * 24);
        var progress = new ConcurrentDictionary<string, ServerPlanningProgress1516>(StringComparer.OrdinalIgnoreCase);
        using var gate = new SemaphoreSlim(parallelism, parallelism);
        var shardTasks = new List<Task<ParallelStationShard1547>>();

        Log1541(job, "PARALLEL_START", $"stations={stations.Count} workers={parallelism} cpuPerWorker={cpuPerWorker} expectedHours={expectedHours}");
        job.Detail = $"Parallelle stationplanning starten • {stations.Count} zenders • {parallelism} geïsoleerde workers • ±{cpuPerWorker} CPU-core(s) per worker";
        job.ProgressPercent = 3;
        Persist(job);

        for (var i = 0; i < stations.Count; i++)
        {
            var station = stations[i];
            var shardIndex = i + 1;
            shardTasks.Add(RunParallelStationShard1547Async(job, parentJobPath, station, shardIndex, cpuPerWorker, gate, progress, token));
        }

        var all = Task.WhenAll(shardTasks);
        try
        {
        while (!all.IsCompleted)
        {
            token.ThrowIfCancellationRequested();
            if (job.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                throw new OperationCanceledException("Parallelle stationplanning geannuleerd.");

            var completedStations = progress.Values.Count(x => x.ProgressPercent >= 100);
            var runningStations = progress.Values.Count(x => x.ProgressPercent > 0 && x.ProgressPercent < 100);
            var aggregateRaw = stations.Sum(st => progress.TryGetValue(st, out var p) ? Math.Clamp(p.ProgressPercent, 0, 100) : 0) / (double)stations.Count;
            var aggregate = 5 + (int)Math.Round(88d * aggregateRaw / 100d);
            var saved = progress.Values.Sum(x => Math.Max(0, x.CheckpointHoursSaved));
            var resumed = progress.Values.Sum(x => Math.Max(0, x.ResumedCheckpointHours));
            var activeDetail = progress
                .Where(x => x.Value.ProgressPercent > 0 && x.Value.ProgressPercent < 100)
                .OrderByDescending(x => x.Value.ProgressPercent)
                .Take(2)
                .Select(x => $"{x.Key} {x.Value.ProgressPercent}%")
                .ToList();

            job.ProgressPercent = Math.Clamp(aggregate, 5, 93);
            job.LastAttemptProgressPercent = job.ProgressPercent;
            job.CheckpointHoursSaved = Math.Max(job.CheckpointHoursSaved, saved);
            job.CheckpointHoursTotal = Math.Max(job.CheckpointHoursTotal, expectedHours);
            job.ResumedCheckpointHours = Math.Max(job.ResumedCheckpointHours, resumed);
            job.CheckpointDaysCompleted = completedStations * dayCount;
            job.CheckpointDaysTotal = stations.Count * dayCount;
            job.LastCheckpoint = activeDetail.Count > 0 ? string.Join(" • ", activeDetail) : $"{completedStations}/{stations.Count} stations klaar";
            job.Detail = $"Parallel weekplan • {completedStations}/{stations.Count} zenders klaar • {runningStations}/{parallelism} workers actief" +
                         (activeDetail.Count > 0 ? " • " + string.Join(" • ", activeDetail) : "");
            Persist(job);
            await Task.Delay(500, token);
        }
        }
        catch (OperationCanceledException)
        {
            // Laat iedere shard zijn eigen proces afsluiten voordat de gedeelde snapshot
            // door RunJobAsync wordt verwijderd. Zo kan annuleren nooit een half gelezen
            // .vmp of achtergebleven plannerproces veroorzaken.
            try { await all; } catch { }
            throw;
        }

        var shards = await all;
        foreach (var shard in shards)
            if (!shard.Result.Success)
                throw new InvalidOperationException($"Station {shard.Station} mislukte: {shard.Result.Message}");

        MergeParallelStationCheckpoints1547(parentJobPath, shards);
        var mergedHours = CountBestCheckpointHours1547(parentJobPath);
        if (mergedHours < expectedHours)
            throw new InvalidDataException($"Parallelle BEST-checkpointset is onvolledig: {mergedHours}/{expectedHours} uren beschikbaar.");

        var result = new ServerPlanningWorkerResult1516
        {
            Success = true,
            PlannedHours = expectedHours,
            PlannedDays = stations.Count * dayCount,
            CheckpointHours = mergedHours,
            Message = $"Parallelle serverplanning klaar • {stations.Count} zenders • {parallelism} workers • {mergedHours} uurcheckpoints compleet."
        };
        await File.WriteAllTextAsync(parentResultPath, JsonSerializer.Serialize(result, _json), token);
        job.ProgressPercent = 95;
        job.CheckpointHoursSaved = mergedHours;
        job.CheckpointHoursTotal = expectedHours;
        job.CheckpointDaysCompleted = stations.Count * dayCount;
        job.CheckpointDaysTotal = stations.Count * dayCount;
        job.LastCheckpoint = "Parallelle BEST checkpointset compleet";
        job.Detail = $"Alle {stations.Count} zenders parallel berekend • {mergedHours} playlisturen veilig samengevoegd";
        Persist(job);
        Log1541(job, "PARALLEL_DONE", $"stations={stations.Count} workers={parallelism} checkpointHours={mergedHours}");

        foreach (var shard in shards) CleanupParallelShard1547(shard.JobPath);
    }

    async Task<ParallelStationShard1547> RunParallelStationShard1547Async(
        ServerPlanningJob1516 parent,
        string parentJobPath,
        string station,
        int shardIndex,
        int cpuPerWorker,
        SemaphoreSlim gate,
        ConcurrentDictionary<string, ServerPlanningProgress1516> progress,
        CancellationToken token)
    {
        await gate.WaitAsync(token);
        Process? process = null;
        try
        {
            var shardPath = parentJobPath + $".station-{shardIndex:00}.shard.json";
            var resultPath = shardPath + ".result.json";
            var progressPath = shardPath + ".progress.json";
            TryDelete(resultPath);
            TryDelete(progressPath);
            // 1.5.47: verwijder de shard-checkpoints NIET bij een retry. De worker valideert
            // zelf snapshotRevision + JobId + variants in PrepareCheckpointRoot1542. Daardoor
            // kan een weekjob na een tijdelijke crash verder vanaf reeds veilige uren in plaats
            // van die stationweek opnieuw vanaf nul te berekenen.

            var child = new ServerPlanningJob1516
            {
                Id = parent.Id + $"-S{shardIndex:00}",
                Kind = "Period",
                Station = station,
                Stations = new(),
                StartDate = parent.StartDate,
                EndDate = parent.EndDate,
                StartHour = 0,
                EndHour = 23,
                PlaylistVersions = parent.PlaylistVersions,
                ReplaceExisting = parent.ReplaceExisting,
                RequestedBy = parent.RequestedBy,
                ProjectPath = parent.ProjectPath,
                SnapshotRevision = parent.SnapshotRevision,
                SnapshotUtc = parent.SnapshotUtc,
                TargetHourRevisions = new Dictionary<string, string>(parent.TargetHourRevisions, StringComparer.OrdinalIgnoreCase),
                Status = "Running",
                CreatedUtc = DateTime.UtcNow,
                StartedUtc = DateTime.UtcNow,
                PlannerCpuCoresOverride1547 = cpuPerWorker
            };
            await File.WriteAllTextAsync(shardPath, JsonSerializer.Serialize(child, _json), token);
            progress[station] = new ServerPlanningProgress1516 { ProgressPercent = 1, Detail = "Worker starten" };

            var psi = new ProcessStartInfo
            {
                FileName = _workerExe,
                WorkingDirectory = Path.GetDirectoryName(_workerExe) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            psi.ArgumentList.Add("--planning-worker");
            psi.ArgumentList.Add(shardPath);
            process = Process.Start(psi) ?? throw new InvalidOperationException($"Plannerworker voor {station} kon niet worden gestart.");
            TryBoostPlannerHost1541(process);

            DateTime lastProgressWrite = DateTime.MinValue;
            while (!File.Exists(resultPath))
            {
                token.ThrowIfCancellationRequested();
                if (parent.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
                    throw new OperationCanceledException($"Stationworker {station} geannuleerd.");
                }
                if (process.HasExited)
                    throw new InvalidOperationException($"Plannerworker voor {station} stopte onverwacht (exitcode {process.ExitCode}).");

                if (File.Exists(progressPath))
                {
                    try
                    {
                        var write = File.GetLastWriteTimeUtc(progressPath);
                        if (write != lastProgressWrite)
                        {
                            lastProgressWrite = write;
                            var p = JsonSerializer.Deserialize<ServerPlanningProgress1516>(await File.ReadAllTextAsync(progressPath, token), _json);
                            if (p is not null) progress[station] = p;
                        }
                    }
                    catch { }
                }
                await Task.Delay(250, token);
            }

            try { if (!process.HasExited) await process.WaitForExitAsync(token); } catch { }
            ServerPlanningWorkerResult1516? result = null;
            try { result = JsonSerializer.Deserialize<ServerPlanningWorkerResult1516>(await File.ReadAllTextAsync(resultPath, token), _json); } catch { }
            result ??= new ServerPlanningWorkerResult1516 { Success = false, Message = $"Worker voor {station} gaf geen geldig resultaat terug." };
            progress[station] = new ServerPlanningProgress1516
            {
                ProgressPercent = result.Success ? 100 : 99,
                Detail = result.Message,
                CheckpointHoursSaved = result.CheckpointHours,
                CheckpointHoursTotal = Math.Max(1, ((parent.EndDate.Date - parent.StartDate.Date).Days + 1) * 24),
                CheckpointDaysCompleted = result.Success ? Math.Max(1, (parent.EndDate.Date - parent.StartDate.Date).Days + 1) : 0,
                CheckpointDaysTotal = Math.Max(1, (parent.EndDate.Date - parent.StartDate.Date).Days + 1),
                LastCheckpoint = result.Success ? $"{station} BEST compleet" : $"{station} mislukt"
            };
            if (!result.Success) throw new InvalidOperationException($"{station}: {result.Message}");
            return new ParallelStationShard1547(station, shardPath, result);
        }
        finally
        {
            try { if (process is { HasExited: false }) process.Kill(entireProcessTree: true); } catch { }
            try { process?.Dispose(); } catch { }
            gate.Release();
        }
    }

    void MergeParallelStationCheckpoints1547(string parentJobPath, IReadOnlyList<ParallelStationShard1547> shards)
    {
        var parentRoot = parentJobPath + ".checkpoints";
        TryDeleteDirectory1547(parentRoot);
        var parentBest = Path.Combine(parentRoot, "best");
        Directory.CreateDirectory(parentBest);
        foreach (var shard in shards)
        {
            var sourceBest = Path.Combine(shard.JobPath + ".checkpoints", "best");
            if (!Directory.Exists(sourceBest))
                throw new InvalidDataException($"BEST-checkpointmap ontbreekt voor station {shard.Station}.");
            CopyDirectory1547(sourceBest, parentBest);
        }
    }

    static int CountBestCheckpointHours1547(string parentJobPath)
    {
        try
        {
            var best = Path.Combine(parentJobPath + ".checkpoints", "best");
            return Directory.Exists(best) ? Directory.EnumerateFiles(best, "*.hour.json", SearchOption.AllDirectories).Count() : 0;
        }
        catch { return 0; }
    }

    static void CopyDirectory1547(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, dir)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }

    static void CleanupParallelShard1547(string shardPath)
    {
        TryDelete(shardPath);
        TryDelete(shardPath + ".result.json");
        TryDelete(shardPath + ".progress.json");
        TryDelete(shardPath + ".checkpoint.log");
        TryDeleteDirectory1547(shardPath + ".checkpoints");
    }

    static void TryDeleteDirectory1547(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { }
    }

    Process EnsurePlannerHost1519()
    {
        lock (_processSync)
        {
            if (_currentProcess is { HasExited: false } && _plannerHostInput1519 is not null)
                return _currentProcess;

            try { _plannerHostInput1519?.Dispose(); } catch { }
            _plannerHostInput1519 = null;
            try { _currentProcess?.Dispose(); } catch { }
            _currentProcess = null;

            var psi = new ProcessStartInfo
            {
                FileName = _workerExe,
                Arguments = "--planning-host",
                WorkingDirectory = Path.GetDirectoryName(_workerExe) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            var process = Process.Start(psi) ?? throw new InvalidOperationException("Warme Rotation One serverplanner kon niet worden gestart.");
            TryBoostPlannerHost1541(process);
            _currentProcess = process;
            _plannerHostInput1519 = process.StandardInput;
            return process;
        }
    }

    void StopPlannerHost1519()
    {
        lock (_processSync)
        {
            try
            {
                if (_currentProcess is { HasExited: false })
                {
                    try { _plannerHostInput1519?.WriteLine("__EXIT__"); _plannerHostInput1519?.Flush(); } catch { }
                    if (!_currentProcess.WaitForExit(500)) _currentProcess.Kill(entireProcessTree: true);
                }
            }
            catch { }
            try { _plannerHostInput1519?.Dispose(); } catch { }
            try { _currentProcess?.Dispose(); } catch { }
            _plannerHostInput1519 = null;
            _currentProcess = null;
        }
    }

    void RecoverJobs()
    {
        foreach (var file in Directory.EnumerateFiles(_folder, "*.job.json", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var job = JsonSerializer.Deserialize<ServerPlanningJob1516>(File.ReadAllText(file), _json);
                if (job is null || string.IsNullOrWhiteSpace(job.Id)) continue;
                if (job.Status.Equals("Running", StringComparison.OrdinalIgnoreCase))
                {
                    job.Status = "Queued";
                    job.ProgressPercent = 0;
                    job.Detail = "Server herstart: onderbroken planning opnieuw in wachtrij";
                    job.StartedUtc = null;
                    job.FinishedUtc = null;
                    job.NextRetryUtc = null;
                }
                _jobs[job.Id] = job;
                if (job.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase)) _queue.Enqueue(job.Id);
                else if (job.Status.Equals("RetryWait", StringComparison.OrdinalIgnoreCase)) ScheduleRecoveredRetry1541(job);
            }
            catch { }
        }
        if (!_queue.IsEmpty) _signal.Release();
    }

    async Task<PlanningPublishResult1534> PublishWithRetry1541Async(ServerPlanningJob1516 job, CancellationToken token)
    {
        Exception? last = null;
        var delays = new[] { 0, 2, 5, 10 };
        for (var attempt = 0; attempt < delays.Length; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (delays[attempt] > 0) await Task.Delay(TimeSpan.FromSeconds(delays[attempt]), token);
            try
            {
                job.ProgressPercent = attempt == 0 ? 97 : Math.Min(99, 97 + attempt);
                job.Detail = attempt == 0
                    ? "Berekende playlisturen veilig in het actuele serverproject mergen…"
                    : $"Publish/finalize opnieuw proberen • lokale poging {attempt + 1}/{delays.Length}…";
                Persist(job);
                return _projectStore1534.PublishPlanningResult1534(job.ProjectPath, job, job.RequestedBy);
            }
            catch (Exception ex)
            {
                last = ex;
                var root = ex.GetBaseException();
                if (root is OutOfMemoryException || IsMemoryPressureFailure1542(root.Message))
                {
                    _projectStore1534.ReleasePlanningMemory1542(true);
                    Log1541(job, "MEMORY_RECOVERY", $"publish-finalize localAttempt={attempt + 1}/{delays.Length} • {root.Message}");
                }
                job.Error = root.Message;
                job.LastFailureUtc = DateTime.UtcNow;
                job.LastFailureStage = "publish-finalize";
                Persist(job);
            }
        }
        throw new IOException("Publish/finalize bleef mislukken na lokale retries: " + (last?.GetBaseException().Message ?? "onbekende fout"), last);
    }

    void RetryOrFail1541(ServerPlanningJob1516 job, string error, string stage, bool retryable)
    {
        job.Error = error ?? "Onbekende fout";
        job.LastFailureStage = stage ?? "unknown";
        job.LastFailureUtc = DateTime.UtcNow;
        job.LastAttemptProgressPercent = job.ProgressPercent;

        var unlimited = _config.PlanningMaxAutomaticRetries <= 0;
        var canRetry = _config.PlanningAutoRetryEnabled && retryable && (unlimited || job.RetryCount < _config.PlanningMaxAutomaticRetries);
        if (!canRetry)
        {
            FailPermanent1541(job, job.Error, job.LastFailureStage);
            return;
        }

        job.RetryCount++;
        var exponent = Math.Min(8, Math.Max(0, job.RetryCount - 1));
        var seconds = Math.Min(_config.PlanningRetryMaxSeconds,
            _config.PlanningRetryInitialSeconds * (int)Math.Pow(2, exponent));
        seconds = Math.Max(5, seconds);
        job.NextRetryUtc = DateTime.UtcNow.AddSeconds(seconds);
        job.Status = "RetryWait";
        job.ProgressPercent = Math.Min(99, Math.Max(1, job.ProgressPercent));
        job.Detail = $"Poging {job.AttemptCount} stopte bij {job.LastFailureStage}: {ShortError1541(job.Error)} • automatisch opnieuw over {seconds}s (retry {job.RetryCount}{(unlimited ? "" : "/" + _config.PlanningMaxAutomaticRetries)})";
        job.FinishedUtc = null;
        Persist(job);
        Log1541(job, "RETRY_WAIT", $"stage={job.LastFailureStage} retry={job.RetryCount} next={job.NextRetryUtc:O} error={job.Error}");
        ScheduleRetry1541(job.Id, job.NextRetryUtc.Value);
    }

    void FailPermanent1541(ServerPlanningJob1516 job, string error, string stage)
    {
        job.Status = "Failed";
        job.Error = error ?? "Onbekende fout";
        job.LastFailureStage = stage ?? "unknown";
        job.LastFailureUtc = DateTime.UtcNow;
        job.NextRetryUtc = null;
        job.Detail = $"Serverplanning mislukt bij {job.LastFailureStage}: {ShortError1541(job.Error)}";
        job.FinishedUtc = DateTime.UtcNow;
        job.ProgressPercent = Math.Min(99, Math.Max(1, job.ProgressPercent));
        Persist(job);
        Log1541(job, "FAILED", $"stage={job.LastFailureStage} error={job.Error}");
    }

    static bool IsMemoryPressureFailure1542(string? error)
    {
        var e = (error ?? "").ToLowerInvariant();
        return e.Contains("outofmemory") || e.Contains("out of memory") || e.Contains("not enough memory")
            || e.Contains("insufficient memory") || e.Contains("guard page") || e.Contains("stack cannot be created")
            || e.Contains("thread pool starvation") || e.Contains("threadpool starvation");
    }

    bool IsRetryablePlanningFailure1541(string? error, string? stage)
    {
        if (!_config.PlanningAutoRetryEnabled) return false;
        var st = (stage ?? "").Trim();
        if (st.Equals("planner-host", StringComparison.OrdinalIgnoreCase) ||
            st.Equals("publish-finalize", StringComparison.OrdinalIgnoreCase) ||
            st.Equals("snapshot", StringComparison.OrdinalIgnoreCase)) return true;

        var e = (error ?? "").ToLowerInvariant();
        if (e.Length == 0) return true;
        var transient = new[]
        {
            "guard page", "stack", "out of memory", "not enough memory", "insufficient memory",
            "quota", "thread pool", "threadpool", "starvation", "timeout", "timed out",
            "sharing violation", "being used by another process", "locked", "temporar",
            "i/o", "ioexception", "unexpectedly exited", "onverwacht gestopt", "plannergeheugen",
            "process", "pipe", "broken", "afgebroken"
        };
        if (transient.Any(e.Contains)) return true;

        // Fouten die vrijwel zeker door ontbrekende/ongeldige configuratie komen blijven
        // zichtbaar als Failed zodat we niet eindeloos een kapotte template herhalen.
        var permanent = new[]
        {
            "project ontbreekt", "template ontbreekt", "onbekende station", "ongeldige template",
            "geen uurtemplate", "geen muziekblok", "not found"
        };
        if (permanent.Any(e.Contains)) return false;

        // Onverwachte plannerexceptions krijgen standaard een retry; bij een blijvende bug
        // kan PlanningMaxAutomaticRetries in serverconfig.json een limiet zetten.
        return true;
    }

    void ScheduleRetry1541(string jobId, DateTime retryUtc)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var wait = retryUtc - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, _shutdown.Token);
                if (_shutdown.IsCancellationRequested) return;
                if (!_jobs.TryGetValue(jobId, out var job)) return;
                if (!job.Status.Equals("RetryWait", StringComparison.OrdinalIgnoreCase)) return;
                job.Status = "Queued";
                job.ProgressPercent = 0;
                job.Detail = $"Automatische retry {job.RetryCount} klaar om te starten • planning krijgt voorrang";
                job.NextRetryUtc = null;
                Persist(job);
                TouchPlanningPriorityLock1541();
                _queue.Enqueue(job.Id);
                _signal.Release();
            }
            catch (OperationCanceledException) { }
            catch { }
        });
    }

    void ScheduleRecoveredRetry1541(ServerPlanningJob1516 job)
    {
        var retryUtc = job.NextRetryUtc ?? DateTime.UtcNow;
        ScheduleRetry1541(job.Id, retryUtc < DateTime.UtcNow ? DateTime.UtcNow : retryUtc);
    }

    async Task PlanningPriorityLeasePump1541Async()
    {
        while (!_shutdown.IsCancellationRequested)
        {
            try
            {
                if (PlanningPriorityActive1541) TouchPlanningPriorityLock1541();
                else RemoveOwnPlanningPriorityLock1541();
                await Task.Delay(TimeSpan.FromSeconds(5), _shutdown.Token);
            }
            catch (OperationCanceledException) { break; }
            catch { try { await Task.Delay(1000, _shutdown.Token); } catch { break; } }
        }
        RemoveOwnPlanningPriorityLock1541();
    }

    void TouchPlanningPriorityLock1541()
    {
        try
        {
            var text = $"rotation-one-server-native|{ServerVersion1544}|pid={Environment.ProcessId}|utc={DateTime.UtcNow:O}|job={_currentJobId}";
            File.WriteAllText(_planningPriorityLock1541, text);
        }
        catch { }
    }

    void RemoveOwnPlanningPriorityLock1541()
    {
        try
        {
            if (!File.Exists(_planningPriorityLock1541)) return;
            var text = File.ReadAllText(_planningPriorityLock1541);
            if (text.StartsWith("rotation-one-server-native|", StringComparison.OrdinalIgnoreCase)) File.Delete(_planningPriorityLock1541);
        }
        catch { }
    }

    static void TryBoostPlannerHost1541(Process process)
    {
        try
        {
            if (!process.HasExited) process.PriorityClass = ProcessPriorityClass.AboveNormal;
        }
        catch { }
    }

    static string ShortError1541(string? value)
    {
        var text = (value ?? "Onbekende fout").Replace('\r', ' ').Replace('\n', ' ').Trim();
        return text.Length <= 220 ? text : text[..220] + "…";
    }

    void Log1541(ServerPlanningJob1516 job, string eventName, string message)
    {
        try
        {
            var path = Path.Combine(_logsFolder1541, $"planner-{DateTime.Now:yyyyMMdd}.log");
            var line = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz}] {eventName} job={job.Id} status={job.Status} progress={job.ProgressPercent} {message.Replace('\r', ' ').Replace('\n', ' ')}{Environment.NewLine}";
            File.AppendAllText(path, line);
        }
        catch { }
    }

    void Persist(ServerPlanningJob1516 job)
    {
        try
        {
            var path = PathFor(job.Id);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(job, _json));
            File.Move(temp, path, true);
        }
        catch { }
    }

    string PathFor(string id) => Path.Combine(_folder, id + ".job.json");
    static string NormalizeKind(string? kind)
    {
        var k = (kind ?? "Hour").Trim();
        return k.Equals("Day", StringComparison.OrdinalIgnoreCase) ? "Day"
            : k.Equals("Range", StringComparison.OrdinalIgnoreCase) ? "Range"
            : k.Equals("Period", StringComparison.OrdinalIgnoreCase) ? "Period"
            : k.Equals("MultiStation", StringComparison.OrdinalIgnoreCase) ? "MultiStation"
            : "Hour";
    }
    static ServerPlanningJob1516 Clone(ServerPlanningJob1516 x)
        => JsonSerializer.Deserialize<ServerPlanningJob1516>(JsonSerializer.Serialize(x)) ?? new ServerPlanningJob1516();
    static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    static string ShortRevision1534(string? revision)
    {
        var value = (revision ?? "").Trim();
        return value.Length <= 12 ? value : value[..12];
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        RemoveOwnPlanningPriorityLock1541();
        StopPlannerHost1519();
        _signal.Dispose();
        _shutdown.Dispose();
    }
}

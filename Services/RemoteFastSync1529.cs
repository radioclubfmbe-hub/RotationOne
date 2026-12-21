using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Rotation One 1.5.29 – remote fast sync.
///
/// Twee onafhankelijke background lanes:
/// 1) FAST PLAYLIST LANE: alleen PlannedPlaylists, zeer klein na gzip en bedoeld voor
///    onmiddellijke Rotation One -> Playout One updates.
/// 2) PROJECT LANE: volledige .vmp gzip als duurzame centrale project-save.
///
/// Geen van beide netwerkuploads blokkeert de WPF UI-thread.
/// </summary>
public static class RemoteFastSync1529
{
    static readonly object Gate = new();
    static readonly SemaphoreSlim ProjectSignal = new(0, int.MaxValue);
    static readonly SemaphoreSlim PlaylistSignal = new(0, int.MaxValue);
    static readonly CancellationTokenSource Lifetime = new();

    static Task? _projectWorker;
    static Task? _playlistWorker;

    static string _pendingProjectPath = "";
    static long _requestedGeneration;
    static long _syncedGeneration;

    static object? _pendingPlannedPlaylists;
    static DateTime _pendingPlaylistSavedUtc;
    static long _playlistRequestedGeneration;
    static long _playlistSyncedGeneration;
    static bool _fastPlaylistSupported = true;

    static string _state = "Idle";
    static string _detail = "Gesynchroniseerd";
    static DateTimeOffset? _lastSuccessUtc;
    static Exception? _lastError;

    public static event Action<RemoteFastSyncStatus1529>? StatusChanged;

    public static RemoteFastSyncStatus1529 Status
    {
        get { lock (Gate) return SnapshotLocked(); }
    }

    public static bool HasPending
    {
        get
        {
            lock (Gate)
                return _requestedGeneration > _syncedGeneration
                       || (_fastPlaylistSupported && _playlistRequestedGeneration > _playlistSyncedGeneration);
        }
    }

    /// <summary>
    /// Queue the complete planned-playlist snapshot. plannedPlaylists is intentionally object:
    /// the concrete StationPlanningSave type lives inside MainWindow, but System.Text.Json can
    /// serialize its runtime type safely on this background worker.
    /// </summary>
    public static void QueuePlaylistSnapshot(DateTime savedUtc, object plannedPlaylists)
    {
        if (plannedPlaylists is null || !_fastPlaylistSupported) return;
        lock (Gate)
        {
            _pendingPlaylistSavedUtc = savedUtc;
            _pendingPlannedPlaylists = plannedPlaylists;
            _playlistRequestedGeneration++;
            _state = "PlaylistQueued";
            _detail = "Playlistwijzigingen worden direct naar de server gestuurd…";
            _lastError = null;
            EnsurePlaylistWorkerLocked();
            PublishLocked();
        }
        try { PlaylistSignal.Release(); } catch (SemaphoreFullException) { }
    }

    public static void QueueProject(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath) || !File.Exists(projectPath)) return;
        lock (Gate)
        {
            _pendingProjectPath = projectPath;
            _requestedGeneration++;
            _state = "Queued";
            _detail = "Volledige projectsave wacht op achtergrondsync";
            _lastError = null;
            EnsureProjectWorkerLocked();
            PublishLocked();
        }
        try { ProjectSignal.Release(); } catch (SemaphoreFullException) { }
    }

    public static async Task FlushAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (!HasPending) return;
        lock (Gate)
        {
            EnsureProjectWorkerLocked();
            EnsurePlaylistWorkerLocked();
        }
        try { ProjectSignal.Release(); } catch (SemaphoreFullException) { }
        try { PlaylistSignal.Release(); } catch (SemaphoreFullException) { }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        while (true)
        {
            timeoutCts.Token.ThrowIfCancellationRequested();
            RemoteFastSyncStatus1529 status;
            bool pending;
            lock (Gate)
            {
                status = SnapshotLocked();
                pending = _requestedGeneration > _syncedGeneration
                          || (_fastPlaylistSupported && _playlistRequestedGeneration > _playlistSyncedGeneration);
            }
            if (!pending) return;
            if (status.State == "Conflict") throw new InvalidOperationException(status.Detail);
            await Task.Delay(125, timeoutCts.Token).ConfigureAwait(false);
        }
    }

    static void EnsureProjectWorkerLocked()
    {
        if (_projectWorker is { IsCompleted: false }) return;
        _projectWorker = Task.Run(() => ProjectWorkerLoopAsync(Lifetime.Token));
    }

    static void EnsurePlaylistWorkerLocked()
    {
        if (!_fastPlaylistSupported || _pendingPlannedPlaylists is null) return;
        if (_playlistWorker is { IsCompleted: false }) return;
        _playlistWorker = Task.Run(() => PlaylistWorkerLoopAsync(Lifetime.Token));
    }

    static async Task PlaylistWorkerLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try { await PlaylistSignal.WaitAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }

            // Heel korte debounce: slepen/mixmarkers veroorzaken vaak enkele saves na elkaar.
            try { await Task.Delay(250, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            while (PlaylistSignal.Wait(0)) { }

            while (!cancellationToken.IsCancellationRequested)
            {
                object? plannedPlaylists;
                DateTime savedUtc;
                long generation;
                lock (Gate)
                {
                    if (!_fastPlaylistSupported || _playlistRequestedGeneration <= _playlistSyncedGeneration) break;
                    plannedPlaylists = _pendingPlannedPlaylists;
                    savedUtc = _pendingPlaylistSavedUtc;
                    generation = _playlistRequestedGeneration;
                    _state = "PlaylistUploading";
                    _detail = "Nieuwe/gewijzigde playlists live synchroniseren…";
                    PublishLocked();
                }
                if (plannedPlaylists is null) break;

                var folder = Path.Combine(RemoteClientService1505.CacheFolder, "FastSync");
                Directory.CreateDirectory(folder);
                var gzipPath = Path.Combine(folder, $"playlists-{generation}.json.gz");
                TryDelete(gzipPath);
                try
                {
                    await Task.Run(() => CreatePlaylistGzip(gzipPath, savedUtc, plannedPlaylists), cancellationToken).ConfigureAwait(false);
                    lock (Gate)
                    {
                        if (_playlistRequestedGeneration > generation)
                        {
                            TryDelete(gzipPath);
                            continue; // latest snapshot wins
                        }
                    }

                    var supported = await RemoteClientService1505.UploadPlaylistSnapshotGzip1529Async(gzipPath, savedUtc, cancellationToken).ConfigureAwait(false);
                    TryDelete(gzipPath);
                    lock (Gate)
                    {
                        if (!supported)
                        {
                            _fastPlaylistSupported = false; // oudere server: project lane blijft werken
                            _playlistSyncedGeneration = _playlistRequestedGeneration;
                            _detail = "Server ondersteunt geen playlist fast-sync; volledige achtergrondsync blijft actief.";
                        }
                        else
                        {
                            _playlistSyncedGeneration = Math.Max(_playlistSyncedGeneration, generation);
                            _lastSuccessUtc = DateTimeOffset.UtcNow;
                            _lastError = null;
                            _detail = "Playlists live gesynchroniseerd; volledige projectsave loopt indien nodig verder.";
                        }
                        _state = _requestedGeneration > _syncedGeneration ? "Queued" : "Synced";
                        PublishLocked();
                    }
                    lock (Gate)
                    {
                        if (_fastPlaylistSupported && _playlistRequestedGeneration > _playlistSyncedGeneration) continue;
                    }
                    break;
                }
                catch (RemoteFastSyncUploadException1529 ex) when (ex.IsTransient)
                {
                    TryDelete(gzipPath);
                    lock (Gate)
                    {
                        _state = "Waiting";
                        _detail = "Playlist fast-sync wacht automatisch; lokaal werken kan doorgaan.";
                        _lastError = ex;
                        PublishLocked();
                    }
                    try { await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return; }
                    continue;
                }
                catch (RemoteFastSyncUploadException1529 ex) when (ex.IsConflict)
                {
                    TryDelete(gzipPath);
                    SetError(ex.Message, ex, conflict: true);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    TryDelete(gzipPath);
                    lock (Gate)
                    {
                        _state = "Waiting";
                        _detail = "Playlist fast-sync tijdelijk offline; wijzigingen blijven in wachtrij.";
                        _lastError = ex;
                        PublishLocked();
                    }
                    try { await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return; }
                }
            }
        }
    }

    static async Task ProjectWorkerLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try { await ProjectSignal.WaitAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }

            // Volledige projectpersist moet niet bij iedere klik opnieuw; latest snapshot wins.
            try { await Task.Delay(850, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
            while (ProjectSignal.Wait(0)) { }

            while (!cancellationToken.IsCancellationRequested)
            {
                string projectPath;
                long generation;
                lock (Gate)
                {
                    if (_requestedGeneration <= _syncedGeneration) break;
                    projectPath = _pendingProjectPath;
                    generation = _requestedGeneration;
                    _state = "Compressing";
                    _detail = "Volledige projectbackup voorbereiden op de achtergrond…";
                    PublishLocked();
                }

                if (string.IsNullOrWhiteSpace(projectPath) || !File.Exists(projectPath))
                {
                    SetError("Lokale projectcache voor achtergrondsync ontbreekt.", null, conflict: false);
                    break;
                }

                var syncFolder = Path.Combine(RemoteClientService1505.CacheFolder, "FastSync");
                Directory.CreateDirectory(syncFolder);
                var gzipPath = Path.Combine(syncFolder, $"project-{generation}.vmp.gz");
                TryDelete(gzipPath);

                long originalBytes;
                try { originalBytes = await CreateGzipSnapshotAsync(projectPath, gzipPath, cancellationToken).ConfigureAwait(false); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    SetError("Lokale projectsnapshot kon niet worden gemaakt: " + ex.Message, ex, conflict: false);
                    break;
                }

                lock (Gate)
                {
                    if (_requestedGeneration > generation)
                    {
                        TryDelete(gzipPath);
                        continue;
                    }
                    var compressedBytes = new FileInfo(gzipPath).Length;
                    _state = "Uploading";
                    _detail = $"Volledige achtergrondsync: {FormatBytes(compressedBytes)} (bron {FormatBytes(originalBytes)})…";
                    PublishLocked();
                }

                try
                {
                    await RemoteClientService1505.UploadProjectGzip1529Async(projectPath, gzipPath, originalBytes, cancellationToken).ConfigureAwait(false);
                    lock (Gate)
                    {
                        _syncedGeneration = Math.Max(_syncedGeneration, generation);
                        _lastSuccessUtc = DateTimeOffset.UtcNow;
                        _lastError = null;
                        _state = HasPendingLocked() ? "Queued" : "Synced";
                        _detail = HasPendingLocked() ? "Nieuwere wijzigingen wachten op sync" : "Gesynchroniseerd";
                        PublishLocked();
                    }
                    TryDelete(gzipPath);
                    lock (Gate) { if (_requestedGeneration > _syncedGeneration) continue; }
                    break;
                }
                catch (RemoteFastSyncUploadException1529 ex) when (ex.IsTransient)
                {
                    lock (Gate)
                    {
                        _state = "Waiting";
                        _detail = ex.Message;
                        _lastError = ex;
                        PublishLocked();
                    }
                    TryDelete(gzipPath);
                    try { await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return; }
                    continue;
                }
                catch (RemoteFastSyncUploadException1529 ex) when (ex.IsConflict)
                {
                    TryDelete(gzipPath);
                    SetError(ex.Message, ex, conflict: true);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    TryDelete(gzipPath);
                    lock (Gate)
                    {
                        _state = "Waiting";
                        _detail = "Server tijdelijk niet bereikbaar; wijzigingen blijven lokaal veilig en worden opnieuw geprobeerd.";
                        _lastError = ex;
                        PublishLocked();
                    }
                    try { await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return; }
                }
            }
        }
    }

    static void CreatePlaylistGzip(string gzipPath, DateTime savedUtc, object plannedPlaylists)
    {
        using var output = new FileStream(gzipPath, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.SequentialScan);
        using var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: false);
        using var writer = new Utf8JsonWriter(gzip, new JsonWriterOptions { Indented = false });
        writer.WriteStartObject();
        writer.WriteString("SavedUtc", savedUtc);
        writer.WritePropertyName("PlannedPlaylists");
        JsonSerializer.Serialize(writer, plannedPlaylists, plannedPlaylists.GetType());
        writer.WriteEndObject();
        writer.Flush();
    }

    static async Task<long> CreateGzipSnapshotAsync(string projectPath, string gzipPath, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(projectPath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 1024 * 256,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var originalBytes = input.Length;
        await using var output = new FileStream(gzipPath, FileMode.Create, FileAccess.Write,
            FileShare.None, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
            await input.CopyToAsync(gzip, 1024 * 256, cancellationToken).ConfigureAwait(false);
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        return originalBytes;
    }

    static bool HasPendingLocked() => _requestedGeneration > _syncedGeneration
                                      || (_fastPlaylistSupported && _playlistRequestedGeneration > _playlistSyncedGeneration);

    static void SetError(string detail, Exception? ex, bool conflict)
    {
        lock (Gate)
        {
            _state = conflict ? "Conflict" : "Error";
            _detail = detail;
            _lastError = ex;
            PublishLocked();
        }
    }

    static RemoteFastSyncStatus1529 SnapshotLocked() => new(
        _state, _detail, _requestedGeneration, _syncedGeneration, _lastSuccessUtc, _lastError?.Message ?? "");

    static void PublishLocked()
    {
        var snapshot = SnapshotLocked();
        var handler = StatusChanged;
        if (handler is null) return;
        _ = Task.Run(() => { try { handler(snapshot); } catch { } });
    }

    static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L) return $"{bytes / 1024d / 1024d:0.0} MB";
        if (bytes >= 1024L) return $"{bytes / 1024d:0.0} KB";
        return bytes + " B";
    }

    static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}

public sealed record RemoteFastSyncStatus1529(
    string State,
    string Detail,
    long RequestedGeneration,
    long SyncedGeneration,
    DateTimeOffset? LastSuccessUtc,
    string LastError);

public sealed class RemoteFastSyncUploadException1529 : IOException
{
    public bool IsTransient { get; }
    public bool IsConflict { get; }

    public RemoteFastSyncUploadException1529(string message, bool transient = false, bool conflict = false, Exception? inner = null)
        : base(message, inner)
    {
        IsTransient = transient;
        IsConflict = conflict;
    }
}

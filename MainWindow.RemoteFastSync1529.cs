using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // Playlist lane: very short debounce. It builds only PlannedPlaylists and can therefore
    // publish a new/edited hour long before the hundreds-of-MB project snapshot is durable.
    readonly DispatcherTimer _remotePlaylistFastTimer1529 = new() { Interval = TimeSpan.FromMilliseconds(275) };

    // Durable project lane: wait until the operator pauses briefly. The expensive JSON write
    // then happens on a background thread, never in the WPF click/drag path.
    readonly DispatcherTimer _remoteAutoSaveTimer1529 = new() { Interval = TimeSpan.FromSeconds(3) };
    bool _remoteAutoSaveInitialized1529;
    bool _forceImmediateRemoteSave1529;
    bool _remoteAutoSavePending1529;

    readonly object _remoteLocalSaveGate1529 = new();
    readonly SemaphoreSlim _remoteLocalSaveSignal1529 = new(0, int.MaxValue);
    SaveModel? _remoteLocalSaveModel1529;
    string _remoteLocalSavePath1529 = "";
    long _remoteLocalSaveRequested1529;
    long _remoteLocalSaveCompleted1529;
    Task? _remoteLocalSaveWorker1529;
    Exception? _remoteLocalSaveError1529;

    void InitializeRemoteFastSync1529()
    {
        if (_remoteAutoSaveInitialized1529) return;
        _remoteAutoSaveInitialized1529 = true;

        _remotePlaylistFastTimer1529.Tick += (_, _) =>
        {
            _remotePlaylistFastTimer1529.Stop();
            try
            {
                if (!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsServerClient || RemoteClientService1505.IsReadOnly) return;
                // Do not build Songs/settings here. Only the live planning snapshot is needed
                // for Playout One and is normally tiny after gzip (~1-2 MB on a large project).
                var planning = BuildPlanningSaveModel();
                RemoteFastSync1529.QueuePlaylistSnapshot(DateTime.UtcNow, planning);
            }
            catch (Exception ex)
            {
                RemoteSyncStatusText1529.Text = "● Playlist-sync lokaal uitgesteld: " + ex.Message;
            }
        };

        _remoteAutoSaveTimer1529.Tick += (_, _) =>
        {
            _remoteAutoSaveTimer1529.Stop();
            if (!_remoteAutoSavePending1529) return;
            _remoteAutoSavePending1529 = false;
            try
            {
                if (string.IsNullOrWhiteSpace(_currentProjectPath) || RemoteClientService1505.IsReadOnly) return;
                _forceImmediateRemoteSave1529 = true;
                // SaveProjectToPath builds one immutable SaveModel on the UI thread, but the
                // 200-300 MB JSON serialization + gzip/network work is queued in the background.
                SaveProjectToPath(_currentProjectPath, false);
            }
            catch (Exception ex)
            {
                RemoteSyncStatusText1529.Text = "● Syncfout lokaal: " + ex.Message;
            }
            finally { _forceImmediateRemoteSave1529 = false; }
        };

        RemoteFastSync1529.StatusChanged += status =>
        {
            try
            {
                Dispatcher.BeginInvoke(new Action(() => ApplyRemoteFastSyncStatus1529(status)), DispatcherPriority.Background);
            }
            catch { }
        };
        ApplyRemoteFastSyncStatus1529(RemoteFastSync1529.Status);
    }

    void NotifyRemoteProjectDirty1529()
    {
        if (!_remoteAutoSaveInitialized1529) return;
        if (_forceImmediateRemoteSave1529) return;
        if (!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsServerClient || ServerClientMode1516.IsPlanningWorker || ServerClientMode1516.IsPlanningHost) return;
        if (RemoteClientService1505.IsReadOnly || string.IsNullOrWhiteSpace(_currentProjectPath)) return;

        // 1.5.29 FINAL: iedere mutation die het project dirty maakt komt automatisch in
        // de background lanes terecht. Dit dekt ook drag/drop, mixpuntwijzigingen en
        // editors die vroeger alleen MarkProjectDirty1515() aanriepen en niet meteen Save.
        // De timers debouncen snel opeenvolgende UI-events: de operator kan doorwerken.
        _remotePlaylistFastTimer1529.Stop();
        _remotePlaylistFastTimer1529.Start();

        _remoteAutoSavePending1529 = true;
        _remoteAutoSaveTimer1529.Stop();
        _remoteAutoSaveTimer1529.Start();
        try { RemoteSyncStatusText1529.Text = "● Lokaal gewijzigd • live sync in wachtrij • je kunt verder werken"; } catch { }
    }

    bool DeferRemoteAutoSave1529(bool showStatus)
    {
        if (_forceImmediateRemoteSave1529) return false;
        if (showStatus) return false; // explicit Save: build the immutable snapshot now; disk/network remain background
        if (!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsServerClient || ServerClientMode1516.IsPlanningWorker || ServerClientMode1516.IsPlanningHost) return false;
        if (RemoteClientService1505.IsReadOnly) return false;

        NotifyRemoteProjectDirty1529();
        return true;
    }

    /// <summary>
    /// Called by SaveProjectToPath after it created the immutable SaveModel. This method returns
    /// immediately. At most one older snapshot and one newest pending snapshot exist in memory.
    /// A stale serialization is never allowed to replace a newer local cache.
    /// </summary>
    void QueueRemoteLocalProjectSnapshot1529(SaveModel model, string path)
    {
        lock (_remoteLocalSaveGate1529)
        {
            _remoteLocalSaveModel1529 = model;
            _remoteLocalSavePath1529 = path;
            _remoteLocalSaveRequested1529++;
            _remoteLocalSaveError1529 = null;
            _remoteLocalSaveWorker1529 ??= Task.Run(RemoteLocalSaveWorker1529Async);
        }
        try { _remoteLocalSaveSignal1529.Release(); } catch (SemaphoreFullException) { }
        RemoteSyncStatusText1529.Text = "● Lokale projectsnapshot wordt op achtergrond opgeslagen…";
    }

    async Task RemoteLocalSaveWorker1529Async()
    {
        while (true)
        {
            await _remoteLocalSaveSignal1529.WaitAsync().ConfigureAwait(false);
            // Latest snapshot wins when several UI edits were queued while we were waking up.
            await Task.Delay(150).ConfigureAwait(false);
            while (_remoteLocalSaveSignal1529.Wait(0)) { }

            while (true)
            {
                SaveModel? model;
                string path;
                long generation;
                lock (_remoteLocalSaveGate1529)
                {
                    if (_remoteLocalSaveCompleted1529 >= _remoteLocalSaveRequested1529) break;
                    model = _remoteLocalSaveModel1529;
                    path = _remoteLocalSavePath1529;
                    generation = _remoteLocalSaveRequested1529;
                }
                if (model is null || string.IsNullOrWhiteSpace(path)) break;

                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
                var temp = path + $".bg-{generation}.tmp";
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                    using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.SequentialScan))
                    {
                        JsonSerializer.Serialize(output, model, new JsonSerializerOptions { WriteIndented = false });
                        output.Flush(true);
                    }
                    if (new FileInfo(temp).Length <= 2) throw new InvalidDataException("De achtergrond-projectsave bevat geen geldige gegevens.");

                    lock (_remoteLocalSaveGate1529)
                    {
                        if (_remoteLocalSaveRequested1529 > generation)
                        {
                            try { File.Delete(temp); } catch { }
                            continue;
                        }
                    }

                    File.Move(temp, path, true);
                    lock (_remoteLocalSaveGate1529)
                    {
                        _remoteLocalSaveCompleted1529 = Math.Max(_remoteLocalSaveCompleted1529, generation);
                        _remoteLocalSaveError1529 = null;
                        if (_remoteLocalSaveCompleted1529 >= _remoteLocalSaveRequested1529) _remoteLocalSaveModel1529 = null;
                    }
                    // Only after the local cache is atomically complete may the durable project
                    // lane compress/upload it. That upload is independent from playlist-fast-sync.
                    RemoteFastSync1529.QueueProject(path);
                    try
                    {
                        Dispatcher.BeginInvoke(new Action(() => RemoteSyncStatusText1529.Text = "● Lokale snapshot klaar • serverbackup synchroniseert op achtergrond"), DispatcherPriority.Background);
                    }
                    catch { }
                }
                catch (Exception ex)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                    lock (_remoteLocalSaveGate1529) _remoteLocalSaveError1529 = ex;
                    try
                    {
                        Dispatcher.BeginInvoke(new Action(() => RemoteSyncStatusText1529.Text = "● Lokale achtergrondsave mislukt: " + ex.Message), DispatcherPriority.Background);
                    }
                    catch { }
                    break;
                }
            }
        }
    }

    async Task FlushRemoteLocalSave1529Async(TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (true)
        {
            Exception? error;
            bool done;
            lock (_remoteLocalSaveGate1529)
            {
                error = _remoteLocalSaveError1529;
                done = _remoteLocalSaveCompleted1529 >= _remoteLocalSaveRequested1529;
            }
            if (error is not null) throw new IOException("Lokale Rotation One-achtergrondsave is mislukt.", error);
            if (done) return;
            if (DateTimeOffset.UtcNow >= deadline) throw new TimeoutException("De lokale Rotation One-projectsave duurde langer dan verwacht.");
            await Task.Delay(75).ConfigureAwait(false);
        }
    }

    async Task FlushRemoteFastSyncBeforeServerOperation1529Async()
    {
        if (!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsServerClient) return;
        if (RemoteClientService1505.IsReadOnly) throw new InvalidOperationException("Het centrale project is alleen-lezen.");

        if (_remoteAutoSavePending1529 || HasUnsavedProjectChanges1515())
        {
            _remotePlaylistFastTimer1529.Stop();
            _remoteAutoSaveTimer1529.Stop();
            _remoteAutoSavePending1529 = false;
            _forceImmediateRemoteSave1529 = true;
            try { SaveProjectToPath(_currentProjectPath, false); }
            finally { _forceImmediateRemoteSave1529 = false; }
        }

        await FlushRemoteLocalSave1529Async(TimeSpan.FromMinutes(2));
        if (RemoteFastSync1529.HasPending)
        {
            await Dispatcher.InvokeAsync(() => RemoteSyncStatusText1529.Text = "● Laatste wijzigingen naar server sturen…");
            await RemoteFastSync1529.FlushAsync(TimeSpan.FromMinutes(2));
        }
    }

    bool FlushRemoteFastSyncOnClose1529()
    {
        if (!RemoteClientService1505.IsRemoteSession || ServerClientMode1516.IsServerClient || RemoteClientService1505.IsReadOnly) return true;
        try
        {
            if (_remoteAutoSavePending1529)
            {
                _remotePlaylistFastTimer1529.Stop();
                _remoteAutoSaveTimer1529.Stop();
                _remoteAutoSavePending1529 = false;
                _forceImmediateRemoteSave1529 = true;
                try { SaveProjectToPath(_currentProjectPath, false); }
                finally { _forceImmediateRemoteSave1529 = false; }
            }

            FlushRemoteLocalSave1529Async(TimeSpan.FromSeconds(45)).GetAwaiter().GetResult();
            if (RemoteFastSync1529.HasPending)
                RemoteFastSync1529.FlushAsync(TimeSpan.FromSeconds(45)).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            var answer = MessageBox.Show(
                "De laatste Rotation One-wijzigingen zijn lokaal nog niet volledig naar de server gesynchroniseerd.\n\n" +
                ex.Message + "\n\nToch afsluiten?",
                "Remote Fast Sync",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return false;
        }
        return true;
    }

    void ApplyRemoteFastSyncStatus1529(RemoteFastSyncStatus1529 status)
    {
        if (!RemoteClientService1505.IsRemoteSession)
        {
            RemoteSyncStatusText1529.Visibility = Visibility.Collapsed;
            return;
        }

        RemoteSyncStatusText1529.Visibility = Visibility.Visible;
        RemoteSyncStatusText1529.Text = status.State switch
        {
            "Synced" or "Idle" => "● Gesynchroniseerd",
            "PlaylistQueued" => "● Playlistwijziging wacht <1 sec op realtime sync…",
            "PlaylistCompressing" => "● Playlist-sync voorbereiden…",
            "PlaylistUploading" => "● Playlistwijziging direct naar server…",
            "Queued" => $"● {Math.Max(1, status.RequestedGeneration - status.SyncedGeneration)} projectwijziging(en) wachten…",
            "Compressing" => "● Projectbackup voorbereiden op achtergrond…",
            "Uploading" => "● " + status.Detail,
            "Waiting" => "● Sync wacht • lokaal veilig",
            "Conflict" => "● SYNC-CONFLICT • centraal project niet overschreven",
            "Error" => "● Syncfout • lokaal veilig",
            _ => "● " + status.Detail
        };
        RemoteSyncStatusText1529.ToolTip = status.Detail + (string.IsNullOrWhiteSpace(status.LastError) ? "" : "\n" + status.LastError);
    }
}

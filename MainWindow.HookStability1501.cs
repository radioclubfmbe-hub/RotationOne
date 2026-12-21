using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly SemaphoreSlim _hookWorkGate1501 = new(1, 1);
    int _hookWorkActive1501;
    GCLatencyMode? _hookPreviousGcMode1501;

    bool IsHookWorkActive1501 => Volatile.Read(ref _hookWorkActive1501) != 0;

    string HookJobFolder1501 => ResolveHookRecoveryFolder1503();
    string HookJobStateFile1501 => Path.Combine(HookJobFolder1501, "active-hook-job.json");

    sealed class HookJobState1501
    {
        public string ProjectPath { get; set; } = "";
        public string ProjectId { get; set; } = "";
        public string Label { get; set; } = "Hook MP3's maken";
        public bool AutoCreateMarkers { get; set; }
        public double MaxSeconds { get; set; } = 10;
        public int NextIndex { get; set; }
        public List<long> SongIds { get; set; } = new();
        public List<HookSongSnapshot1501> CompletedSongs { get; set; } = new();
        public List<string> Failures { get; set; } = new();
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    }

    sealed class HookSongSnapshot1501
    {
        public long SongId { get; set; }
        public string HookExportFileName { get; set; } = "";
        public DateTime? HookExportedUtc { get; set; }
        public string HookCacheKey { get; set; } = "";
        public string HookAnalysisMethod { get; set; } = "";
        public double HookAnalysisScore { get; set; }
        public DateTime? HookAnalyzedUtc { get; set; }
        public List<CueMarker> HookMarkers { get; set; } = new();
    }

    sealed class HookWorkScope1501 : IDisposable
    {
        MainWindow? _owner;
        public HookWorkScope1501(MainWindow owner) => _owner = owner;
        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            owner?.EndHookWork1501();
        }
    }

    async Task<IDisposable> BeginHookWork1501Async(string label, CancellationToken cancellationToken, int current = 0, int total = 0)
    {
        await _hookWorkGate1501.WaitAsync(cancellationToken);
        try
        {
            Volatile.Write(ref _hookWorkActive1501, 1);
            try
            {
                _hookPreviousGcMode1501 = GCSettings.LatencyMode;
                if (GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
                    GCSettings.LatencyMode = GCLatencyMode.Batch;
            }
            catch { _hookPreviousGcMode1501 = null; }

            HookJobRuntime1501.Begin(label, current, total);
            return new HookWorkScope1501(this);
        }
        catch
        {
            Volatile.Write(ref _hookWorkActive1501, 0);
            _hookWorkGate1501.Release();
            throw;
        }
    }

    void EndHookWork1501()
    {
        try
        {
            if (_hookPreviousGcMode1501.HasValue && GCSettings.LatencyMode != GCLatencyMode.NoGCRegion)
                GCSettings.LatencyMode = _hookPreviousGcMode1501.Value;
        }
        catch { }
        _hookPreviousGcMode1501 = null;
        HookJobRuntime1501.End();
        Volatile.Write(ref _hookWorkActive1501, 0);
        try { _hookWorkGate1501.Release(); } catch { }
    }

    HookJobState1501 BeginOrResumeHookJobState1501(IReadOnlyList<Song> songs, bool autoCreateMarkers, double maxSeconds, string label)
    {
        var ids = songs.Select(x => x.Id).ToList();
        var old = LoadHookJobState1501();
        if (old is not null
            && HookJobBelongsToCurrentProject1503(old)
            && old.AutoCreateMarkers == autoCreateMarkers
            && Math.Abs(old.MaxSeconds - maxSeconds) < 0.0001
            && old.SongIds.SequenceEqual(ids))
        {
            ApplyHookSnapshots1501(old);
            old.Label = label;
            return old;
        }

        var state = new HookJobState1501
        {
            ProjectPath = _currentProjectPath ?? "",
            ProjectId = _settings.ProjectId ?? "",
            Label = label,
            AutoCreateMarkers = autoCreateMarkers,
            MaxSeconds = maxSeconds,
            SongIds = ids,
            NextIndex = 0,
            StartedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        SaveHookJobState1501(state);
        return state;
    }

    static bool PathsEqual1501(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
        try { return Path.GetFullPath(a).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch { return string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase); }
    }

    bool HookJobBelongsToCurrentProject1503(HookJobState1501 state)
    {
        if (!string.IsNullOrWhiteSpace(state.ProjectId) && !string.IsNullOrWhiteSpace(_settings.ProjectId))
            return state.ProjectId.Equals(_settings.ProjectId, StringComparison.OrdinalIgnoreCase);
        return PathsEqual1501(state.ProjectPath, _currentProjectPath);
    }

    void UpdateHookJobProjectIdentity1503(string? oldProjectPath, string? newProjectPath)
    {
        try
        {
            var state = LoadHookJobState1501();
            if (state is null) return;
            if (!string.IsNullOrWhiteSpace(state.ProjectId)
                && !state.ProjectId.Equals(_settings.ProjectId, StringComparison.OrdinalIgnoreCase)) return;
            if (string.IsNullOrWhiteSpace(state.ProjectId)
                && !PathsEqual1501(state.ProjectPath, oldProjectPath)) return;
            state.ProjectId = _settings.ProjectId ?? "";
            state.ProjectPath = newProjectPath ?? _currentProjectPath ?? "";
            SaveHookJobState1501(state);
        }
        catch { }
    }

    HookJobState1501? LoadHookJobState1501()
    {
        try
        {
            if (!File.Exists(HookJobStateFile1501)) return null;
            var json = File.ReadAllText(HookJobStateFile1501);
            return JsonSerializer.Deserialize<HookJobState1501>(json);
        }
        catch { return null; }
    }

    void SaveHookJobState1501(HookJobState1501 state)
    {
        try
        {
            Directory.CreateDirectory(HookJobFolder1501);
            state.UpdatedUtc = DateTime.UtcNow;
            var temp = HookJobStateFile1501 + ".tmp";
            var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(temp, json);
            File.Move(temp, HookJobStateFile1501, true);
        }
        catch (Exception ex)
        {
            AppendPlanningLog($"HOOK CHECKPOINT FOUT: {ex.Message}\n");
        }
    }

    void SaveHookJobProgress1501(HookJobState1501 state, int nextIndex, Song? completedSong, string? failure)
    {
        state.NextIndex = Math.Clamp(nextIndex, 0, state.SongIds.Count);
        if (completedSong is not null)
        {
            state.CompletedSongs.RemoveAll(x => x.SongId == completedSong.Id);
            state.CompletedSongs.Add(CaptureHookSnapshot1501(completedSong));
        }
        if (!string.IsNullOrWhiteSpace(failure))
        {
            state.Failures.Add(failure!);
            if (state.Failures.Count > 50) state.Failures.RemoveRange(0, state.Failures.Count - 50);
        }
        SaveHookJobState1501(state);
    }

    static HookSongSnapshot1501 CaptureHookSnapshot1501(Song song)
    {
        return new HookSongSnapshot1501
        {
            SongId = song.Id,
            HookExportFileName = song.HookExportFileName ?? "",
            HookExportedUtc = song.HookExportedUtc,
            HookCacheKey = song.HookCacheKey ?? "",
            HookAnalysisMethod = song.HookAnalysisMethod ?? "",
            HookAnalysisScore = song.HookAnalysisScore,
            HookAnalyzedUtc = song.HookAnalyzedUtc,
            HookMarkers = song.CueMarkers
                .Where(x => IsHookMarker1501(x.Name))
                .Select(x => new CueMarker { Name = x.Name, Seconds = x.Seconds, Source = x.Source })
                .ToList()
        };
    }

    void ApplyHookSnapshots1501(HookJobState1501 state)
    {
        foreach (var snapshot in state.CompletedSongs)
        {
            var song = _songs.FirstOrDefault(x => x.Id == snapshot.SongId);
            if (song is null) continue;
            song.HookExportFileName = snapshot.HookExportFileName ?? "";
            song.HookExportedUtc = snapshot.HookExportedUtc;
            song.HookCacheKey = snapshot.HookCacheKey ?? "";
            song.HookAnalysisMethod = snapshot.HookAnalysisMethod ?? "";
            song.HookAnalysisScore = snapshot.HookAnalysisScore;
            song.HookAnalyzedUtc = snapshot.HookAnalyzedUtc;
            for (var i = song.CueMarkers.Count - 1; i >= 0; i--)
                if (IsHookMarker1501(song.CueMarkers[i].Name)) song.CueMarkers.RemoveAt(i);
            foreach (var marker in snapshot.HookMarkers ?? new())
                song.CueMarkers.Add(new CueMarker { Name = marker.Name, Seconds = marker.Seconds, Source = marker.Source });
        }
    }

    static bool IsHookMarker1501(string? name)
        => string.Equals(name?.Trim(), "Hook In", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name?.Trim(), "Hook Out", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name?.Trim(), "Hook Fade", StringComparison.OrdinalIgnoreCase);

    void CompleteHookJobState1501()
    {
        try
        {
            if (File.Exists(HookJobStateFile1501)) File.Delete(HookJobStateFile1501);
            var temp = HookJobStateFile1501 + ".tmp";
            if (File.Exists(temp)) File.Delete(temp);
        }
        catch { }
    }

    string MaintainHookMemory1501(int completed, int total)
    {
        double workingMb = 0;
        double managedMb = 0;
        try
        {
            managedMb = GC.GetTotalMemory(false) / 1024d / 1024d;
            using var process = Process.GetCurrentProcess();
            workingMb = process.WorkingSet64 / 1024d / 1024d;

            var configuredMb = Math.Max(1024, _settings.MaxMemoryMb);
            var pressureThresholdMb = Math.Clamp(configuredMb * 0.70, 1024, 4096);
            if (workingMb >= pressureThresholdMb)
            {
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: false);
                using var refreshed = Process.GetCurrentProcess();
                workingMb = refreshed.WorkingSet64 / 1024d / 1024d;
                managedMb = GC.GetTotalMemory(false) / 1024d / 1024d;
            }
            else if (completed > 0 && completed % 40 == 0)
            {
                GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: false);
            }
        }
        catch { }

        HookJobRuntime1501.Update(completed, total);
        return $"RAM {workingMb:0} MB • managed {managedMb:0} MB";
    }

    async void TryOfferHookResume1501()
    {
        try
        {
            if (IsHookWorkActive1501 || string.IsNullOrWhiteSpace(_currentProjectPath)) return;
            var state = LoadHookJobState1501();
            if (state is null || state.SongIds.Count == 0 || state.NextIndex >= state.SongIds.Count) return;
            if (!HookJobBelongsToCurrentProject1503(state)) return;
            if (string.IsNullOrWhiteSpace(state.ProjectId))
            {
                // Een checkpoint uit 1.5.01/1.5.02 dat nog via het oude absolute pad
                // herkend werd, meteen upgraden naar de blijvende project-ID.
                state.ProjectId = _settings.ProjectId ?? "";
                state.ProjectPath = _currentProjectPath ?? state.ProjectPath;
                SaveHookJobState1501(state);
            }

            ApplyHookSnapshots1501(state);
            var remaining = Math.Max(0, state.SongIds.Count - state.NextIndex);
            var result = WpfMessageBox.Show(
                $"Rotation One vond een onderbroken hookjob.\n\n" +
                $"Voortgang: {state.NextIndex}/{state.SongIds.Count}\n" +
                $"Nog te doen: {remaining}\n" +
                $"Laatste checkpoint: {state.UpdatedUtc.ToLocalTime():dd/MM/yyyy HH:mm:ss}\n\n" +
                "Wil je automatisch verdergaan vanaf het volgende niet-afgewerkte item?\n\n" +
                "Kies Nee om deze oude herstelstatus te verwijderen.",
                "Hookjob hervatten",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (result != System.Windows.MessageBoxResult.Yes)
            {
                CompleteHookJobState1501();
                return;
            }

            var songs = state.SongIds
                .Select(id => _songs.FirstOrDefault(x => x.Id == id))
                .Where(x => x is not null)
                .Cast<Song>()
                .ToList();
            if (songs.Count != state.SongIds.Count)
            {
                WpfMessageBox.Show("De hookjob kan niet volledig worden hervat omdat één of meer songs niet meer in dit project staan.", "Hookjob hervatten", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            StatusText.Text = $"Hookjob wordt hervat vanaf {state.NextIndex + 1}/{state.SongIds.Count}…";
            await BuildAndExportHooksAsync(songs, state.AutoCreateMarkers, null, state.MaxSeconds);
        }
        catch (Exception ex)
        {
            AppendPlanningLog($"HOOK RESUME FOUT: {ex.Message}\n");
        }
    }
}

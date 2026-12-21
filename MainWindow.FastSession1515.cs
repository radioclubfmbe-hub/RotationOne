using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    bool _projectDirty1515;
    bool _projectDirtyTrackingReady1515;
    bool _suppressProjectDirty1515;
    bool _fastCachedReopen1515;
    readonly Stopwatch _projectLoadStopwatch1515 = new();
    string _centralDatabasePath1515 = "";
    readonly List<PathMapping> _centralPathMappings1515 = new();

    void InitializeFastSession1515()
    {
        // 1.5.29: projectwijzigingen worden globaal gevolgd zodat een schoon project bij
        // afsluiten niet opnieuw volledig geserialiseerd/geback-upt/geüpload hoeft te worden.
        AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, e) =>
        {
            if (e.OriginalSource is TextBox box && ShouldIgnoreTextBox1515(box)) return;
            MarkProjectDirty1515();
        }), true);
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, ReadOnlyModeCheck)) return;
            MarkProjectDirty1515();
        }), true);
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler((_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, ReadOnlyModeCheck)) return;
            MarkProjectDirty1515();
        }), true);
        Loaded += (_, _) => _projectDirtyTrackingReady1515 = true;
    }

    void BeginProjectLoad1515(bool fastCachedReopen)
    {
        _suppressProjectDirty1515 = true;
        _fastCachedReopen1515 = fastCachedReopen;
        _projectLoadStopwatch1515.Restart();
        _projectDirty1515 = false;
    }

    void EndProjectLoad1515(bool loaded)
    {
        _projectLoadStopwatch1515.Stop();
        _suppressProjectDirty1515 = false;
        if (loaded) _projectDirty1515 = false;
        try
        {
            Directory.CreateDirectory(AppStateFolder);
            File.WriteAllText(Path.Combine(AppStateFolder, "last-startup-performance.txt"),
                $"{AppVersion1544.ProductLabel}\r\n" +
                $"LoadedUtc={DateTime.UtcNow:O}\r\n" +
                $"Remote={RemoteClientService1505.IsRemoteSession}\r\n" +
                $"FastCachedReopen={_fastCachedReopen1515}\r\n" +
                $"ElapsedMs={_projectLoadStopwatch1515.ElapsedMilliseconds}\r\n" +
                $"Songs={_songs.Count}\r\nFolders={_folders.Count}\r\nStations={_stations.Count}\r\n");
        }
        catch { }
    }

    static bool ShouldIgnoreTextBox1515(TextBox box)
    {
        if (box.IsReadOnly) return true;
        var name = box.Name ?? "";
        return name.Contains("Search", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Filter", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Diagnostic", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Status", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Preview", StringComparison.OrdinalIgnoreCase)
            || name.Equals("DatabasePathEdit", StringComparison.OrdinalIgnoreCase);
    }

    void MarkProjectDirty1515()
    {
        if (!_projectDirtyTrackingReady1515 || _suppressProjectDirty1515) return;
        _projectDirty1515 = true;
        // 1.5.29: remote client mutations autosync even when the originating editor
        // does not call SaveProjectToPath itself. The fast-sync layer debounces this.
        NotifyRemoteProjectDirty1529();
    }

    void MarkProjectClean1515() => _projectDirty1515 = false;

    bool HasUnsavedProjectChanges1515()
        => _projectDirty1515 || _assignmentScheduleDirty || _hourTemplatesDirty || _musicBlocksDirty;

    void CaptureCentralMachineSpecificSettings1515(ProjectSettings settings, IEnumerable<PathMapping> mappings)
    {
        _centralDatabasePath1515 = settings?.DatabasePath ?? "";
        _centralPathMappings1515.Clear();
        foreach (var row in mappings ?? Array.Empty<PathMapping>())
            _centralPathMappings1515.Add(ClonePathMapping1515(row));
    }

    void ApplyLocalMachineProfile1515()
    {
        if (!RemoteClientService1505.IsRemoteSession) return;

        var profile = LocalProfileService1510.Current;
        var databasePath = profile.LocalDatabasePath;
        if (profile.UseServerMairListDatabaseWhenRemote && !string.IsNullOrWhiteSpace(RemoteClientService1505.ServerMairListDatabasePath))
            databasePath = RemoteClientService1505.ServerMairListDatabasePath;
        if (string.IsNullOrWhiteSpace(databasePath)) databasePath = _centralDatabasePath1515;
        DatabasePathEdit.Text = databasePath ?? "";
        if (ReadOnlyModeCheck is not null)
        {
            var usingServerDatabase = profile.UseServerMairListDatabaseWhenRemote
                && !string.IsNullOrWhiteSpace(RemoteClientService1505.ServerMairListDatabasePath);
            ReadOnlyModeCheck.IsChecked = usingServerDatabase
                ? RemoteClientService1505.ServerMairListReadOnly
                : profile.LocalMairListReadOnly;
        }

        _pathMappings.Clear();
        if (profile.LocalAudioPathMappings.Count > 0)
        {
            foreach (var row in profile.LocalAudioPathMappings) _pathMappings.Add(ClonePathMapping1515(row));
        }
        else
        {
            // Backward compatibility: de eerste keer mag een oude centrale mapping als lokale
            // startwaarde dienen. Zodra het profiel wordt opgeslagen blijft hij puur lokaal.
            foreach (var row in _centralPathMappings1515) _pathMappings.Add(ClonePathMapping1515(row));
        }
    }

    void SaveLocalMachineProfile1515()
    {
        if (!RemoteClientService1505.IsRemoteSession) return;
        try
        {
            var p = LocalProfileService1510.Current;
            var usingServerDatabase = p.UseServerMairListDatabaseWhenRemote
                && !string.IsNullOrWhiteSpace(RemoteClientService1505.ServerMairListDatabasePath);
            if (!usingServerDatabase) p.LocalDatabasePath = DatabasePathEdit.Text.Trim();
            p.LocalMairListReadOnly = ReadOnlyModeCheck?.IsChecked == true;
            p.LocalAudioPathMappings = _pathMappings.Select(ClonePathMapping1515).ToList();
            LocalProfileService1510.Save();
        }
        catch { }
    }

    static PathMapping ClonePathMapping1515(PathMapping row)
        => new()
        {
            Enabled = row.Enabled,
            SourceRoot = row.SourceRoot ?? "",
            LocalRoot = row.LocalRoot ?? "",
            Description = row.Description ?? ""
        };

    Song BuildSongFromSave1515(SongSave ss, double target, double maxBoost, double peakCeiling)
    {
        var s = new Song { Id = ss.Id };
        s.Artist = ss.Artist; s.Title = ss.Title; s.ItemType = string.IsNullOrWhiteSpace(ss.ItemType) ? "Muziek" : ss.ItemType;
        s.Category = ss.Category; s.AllFolders = ss.AllFolders; s.FolderIdsCsv = ss.FolderIdsCsv;
        s.FileName = ss.FileName; s.LocalFileName = ss.LocalFileName; s.ManualLocalFileName = ss.ManualLocalFileName ?? "";
        s.ServerFileName = ss.ServerFileName ?? ""; s.ServerPathResolutionInfo = ss.ServerPathResolutionInfo ?? ""; s.PathResolutionInfo = ss.PathResolutionInfo;
        s.RawDurationValue = ss.RawDurationValue; s.DurationSource = ss.DurationSource; if (ss.DurationSeconds > 0) s.Duration = TimeSpan.FromSeconds(ss.DurationSeconds);
        s.Energy = ss.Energy; s.Gender = ss.Gender; s.Priority = ss.Priority; s.TargetRotationMinutes = ss.TargetRotationMinutes;
        s.StartHour = ss.StartHour; s.EndHour = ss.EndHour; s.Era = ss.Era; s.Mood = ss.Mood; s.Active = ss.Active;
        s.AutoPlanningEnabled = ss.AutoPlanningEnabled; s.PlanningStationsCsv = string.IsNullOrWhiteSpace(ss.PlanningStationsCsv) ? "Alle" : ss.PlanningStationsCsv;
        s.PlanningDaysCsv = string.IsNullOrWhiteSpace(ss.PlanningDaysCsv) ? "Ma,Di,Wo,Do,Vr,Za,Zo" : ss.PlanningDaysCsv;
        s.PlanningTimeWindows = ss.PlanningTimeWindows ?? ""; s.PlanningProgramsCsv = string.IsNullOrWhiteSpace(ss.PlanningProgramsCsv) ? "Alle" : ss.PlanningProgramsCsv;
        s.PlanningValidFrom = ss.PlanningValidFrom; s.PlanningValidTo = ss.PlanningValidTo; s.PlanningWeight = Math.Clamp(ss.PlanningWeight, 0, 1000);
        s.PlanningMinimumRestMinutes = Math.Max(0, ss.PlanningMinimumRestMinutes); s.PlanningMaxPerHour = Math.Max(0, ss.PlanningMaxPerHour);
        s.Genre = ss.Genre; s.Language = ss.Language ?? ""; s.LanguageSource = ss.LanguageSource ?? ""; s.Year = ss.Year; s.Bpm = ss.Bpm;
        s.SoundCode = ss.SoundCode; s.ArtistGroup = ss.ArtistGroup; s.TitleGroup = ss.TitleGroup; s.GainDb = ss.GainDb;
        s.LoudnessLufs = ss.LoudnessLufs; s.AudioPeakLinear = ss.AudioPeakLinear; s.LoudnessAnalyzedUtc = ss.LoudnessAnalyzedUtc; s.LoudnessSource = ss.LoudnessSource ?? "";
        s.LoudnessNormalizationGainDb = ss.LoudnessNormalizationGainDb; s.LoudnessNormalizationTargetLufs = ss.LoudnessNormalizationTargetLufs; s.LoudnessNormalizationPeakLimited = ss.LoudnessNormalizationPeakLimited;
        s.HookExportFileName = ss.HookExportFileName ?? ""; s.HookExportedUtc = ss.HookExportedUtc; s.HookCacheKey = ss.HookCacheKey ?? "";
        s.HookAnalysisMethod = ss.HookAnalysisMethod ?? ""; s.HookAnalysisScore = ss.HookAnalysisScore; s.HookAnalyzedUtc = ss.HookAnalyzedUtc;
        if (s.LoudnessLufs.HasValue && (!s.LoudnessNormalizationGainDb.HasValue || !s.LoudnessNormalizationTargetLufs.HasValue || Math.Abs(s.LoudnessNormalizationTargetLufs.Value - target) > 0.0001))
            ApplyLoudnessNormalization1515(s, target, maxBoost, peakCeiling);
        s.SpotifyId = ss.SpotifyId; s.SpotifyUrl = ss.SpotifyUrl; s.SpotifyAlbum = ss.SpotifyAlbum; s.SpotifyReleaseDate = ss.SpotifyReleaseDate;
        s.SpotifyPopularity = ss.SpotifyPopularity; s.SpotifyIsrc = ss.SpotifyIsrc; s.SpotifyExplicit = ss.SpotifyExplicit; s.SpotifyImageUrl = ss.SpotifyImageUrl;
        s.SpotifyGenres = ss.SpotifyGenres; s.SpotifyTempo = ss.SpotifyTempo; s.SpotifyEnergy = ss.SpotifyEnergy; s.SpotifyLoudness = ss.SpotifyLoudness;
        s.SpotifyMusicalKey = ss.SpotifyMusicalKey; s.SpotifyCamelotKey = ss.SpotifyCamelotKey; s.Isrc = ss.Isrc; s.MusicBrainzId = ss.MusicBrainzId;
        s.DiscogsReleaseId = ss.DiscogsReleaseId; s.DiscogsLabel = ss.DiscogsLabel; s.DiscogsCountry = ss.DiscogsCountry; s.DiscogsGenres = ss.DiscogsGenres;
        s.DiscogsStyles = ss.DiscogsStyles; s.DiscogsFormat = ss.DiscogsFormat; s.LastFmUrl = ss.LastFmUrl; s.LastFmTags = ss.LastFmTags;
        s.LastFmListeners = ss.LastFmListeners; s.LastFmPlayCount = ss.LastFmPlayCount; s.LastFmMatchStrategy = ss.LastFmMatchStrategy ?? "";
        s.LastFmLookupStatus = ss.LastFmLookupStatus ?? ""; s.MusicBrainzLookupStatus = ss.MusicBrainzLookupStatus ?? ""; s.DiscogsLookupStatus = ss.DiscogsLookupStatus ?? "";
        s.CueMarkers.Clear(); foreach (var mk in ss.Markers ?? new()) s.CueMarkers.Add(mk);
        s.StationProfiles.Clear(); foreach (var sp in ss.StationProfiles ?? new()) s.StationProfiles.Add(sp);
        s.Occurrences.Clear(); foreach (var occ in ss.Occurrences ?? new()) s.Occurrences.Add(occ);
        return s;
    }

    static void ApplyLoudnessNormalization1515(Song song, double target, double maxBoost, double peakCeiling)
    {
        if (!song.LoudnessLufs.HasValue) return;
        target = Math.Clamp(target, -30.0, -5.0);
        maxBoost = Math.Clamp(maxBoost, 0.0, 24.0);
        peakCeiling = Math.Clamp(peakCeiling, -12.0, 0.0);
        var desiredGain = Math.Clamp(target - song.LoudnessLufs.Value, -24.0, maxBoost);
        var appliedGain = desiredGain;
        var limited = false;
        if (desiredGain > 0 && song.AudioPeakLinear.HasValue && song.AudioPeakLinear.Value > 0)
        {
            var peakDbfs = 20.0 * Math.Log10(song.AudioPeakLinear.Value);
            var peakSafeGain = peakCeiling - peakDbfs;
            if (appliedGain > peakSafeGain) { appliedGain = Math.Max(0.0, peakSafeGain); limited = true; }
        }
        song.LoudnessNormalizationGainDb = Math.Round(appliedGain, 3);
        song.LoudnessNormalizationTargetLufs = target;
        song.LoudnessNormalizationPeakLimited = limited;
    }
}

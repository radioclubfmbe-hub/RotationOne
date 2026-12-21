using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly HookAudioService _hookAudioService = new();

    string GetHookExportFolder()
    {
        var path = System.IO.Path.Combine(GetMairListExportRoot(), "hooks");
        Directory.CreateDirectory(path);
        return path;
    }

    static CueMarker? FindHookMarker(Song song, string canonical)
        => song.CueMarkers.FirstOrDefault(x => string.Equals(CanonicalMixMarkerName(x.Name), canonical, StringComparison.OrdinalIgnoreCase));

    void InvalidateGeneratedHook(Song? song)
    {
        if (song is null) return;
        var old = song.HookExportFileName;
        song.HookExportFileName = "";
        song.HookExportedUtc = null;
        song.HookCacheKey = "";
        try
        {
            if (!string.IsNullOrWhiteSpace(old) && File.Exists(old)) File.Delete(old);
            if (!string.IsNullOrWhiteSpace(old) && File.Exists(old + ".mmd")) File.Delete(old + ".mmd");
            HookSharedCache1547.TryDeleteMetadata(old);
            // 1.5.47: één song kan nu meerdere hooklengtes hebben (bv. 6 s en 10 s).
            // Een markerwijziging maakt AL die renders ongeldig, niet alleen het pad dat
            // toevallig op dit moment in Song.HookExportFileName staat.
            HookSharedCache1547.TryDeleteAllVariants(GetHookExportFolder(), song);
        }
        catch { }
    }

    void InvalidateGeneratedHookIfMarker(Song? song, string? markerName)
    {
        var canonical = CanonicalMixMarkerName(markerName ?? "");
        if (canonical is not ("Hook In" or "Hook Out" or "Hook Fade")) return;
        if (song is not null)
        {
            song.HookAnalysisMethod = "Handmatig aangepast";
            song.HookAnalysisScore = 0;
            song.HookAnalyzedUtc = DateTime.UtcNow;
        }
        InvalidateGeneratedHook(song);
        RefreshHooksDatabaseNodeHeader();
        try { DatabaseSongsGrid?.Items.Refresh(); } catch { }
        if (song is not null && ReferenceEquals(song, _selectedSong)) RefreshHookInspector(song);
    }

    static double DefaultHookFadeStart(double hookIn, double hookOut)
    {
        var duration = Math.Max(0.01, hookOut - hookIn);
        var fadeLength = Math.Clamp(duration * 0.18, 0.12, HookAudioService.CurrentFadeOutSeconds);
        return Math.Max(hookIn, hookOut - fadeLength);
    }

    async Task EnsureAutoHookMarkersAsync(Song song, double maxSeconds, CancellationToken cancellationToken = default)
    {
        var audio = ResolveSongAudioPath(song);
        if (string.IsNullOrWhiteSpace(audio) || !File.Exists(audio))
            throw new FileNotFoundException($"Audio niet gevonden voor {song.Display}.", audio);
        var result = await _hookAudioService.AnalyzeAsync(audio, maxSeconds, cancellationToken);
        // 1.4.97: de bestaande energie/refrein-analyse blijft leidend. BASS_FX mag
        // het gevonden venster uitsluitend verfijnen naar nabije beatgrenzen.
        var beatSnap = await Task.Run(
            () => BassBeatAnalysisService197.TrySnapHook(audio, result.HookInSeconds, result.HookOutSeconds, maxSeconds),
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var computedIn = beatSnap?.HookInSeconds ?? result.HookInSeconds;
        var computedOut = beatSnap?.HookOutSeconds ?? result.HookOutSeconds;

        var hookIn = FindHookMarker(song, "Hook In");
        var hookOut = FindHookMarker(song, "Hook Out");
        var hookFade = FindHookMarker(song, "Hook Fade");
        if (hookIn is null)
        {
            hookIn = new CueMarker { Name = "Hook In", Source = "Rotation One Auto Hook" };
            song.CueMarkers.Add(hookIn);
        }
        if (hookOut is null)
        {
            hookOut = new CueMarker { Name = "Hook Out", Source = "Rotation One Auto Hook" };
            song.CueMarkers.Add(hookOut);
        }
        if (hookFade is null)
        {
            hookFade = new CueMarker { Name = "Hook Fade", Source = "Rotation One Auto Hook" };
            song.CueMarkers.Add(hookFade);
        }
        hookIn.Seconds = computedIn;
        hookOut.Seconds = computedOut;
        hookFade.Seconds = DefaultHookFadeStart(computedIn, computedOut);
        hookIn.Source = hookOut.Source = hookFade.Source = "Rotation One Auto Hook";
        song.HookAnalysisMethod = beatSnap is null ? result.Method : $"{result.Method} + {beatSnap.Detail}";
        song.HookAnalysisScore = result.Score;
        song.HookAnalyzedUtc = DateTime.UtcNow;
        InvalidateGeneratedHook(song);
        QueueMmdSync(song);
    }

    string BuildHookCacheKey(Song song, double maxSeconds)
    {
        maxSeconds = Math.Clamp(maxSeconds, 1, 10);
        var range = HookAudioService.ReadHookRange(song, maxSeconds)
            ?? throw new InvalidOperationException("Hook In/Hook Out ontbreken.");
        var audio = ResolveSongAudioPath(song);
        if (string.IsNullOrWhiteSpace(audio) || !File.Exists(audio))
            throw new FileNotFoundException($"Audio niet gevonden voor {song.Display}.", audio);

        var fadeMarker = FindHookMarker(song, "Hook Fade")?.Seconds;
        // 1.4.75 + 1.5.47: dezelfde legacy cache-signature blijft behouden, maar de
        // berekening staat nu centraal zodat ook andere stationprocessen een atomische
        // shared hook-sidecar kunnen valideren zonder het projectmodel te delen.
        var audioIdentity = AudioPayloadFingerprintService.GetStableIdentity(audio);
        return HookSharedCache1547.BuildCacheKey(
            song, audio, audioIdentity, range.In, range.Out, fadeMarker, maxSeconds,
            HookAudioService.CurrentFadeOutSeconds);
    }

    void ApplySharedHookCache1547(Song song, HookSharedCacheMetadata1547 shared)
    {
        static CueMarker UpsertMarker(Song target, string name, double seconds)
        {
            var canonical = CanonicalMixMarkerName(name);
            var marker = target.CueMarkers.FirstOrDefault(x =>
                CanonicalMixMarkerName(x.Name).Equals(canonical, StringComparison.OrdinalIgnoreCase));
            if (marker is null)
            {
                marker = new CueMarker { Name = name, Source = "Rotation One Shared Hook Cache 1.5.47" };
                target.CueMarkers.Add(marker);
            }
            marker.Seconds = seconds;
            if (string.IsNullOrWhiteSpace(marker.Source) || marker.Source.StartsWith("Rotation One Auto Hook", StringComparison.OrdinalIgnoreCase))
                marker.Source = "Rotation One Shared Hook Cache 1.5.47";
            return marker;
        }

        // Een bestaande projectsnapshot heeft voorrang. Bij een custom maxduur kan de
        // gerenderde Hook Out korter zijn dan de echte projectmarker; die bronmarker mag
        // nooit door een cache-hit worden afgeknipt. Alleen een worker zonder Hook-markers
        // (typisch: eerste auto-analyse door een andere stationworker) neemt ze over.
        if (HookAudioService.ReadHookRange(song, shared.MaxSeconds) is null)
        {
            UpsertMarker(song, "Hook In", shared.SourceHookIn);
            UpsertMarker(song, "Hook Out", shared.SourceHookOut);
            if (shared.SourceHookFade.HasValue)
                UpsertMarker(song, "Hook Fade", shared.SourceHookFade.Value);
            else
                UpsertMarker(song, "Hook Fade", shared.HookFade);
        }

        song.HookExportFileName = shared.OutputFile;
        song.HookExportedUtc = shared.CreatedUtc == default ? File.GetLastWriteTimeUtc(shared.OutputFile) : shared.CreatedUtc;
        song.HookCacheKey = shared.CacheKey;
        if (!string.IsNullOrWhiteSpace(shared.AnalysisMethod)) song.HookAnalysisMethod = shared.AnalysisMethod;
        if (shared.AnalysisScore != 0) song.HookAnalysisScore = shared.AnalysisScore;
        if (shared.AnalyzedUtc.HasValue) song.HookAnalyzedUtc = shared.AnalyzedUtc;
    }

    bool TryAdoptSharedHookCache1547(Song song, double maxSeconds, out string file)
    {
        file = "";
        try
        {
            var audio = ResolveSongAudioPath(song);
            if (string.IsNullOrWhiteSpace(audio) || !File.Exists(audio)) return false;
            var folder = GetHookExportFolder();
            var audioIdentity = AudioPayloadFingerprintService.GetStableIdentity(audio);
            if (!HookSharedCache1547.TryReadValid(
                    song, audio, audioIdentity, folder, maxSeconds,
                    HookAudioService.CurrentFadeOutSeconds, out var shared))
                return false;

            ApplySharedHookCache1547(song, shared);
            file = shared.OutputFile;
            return File.Exists(file);
        }
        catch { return false; }
    }

    bool TryGetValidHookMp3(Song song, double maxSeconds, out string file)
    {
        file = "";
        // 1.4.68: migreer oudere Unicode-hooknamen (bv. Luísa) naar een ASCII-pad
        // voordat de cachevalidatie of playlist/TPI-export het bestand probeert te openen.
        EnsureHookExportAsciiPath(song, maxSeconds);
        if (!string.IsNullOrWhiteSpace(song.HookExportFileName)
            && File.Exists(song.HookExportFileName)
            && HookAudioService.ReadHookRange(song, maxSeconds) is not null)
        {
            try
            {
                var expectedKey = BuildHookCacheKey(song, maxSeconds);
                if (!string.IsNullOrWhiteSpace(song.HookCacheKey)
                    && song.HookCacheKey.Equals(expectedKey, StringComparison.Ordinal))
                {
                    file = song.HookExportFileName;
                    return true;
                }
            }
            catch { }
        }

        // 1.5.47: een tweede parallelle stationworker heeft een eigen Song-object en ziet
        // dus niet automatisch de HookCacheKey die worker A net in RAM zette. De atomische
        // .hookcache.json naast de MP3 maakt dat resultaat direct herbruikbaar over processen.
        return TryAdoptSharedHookCache1547(song, maxSeconds, out file);
    }

    async Task<string> EnsureHookMp3Async(Song song, double maxSeconds, bool autoCreateMarkers = true, CancellationToken cancellationToken = default, bool forceRender = false)
    {
        maxSeconds = Math.Clamp(maxSeconds, 1, 10);
        var range = HookAudioService.ReadHookRange(song, maxSeconds);

        if (!forceRender && range is not null && TryGetValidHookMp3(song, maxSeconds, out var cached))
        {
            var cachedMmd = MairListMmdService.WriteHookCompanion(song, cached, maxSeconds);
            if (!cachedMmd.Success) throw new InvalidOperationException("Hook-MMD kon niet worden bijgewerkt: " + cachedMmd.Message);
            return cached;
        }

        var audio = ResolveSongAudioPath(song);
        if (string.IsNullOrWhiteSpace(audio) || !File.Exists(audio))
            throw new FileNotFoundException($"Audio niet gevonden voor {song.Display}.", audio);
        var folder = GetHookExportFolder();
        var audioIdentity1547 = AudioPayloadFingerprintService.GetStableIdentity(audio);

        // 1.5.47: meerdere stationworkers mogen tegelijk plannen, maar nooit dezelfde
        // hook-MP3 tegelijk renderen. FileShare.None werkt procesoverschrijdend op Windows.
        // Na het verkrijgen van de lock controleren we de shared cache OPNIEUW: meestal
        // heeft de eerste worker het bestand dan al gemaakt en kan de tweede direct door.
        using var sharedHookLock1547 = await HookSharedCache1547.AcquireAsync(
            song, audio, audioIdentity1547, folder, maxSeconds,
            HookAudioService.CurrentFadeOutSeconds, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (!forceRender && HookSharedCache1547.TryReadValid(
                song, audio, audioIdentity1547, folder, maxSeconds,
                HookAudioService.CurrentFadeOutSeconds, out var shared1547))
        {
            ApplySharedHookCache1547(song, shared1547);
            var sharedMmd1547 = MairListMmdService.WriteHookCompanion(song, shared1547.OutputFile, maxSeconds);
            if (!sharedMmd1547.Success)
                throw new InvalidOperationException("Hook-MMD kon niet worden bijgewerkt: " + sharedMmd1547.Message);
            return shared1547.OutputFile;
        }

        // 1.5.02: analyse + MP3-render draaien buiten het hoofdproces. Media Foundation,
        // BASS_FX en de decoder worden na ELKE hook door Windows volledig opgeruimd wanneer
        // de worker stopt. Een native crash kan daardoor hoogstens één hook verliezen.
        var oldHookFile = song.HookExportFileName;
        var worker = await HookIsolationWorker1502.RunIsolatedAsync(
            song,
            audio,
            folder,
            maxSeconds,
            autoAnalyze: autoCreateMarkers || range is null,
            fadeOutSeconds: HookAudioService.CurrentFadeOutSeconds,
            cancellationToken: cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        if (worker.Analyzed)
        {
            for (var i = song.CueMarkers.Count - 1; i >= 0; i--)
            {
                var canonical = CanonicalMixMarkerName(song.CueMarkers[i].Name);
                if (canonical is "Hook In" or "Hook Out" or "Hook Fade")
                    song.CueMarkers.RemoveAt(i);
            }
            song.CueMarkers.Add(new CueMarker { Name = "Hook In", Seconds = worker.HookIn, Source = "Rotation One Auto Hook" });
            song.CueMarkers.Add(new CueMarker { Name = "Hook Out", Seconds = worker.HookOut, Source = "Rotation One Auto Hook" });
            song.CueMarkers.Add(new CueMarker { Name = "Hook Fade", Seconds = worker.HookFade, Source = "Rotation One Auto Hook" });
            song.HookAnalysisMethod = string.IsNullOrWhiteSpace(worker.AnalysisMethod) ? "Geïsoleerde Auto Hook" : worker.AnalysisMethod;
            song.HookAnalysisScore = worker.AnalysisScore;
            song.HookAnalyzedUtc = worker.AnalyzedUtc ?? DateTime.UtcNow;
            QueueMmdSync(song);
        }

        song.HookExportFileName = worker.OutputFile;
        song.HookExportedUtc = DateTime.UtcNow;
        song.HookCacheKey = BuildHookCacheKey(song, maxSeconds);

        var finalRange1547 = HookAudioService.ReadHookRange(song, maxSeconds)
            ?? throw new InvalidOperationException("Hook In/Hook Out ontbreken na succesvolle hook-render.");
        var finalFade1547 = finalRange1547.In
            + HookAudioService.ResolveFadeStartSeconds(song, finalRange1547.In, finalRange1547.Out);
        var sourceHookIn1547 = FindHookMarker(song, "Hook In")?.Seconds ?? finalRange1547.In;
        var sourceHookOut1547 = FindHookMarker(song, "Hook Out")?.Seconds ?? finalRange1547.Out;
        var sourceHookFade1547 = FindHookMarker(song, "Hook Fade")?.Seconds;
        HookSharedCache1547.WriteAtomic(
            song, audio, audioIdentity1547, worker.OutputFile, maxSeconds,
            HookAudioService.CurrentFadeOutSeconds,
            finalRange1547.In, finalRange1547.Out, finalFade1547,
            sourceHookIn1547, sourceHookOut1547, sourceHookFade1547,
            sourceHookFade1547, song.HookCacheKey,
            song.HookAnalysisMethod, song.HookAnalysisScore, song.HookAnalyzedUtc);

        // Oude naam pas verwijderen NADAT de nieuwe worker succesvol klaar is.
        // Zo blijft een bestaande hook bruikbaar wanneer één bronbestand defect is.
        if (!string.IsNullOrWhiteSpace(oldHookFile)
            && !string.Equals(oldHookFile, worker.OutputFile, StringComparison.OrdinalIgnoreCase)
            && !HookSharedCache1547.IsHookVariantForSong(oldHookFile, song))
        {
            // Oude paden van een hernoemde/migreerde export mogen weg. Andere duurvarianten
            // van dezelfde song blijven vanaf 1.5.47 bewust bestaan, zodat parallelle lijsten
            // met bv. 6 s en 10 s hooks elkaar nooit meer overschrijven.
            try { if (File.Exists(oldHookFile)) File.Delete(oldHookFile); } catch { }
            try { if (File.Exists(oldHookFile + ".mmd")) File.Delete(oldHookFile + ".mmd"); } catch { }
            HookSharedCache1547.TryDeleteMetadata(oldHookFile);
        }

        var mmd = MairListMmdService.WriteHookCompanion(song, worker.OutputFile, maxSeconds);
        if (!mmd.Success) throw new InvalidOperationException("Hook-MMD kon niet worden geschreven: " + mmd.Message);
        RefreshHookInspector(song);
        RefreshHooksDatabaseNodeHeader();
        return worker.OutputFile;
    }

    string GetPreparedHookMp3OrThrow(Song song, double maxSeconds)
    {
        if (TryGetValidHookMp3(song, maxSeconds, out var file))
        {
            // 1.4.71: companion MMD altijd lichtgewicht hersynchroniseren. Daardoor krijgen
            // reeds gecachte hooks uit 1.4.67-1.4.70 meteen de nieuwe StartNext-only mixmarker
            // en dezelfde loudness-amplification als hun bronsong, zonder de MP3 opnieuw te renderen.
            var mmd = MairListMmdService.WriteHookCompanion(song, file, maxSeconds);
            if (!mmd.Success) throw new InvalidOperationException("Hook-MMD kon niet worden bijgewerkt: " + mmd.Message);
            return file;
        }
        throw new InvalidOperationException("Hookcache ontbreekt of is verouderd. Rotation One maakt hooks vóór de planning in de achtergrond; probeer opnieuw of gebruik 'Hook-MP3's maken'.");
    }

    async void AutoHookSelected_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0 && _selectedSong is not null) songs.Add(_selectedSong);
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }
        using var hookWork1501 = await BeginHookWork1501Async("Auto Hook analyse", CancellationToken.None, 0, songs.Count);
        var ok = 0; var failed = new List<string>();
        try
        {
            for (var i = 0; i < songs.Count; i++)
            {
                var song = songs[i];
                var memory = MaintainHookMemory1501(i, songs.Count);
                AudioStatusText.Text = $"Auto Hook {i + 1}/{songs.Count}: {song.Display} • {memory}";
                try { await EnsureAutoHookMarkersAsync(song, 10); ok++; }
                catch (Exception ex) { failed.Add($"{song.Display}: {ex.Message}"); }
                HookJobRuntime1501.Update(i + 1, songs.Count, "Auto Hook analyse");
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            }
            CueMarkersGrid.Items.Refresh();
            DrawWaveformMarkers();
            AudioStatusText.Text = $"Auto Hook klaar: {ok}/{songs.Count}. Hook In/Out max. 10 seconden + korte fade-out; MMD-sync ingepland.";
        }
        finally { Mouse.OverrideCursor = null; }
        if (failed.Count > 0) WpfMessageBox.Show($"{ok}/{songs.Count} hooks gemaakt. Eerste fout: {failed[0]}", "Auto Hook", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    async void AutoHookAndExportSelected_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0 && _selectedSong is not null) songs.Add(_selectedSong);
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }
        await BuildAndExportHooksAsync(songs, true);
    }

    async void ExportHookMp3Selected_Click(object sender, RoutedEventArgs e)
    {
        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0 && _selectedSong is not null) songs.Add(_selectedSong);
        if (songs.Count == 0) { WpfMessageBox.Show("Selecteer eerst één of meerdere songs."); return; }
        await BuildAndExportHooksAsync(songs, false);
    }

    async void ExportHookMp3ForCurrentFolder_Click(object sender, RoutedEventArgs e)
    {
        if (FolderTree.SelectedItem is not TreeViewItem node || node.Tag?.ToString() is not string folder || string.IsNullOrWhiteSpace(folder) || folder == "*")
        { WpfMessageBox.Show("Selecteer links eerst één concrete database-map."); return; }
        var songs = SongsInRankingFolder(folder).Where(x => x.ItemType.Equals("Muziek", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
        if (songs.Count == 0) { WpfMessageBox.Show("Deze map bevat geen muzieksongs."); return; }
        if (WpfMessageBox.Show($"Auto Hook + MP3 maken voor {songs.Count} songs uit:\n{folder}?", "Hooks voor volledige map", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await BuildAndExportHooksAsync(songs, true);
    }

    async Task<BulkSongEditResult> BuildAndExportHooksAsync(IReadOnlyList<Song> songs, bool autoCreateMarkers, IProgress<int>? progress = null, double maxSeconds = 10, CancellationToken cancellationToken = default)
    {
        var ok = 0; var failed = new List<string>();
        maxSeconds = Math.Clamp(maxSeconds, 1, 10);
        using var hookWork1501 = await BeginHookWork1501Async("Hook MP3's maken", cancellationToken, 0, songs.Count);
        var job1501 = BeginOrResumeHookJobState1501(songs, autoCreateMarkers, maxSeconds, "Hook MP3's maken");
        var startIndex1501 = Math.Clamp(job1501.NextIndex, 0, songs.Count);
        ok = Math.Min(startIndex1501, job1501.CompletedSongs.Count);
        failed.AddRange(job1501.Failures);
        try
        {
            if (startIndex1501 > 0 && AudioStatusText is not null)
                AudioStatusText.Text = $"Hookjob hervat vanaf {startIndex1501 + 1}/{songs.Count} • checkpoint {job1501.UpdatedUtc.ToLocalTime():HH:mm:ss}";

            for (var i = startIndex1501; i < songs.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var song = songs[i];
                var completed = false;
                string? failure = null;
                try
                {
                    // 1.5.02: analyse en render samen in één geïsoleerde worker.
                    await EnsureHookMp3Async(song, maxSeconds, autoCreateMarkers, cancellationToken, forceRender: true);
                    ok++;
                    completed = true;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    failure = $"{song.Display}: {ex.Message}";
                    failed.Add(failure);
                }

                // 1.5.01: checkpoint na ieder item. Bij een native/OS-crash wordt
                // hoogstens het item dat op dat moment bezig was opnieuw uitgevoerd.
                SaveHookJobProgress1501(job1501, i + 1, completed ? song : null, failure);
                progress?.Report((int)Math.Round((i + 1) * 100.0 / Math.Max(1, songs.Count)));
                var memory = MaintainHookMemory1501(i + 1, songs.Count);
                if (AudioStatusText is not null)
                    AudioStatusText.Text = $"Hook MP3 {i + 1}/{songs.Count} • {memory} • checkpoint opgeslagen";
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            }
        }
        finally { Mouse.OverrideCursor = null; }

        // 1.5.01: commit de hookmetadata één keer aan het einde naar het echte project.
        // Als dit mislukt blijft het checkpoint bewust staan zodat niets verloren gaat.
        var projectCommitted1501 = false;
        if (!string.IsNullOrWhiteSpace(_currentProjectPath) && File.Exists(_currentProjectPath))
        {
            try
            {
                SaveProjectToPath(_currentProjectPath, false);
                projectCommitted1501 = true;
            }
            catch (Exception ex)
            {
                AppendPlanningLog($"HOOK PROJECTCOMMIT FOUT: {ex.Message}\n");
            }
        }
        else
        {
            // Een nog niet opgeslagen project kan niet na herstart worden gekoppeld;
            // de gegenereerde bestanden blijven uiteraard wel bestaan.
            projectCommitted1501 = true;
        }
        if (projectCommitted1501) CompleteHookJobState1501();

        DatabaseSongsGrid.Items.Refresh();
        var summary = $"{ok}/{songs.Count} hook-MP3's + companion MMD's klaar in {GetHookExportFolder()} • fade-out max {HookAudioService.CurrentFadeOutSeconds:0.00}s"
            + (!projectCommitted1501 ? " • projectcommit mislukt: herstelcheckpoint blijft bewaard" : "")
            + (failed.Count > 0 ? $". Eerste fout: {failed[0]}" : ".");
        StatusText.Text = summary;
        return new BulkSongEditResult { ChangedSongs = ok, Summary = summary };
    }

    List<(Song Song, double MaxSeconds, string Context)> HookRequirementsForHours(IEnumerable<HourBlock> hours)
    {
        var requirements = new List<(Song Song, double MaxSeconds, string Context)>();
        foreach (var hour in hours)
        {
            var hourTemplate = _hourTemplates.FirstOrDefault(x => x.Name.Equals(hour.TemplateName, StringComparison.OrdinalIgnoreCase));
            if (hourTemplate is null) continue;
            foreach (var element in hourTemplate.Elements.Where(x => x.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)))
            {
                var family = string.IsNullOrWhiteSpace(element.ListName) ? element.Reference : element.ListName;
                if (string.IsNullOrWhiteSpace(family) || family.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase)) family = "Top 50";
                var list = ResolveListEdition(family, hour.HourStart.Date)
                    ?? _rankedLists.FirstOrDefault(x => (x.IsWeeklyChart ? x.ChartName : x.Name).Equals(family, StringComparison.OrdinalIgnoreCase));
                if (list is null || !list.HookOverviewEnabled) continue;
                foreach (var position in HookOverviewPositions(list, Math.Clamp(element.ListPosition, 1, 500)))
                {
                    var entry = list.Entries.FirstOrDefault(x => x.Key == position);
                    var song = entry is null ? null : ResolveRankingEntrySong(entry, true);
                    if (song is not null) requirements.Add((song, Math.Clamp(list.HookMaxSeconds, 1, 10), $"{hour.HourStart:dd/MM HH:00} • {list.EditionLabel} • #{position}"));
                }
            }
        }
        return requirements
            .GroupBy(x => $"{x.Song.Id}|{x.MaxSeconds:0.###}", StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .ToList();
    }

    List<(Song Song, double MaxSeconds, string Context)> HookRequirementsForList(RankedList list)
    {
        var requirements = new List<(Song Song, double MaxSeconds, string Context)>();
        if (!list.HookOverviewEnabled) return requirements;
        foreach (var trigger in ParseHookTriggerPositions(list.HookOverviewTriggerPositionsCsv))
        {
            foreach (var position in HookOverviewPositions(list, trigger))
            {
                var entry = list.Entries.FirstOrDefault(x => x.Key == position);
                var song = entry is null ? null : ResolveRankingEntrySong(entry, true);
                if (song is not null) requirements.Add((song, Math.Clamp(list.HookMaxSeconds, 1, 10), $"{list.EditionLabel} • trigger #{trigger} • hook #{position}"));
            }
        }
        return requirements
            .GroupBy(x => $"{x.Song.Id}|{x.MaxSeconds:0.###}", StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .ToList();
    }

    async Task<int> PrepareHookCacheAsync(IEnumerable<(Song Song, double MaxSeconds, string Context)> source, CancellationToken cancellationToken, string label)
    {
        var requirements = source.ToList();
        var pending = requirements.Where(x =>
        {
            if (!TryGetValidHookMp3(x.Song, x.MaxSeconds, out var prepared)) return true;
            return !File.Exists(prepared + ".mmd");
        }).ToList();
        if (pending.Count == 0) return 0;

        using var hookWork1501 = await BeginHookWork1501Async(label + " • hookcache", cancellationToken, 0, pending.Count);
        var failed = 0;
        for (var i = 0; i < pending.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = pending[i];
            StatusText.Text = $"{label} • hooks voorbereiden {i + 1}/{pending.Count} • {row.Song.Artist} – {row.Song.Title}";
            try
            {
                await EnsureHookMp3Async(row.Song, row.MaxSeconds, true, cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                failed++;
                AppendPlanningLog($"HOOK CACHE FOUT: {row.Context} • {row.Song.Display} • {ex.Message}\n");
            }
            var memory1501 = MaintainHookMemory1501(i + 1, pending.Count);
            HookJobRuntime1501.Update(i + 1, pending.Count, label + " • hookcache");
            StatusText.Text = $"{label} • hooks voorbereiden {i + 1}/{pending.Count} • {memory1501}";
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        }
        StatusText.Text = failed == 0
            ? $"{label} • hookcache klaar ({pending.Count} nieuwe/vernieuwde hooks)."
            : $"{label} • hookcache klaar met {failed} fout(en); ontbrekende hooks verschijnen als zichtbare plannerfout.";
        return failed;
    }

    Task<int> PrepareHookCacheForHoursAsync(IEnumerable<HourBlock> hours, CancellationToken cancellationToken, string label)
        => PrepareHookCacheAsync(HookRequirementsForHours(hours), cancellationToken, label);

    Task<int> PrepareHookCacheForListAsync(RankedList list, CancellationToken cancellationToken, string label)
        => PrepareHookCacheAsync(HookRequirementsForList(list), cancellationToken, label);

    static List<int> ParseHookTriggerPositions(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new List<int>();
        return System.Text.RegularExpressions.Regex.Split(value, @"[^0-9]+")
            .Where(x => int.TryParse(x, out _)).Select(int.Parse).Where(x => x is >= 1 and <= 500).Distinct().ToList();
    }

    IEnumerable<int> HookOverviewPositions(RankedList list, int triggerPosition)
    {
        var count = Math.Clamp(list.HookOverviewCount, 1, 30);
        if (list.HookOverviewDirection.Equals("Komende", StringComparison.OrdinalIgnoreCase))
            return Enumerable.Range(1, count).Select(i => triggerPosition - i).Where(x => x >= 1).ToList();
        // Countdown: vóór #10 zijn #20..#11 de afgelopen tien posities.
        return Enumerable.Range(1, count).Select(i => triggerPosition + count + 1 - i).Where(x => x <= Math.Max(list.ChartSize, list.Entries.Count)).ToList();
    }

    Song? ResolveHookEffectSong(RankedList list)
    {
        if (string.IsNullOrWhiteSpace(list.HookEffectArtist) && string.IsNullOrWhiteSpace(list.HookEffectTitle) && string.IsNullOrWhiteSpace(list.HookEffectFileName)) return null;
        return _songs.FirstOrDefault(x => !string.IsNullOrWhiteSpace(list.HookEffectFileName) && x.FileName.Equals(list.HookEffectFileName, StringComparison.OrdinalIgnoreCase))
            ?? _songs.FirstOrDefault(x => !string.IsNullOrWhiteSpace(list.HookEffectLocalFileName) && ResolveSongAudioPath(x).Equals(list.HookEffectLocalFileName, StringComparison.OrdinalIgnoreCase))
            ?? _songs.FirstOrDefault(x => x.Artist.Equals(list.HookEffectArtist, StringComparison.OrdinalIgnoreCase) && x.Title.Equals(list.HookEffectTitle, StringComparison.OrdinalIgnoreCase));
    }

    List<PlaylistItem> BuildHookOverviewItems(RankedList list, int triggerPosition, DateTime start, string station, bool requireConfiguredTrigger = true)
    {
        var result = new List<PlaylistItem>();
        if (!list.HookOverviewEnabled) return result;
        if (requireConfiguredTrigger && !ParseHookTriggerPositions(list.HookOverviewTriggerPositionsCsv).Contains(triggerPosition)) return result;
        var effect = ResolveHookEffectSong(list);
        var cursor = start;
        var positions = HookOverviewPositions(list, triggerPosition).ToList();
        for (var index = 0; index < positions.Count; index++)
        {
            var position = positions[index];
            var entry = list.Entries.FirstOrDefault(x => x.Key == position);
            var song = entry is null ? null : ResolveRankingEntrySong(entry, true);
            if (song is null) continue;

            if (list.HookNumberJingleBeforeEach && !string.IsNullOrWhiteSpace(list.NumberJingleFolder))
            {
                var number = BuildNumberJingleItem(list, position, cursor, station, out _);
                if (number is not null)
                {
                    number.PlanningContext = "ListHookNumberJingle";
                    number.Source = $"Hitlijst hookoverzicht – nummer #{position}";
                    number.Notes += $" • HookOverview=true • HookTrigger={triggerPosition} • RankedListId={list.Id}";
                    number.Locked = true;
                    result.Add(number);
                    cursor = cursor.AddSeconds(RankingEffectiveSeconds(number));
                }
            }

            try
            {
                var file = GetPreparedHookMp3OrThrow(song, list.HookMaxSeconds);
                var range = HookAudioService.ReadHookRange(song, list.HookMaxSeconds);
                var duration = range.HasValue ? Math.Clamp(range.Value.Out - range.Value.In, 0.25, 10) : Math.Clamp(list.HookMaxSeconds, 0.25, 10);
                var hook = new PlaylistItem
                {
                    Start = cursor,
                    Type = "Hook",
                    Artist = song.Artist,
                    Title = $"Hook #{position} • {song.Title}",
                    Category = "Hitlijst hookoverzicht",
                    Station = station,
                    Source = $"Hitlijst hookoverzicht – {list.EditionLabel}",
                    FileName = file,
                    Duration = TimeSpan.FromSeconds(duration),
                    // 1.4.73: Start Next staat iets vóór de fysieke fade voor een strakkere segue.
                    // FadeOutSeconds plaatst daarnaast een mAirList Fade Out op Hook Fade als
                    // fail-safe wanneer een File/TPI-import de Start Next-marker niet overneemt.
                    StartNextOffsetSeconds = Math.Clamp(HookAudioService.ResolveStartNextSeconds(song, range?.In ?? 0, range?.Out ?? duration), 0, duration),
                    FadeOutSeconds = Math.Max(0, duration - Math.Clamp(HookAudioService.ResolveFadeStartSeconds(song, range?.In ?? 0, range?.Out ?? duration), 0, duration)),
                    GainDb = song.LoudnessNormalizationGainDb ?? song.GainDb,
                    Locked = true,
                    IsListItem = true,
                    ListName = list.IsWeeklyChart ? list.ChartName : list.Name,
                    ListKey = position,
                    ListOrder = entry?.Order,
                    PlanningContext = "ListHookClip",
                    Notes = $"HookOverview=true • HookTrigger={triggerPosition} • RankedListId={list.Id} • SourceSongId={song.Id} • HookMax={list.HookMaxSeconds:0.##}"
                };
                result.Add(hook);
                cursor = cursor.AddSeconds(duration);
            }
            catch (Exception ex)
            {
                result.Add(new PlaylistItem
                {
                    Start = cursor, Type = "FOUT", Title = $"Hook #{position} kon niet worden gemaakt", Category = "Hookoverzicht",
                    Station = station, Source = "Hookoverzicht", Duration = TimeSpan.Zero, Locked = true,
                    IsPlanningError = true, ErrorReason = ex.Message, ErrorLocation = $"{list.EditionLabel} • hook #{position}", PlanningContext = "ListHookClip"
                });
            }

            if (effect is not null && index < positions.Count - 1)
            {
                var effectFile = ResolveSongAudioPath(effect);
                if (!string.IsNullOrWhiteSpace(effectFile))
                {
                    var fx = new PlaylistItem
                    {
                        SongId = effect.Id, Start = cursor, Type = "Jingle", Artist = effect.Artist, Title = effect.Title,
                        Category = effect.Category, Station = station, Source = "Hitlijst hookoverzicht – effect",
                        FileName = effectFile, Duration = effect.Duration, Locked = true, PlanningContext = "ListHookEffect",
                        Notes = $"HookOverview=true • HookTrigger={triggerPosition} • RankedListId={list.Id}"
                    };
                    result.Add(fx);
                    cursor = cursor.AddSeconds(RankingEffectiveSeconds(fx));
                }
            }
        }
        return result;
    }

    static bool IsHookOverviewItem(PlaylistItem item)
        => item.PlanningContext is "ListHookClip" or "ListHookEffect" or "ListHookNumberJingle"
           || item.Notes.Contains("HookOverview=true", StringComparison.OrdinalIgnoreCase);

    void AddHookOverviewToHour(HourBlock hour, RankedList list, int triggerPosition, ref DateTime cursor, bool requireConfiguredTrigger = true)
    {
        foreach (var item in BuildHookOverviewItems(list, triggerPosition, cursor, hour.Station, requireConfiguredTrigger))
        {
            item.Start = cursor;
            hour.Items.Add(item);
            cursor = cursor.AddSeconds(RankingEffectiveSeconds(item));
        }
    }

    void AddHookOverviewTemplateElement(HourBlock hour, HourTemplateElement element, ref DateTime cursor)
    {
        var family = string.IsNullOrWhiteSpace(element.ListName) ? element.Reference : element.ListName;
        var list = ResolveListEdition(family, cursor.Date) ?? _rankedLists.FirstOrDefault(x => x.Name.Equals(family, StringComparison.OrdinalIgnoreCase));
        if (list is null)
        {
            hour.Items.Add(new PlaylistItem { Start = cursor, Type = "FOUT", Title = $"Hookoverzicht: lijst '{family}' ontbreekt", IsPlanningError = true, ErrorReason = "Geen lijsteditie voor deze datum.", Duration = TimeSpan.Zero, Locked = true });
            return;
        }
        // Een expliciet Hookoverzicht-element in een uurtemplate IS zelf de trigger.
        // De automatische trigger-CSV blijft alleen relevant voor de directe lijstplanner.
        AddHookOverviewToHour(hour, list, Math.Clamp(element.ListPosition, 1, 500), ref cursor, false);
    }

    void SaveHookOverviewSettingsFromUi()
    {
        if (_activeRankedList is null || HookOverviewEnabledCheck is null) return;
        _activeRankedList.HookOverviewEnabled = HookOverviewEnabledCheck.IsChecked == true;
        _activeRankedList.HookOverviewTriggerPositionsCsv = HookOverviewTriggersEdit.Text.Trim();
        _activeRankedList.HookOverviewCount = int.TryParse(HookOverviewCountEdit.Text, out var c) ? Math.Clamp(c, 1, 30) : 10;
        _activeRankedList.HookOverviewDirection = (HookOverviewDirectionBox.SelectedItem as ComboBoxItem)?.Content?.ToString()?.StartsWith("Komende", StringComparison.OrdinalIgnoreCase) == true ? "Komende" : "Afgelopen";
        _activeRankedList.HookMaxSeconds = double.TryParse(HookMaxSecondsEdit.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) ? Math.Clamp(s, 1, 10) : 10;
        _activeRankedList.HookNumberJingleBeforeEach = HookNumberJingleCheck.IsChecked != false;
    }

    void LoadHookOverviewSettingsToUi()
    {
        if (HookOverviewEnabledCheck is null) return;
        var list = _activeRankedList;
        HookOverviewEnabledCheck.IsChecked = list?.HookOverviewEnabled == true;
        HookOverviewTriggersEdit.Text = list?.HookOverviewTriggerPositionsCsv ?? "10";
        HookOverviewCountEdit.Text = Math.Clamp(list?.HookOverviewCount ?? 10, 1, 30).ToString();
        HookMaxSecondsEdit.Text = Math.Clamp(list?.HookMaxSeconds ?? 10, 1, 10).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        HookNumberJingleCheck.IsChecked = list?.HookNumberJingleBeforeEach != false;
        HookOverviewDirectionBox.SelectedIndex = list?.HookOverviewDirection.Equals("Komende", StringComparison.OrdinalIgnoreCase) == true ? 1 : 0;
        UpdateHookEffectText();
    }

    void SaveHookOverviewSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) return;
        SaveHookOverviewSettingsFromUi();
        RankingStatusText.Text = $"Hookoverzicht opgeslagen voor {_activeRankedList.EditionLabel}: triggers {_activeRankedList.HookOverviewTriggerPositionsCsv}, {_activeRankedList.HookOverviewCount} hooks, richting {_activeRankedList.HookOverviewDirection}, max {_activeRankedList.HookMaxSeconds:0.#} sec.";
    }

    void UseSelectedRankingSongAsHookEffect_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null || RankingFolderSongsList.SelectedItem is not Song song)
        { RankingStatusText.Text = "Selecteer rechts eerst een jingle/effect uit de bibliotheekmap."; return; }
        _activeRankedList.HookEffectArtist = song.Artist;
        _activeRankedList.HookEffectTitle = song.Title;
        _activeRankedList.HookEffectFileName = song.FileName;
        _activeRankedList.HookEffectLocalFileName = ResolveSongAudioPath(song);
        UpdateHookEffectText();
    }

    void ClearHookEffect_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) return;
        _activeRankedList.HookEffectArtist = _activeRankedList.HookEffectTitle = _activeRankedList.HookEffectFileName = _activeRankedList.HookEffectLocalFileName = "";
        UpdateHookEffectText();
    }

    void UpdateHookEffectText()
    {
        if (HookEffectText is null) return;
        var effect = _activeRankedList is null ? null : ResolveHookEffectSong(_activeRankedList);
        HookEffectText.Text = effect is null ? "Effect tussen hooks: geen" : $"Effect tussen hooks: {effect.Artist} – {effect.Title}";
    }

    async void GenerateHooksForActiveList_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) return;
        SaveHookOverviewSettingsFromUi();
        var songs = _activeRankedList.Entries.Select(x => ResolveRankingEntrySong(x, true)).Where(x => x is not null).Cast<Song>().Distinct().ToList();
        if (songs.Count == 0) { RankingStatusText.Text = "Deze lijst bevat nog geen gekoppelde songs."; return; }
        var result = await BuildAndExportHooksAsync(songs, true, null, _activeRankedList.HookMaxSeconds);
        RankingStatusText.Text = result.Summary;
    }

    void PreviewHookOverview_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null) return;
        SaveHookOverviewSettingsFromUi();
        var trigger = ParseHookTriggerPositions(_activeRankedList.HookOverviewTriggerPositionsCsv).FirstOrDefault();
        if (trigger <= 0) { RankingStatusText.Text = "Vul minstens één geldige overzichtspositie in, bv. 10."; return; }
        var positions = HookOverviewPositions(_activeRankedList, trigger).ToList();
        RankingStatusText.Text = _activeRankedList.HookOverviewDirection == "Komende"
            ? $"Voor #{trigger}: komende hooks {string.Join(", ", positions.Select(x => "#" + x))}. Elk met nummerjingle; effect tussen hooks indien gekozen."
            : $"Voor #{trigger}: afgelopen hooks {string.Join(", ", positions.Select(x => "#" + x))}. Elk met nummerjingle; effect tussen hooks indien gekozen.";
    }

    void EnsureNumberJinglesImmediatelyBeforeListSongs(HourBlock hour)
    {
        var ordered = hour.Items.OrderBy(x => x.Start).ToList();
        var moved = false;
        foreach (var jingle in ordered.Where(x => x.PlanningContext.Equals("ListNumberJingle", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            if (!jingle.ListKey.HasValue) continue;
            var song = ordered.FirstOrDefault(x => !ReferenceEquals(x, jingle) && x.IsListItem && x.ListKey == jingle.ListKey && (x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase) || x.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase)));
            if (song is null) continue;
            var ji = ordered.IndexOf(jingle); var si = ordered.IndexOf(song);
            if (ji == si - 1) continue;
            ordered.Remove(jingle);
            si = ordered.IndexOf(song);
            ordered.Insert(Math.Max(0, si), jingle);
            moved = true;
        }
        if (moved) ReflowManualHour(hour, ordered);
    }

    void AppendRankedListPairToHour(HourBlock hour, RankedList list, RankedListEntry row)
    {
        var song = ResolveRankingEntrySong(row, true);
        if (song is null) return;
        var ordered = hour.Items.OrderBy(x => x.Start).ToList();
        var boundaryIndex = ordered.FindIndex(x => x.Locked && x.Start >= hour.HourStart.AddMinutes(hour.BoundaryMinute));
        if (boundaryIndex < 0) boundaryIndex = ordered.Count;
        var cursor = boundaryIndex > 0 ? ordered[boundaryIndex - 1].Start.AddSeconds(RankingEffectiveSeconds(ordered[boundaryIndex - 1])) : hour.HourStart;

        var additions = new List<PlaylistItem>();
        if (list.HookOverviewEnabled && ParseHookTriggerPositions(list.HookOverviewTriggerPositionsCsv).Contains(row.Key))
            additions.AddRange(BuildHookOverviewItems(list, row.Key, cursor, hour.Station));
        cursor = additions.Count == 0 ? cursor : additions.Last().Start.AddSeconds(RankingEffectiveSeconds(additions.Last()));
        if (!string.IsNullOrWhiteSpace(list.NumberJingleFolder))
        {
            var number = BuildNumberJingleItem(list, row.Key, cursor, hour.Station, out _);
            if (number is not null) { additions.Add(number); cursor = cursor.AddSeconds(RankingEffectiveSeconds(number)); }
        }
        additions.Add(new PlaylistItem
        {
            SongId = song.Id, Start = cursor, Type = "Muziek", Artist = song.Artist, Title = song.Title, FileName = ResolveSongAudioPath(song),
            Category = song.Category, Station = hour.Station, Source = "Excel-lijst", Duration = song.Duration, Locked = false, IsListItem = true,
            ListName = list.IsWeeklyChart ? list.ChartName : list.Name, ListKey = row.Key, ListOrder = row.Order, PlanningContext = "ListPosition", Notes = row.Notes ?? ""
        });
        ordered.InsertRange(boundaryIndex, additions);
        ReflowManualHour(hour, ordered);
        EnsureNumberJinglesImmediatelyBeforeListSongs(hour);
    }

    void UpdateHourElementEditorPresentation(HourTemplateElement? element)
    {
        if (HourMusicSourceLabel is null || HourReferenceLabel is null || HourNumberLabel is null || HourElementHelpText is null) return;
        var type = element?.Type ?? "";
        var isMusic = type.Equals("Muziekblok", StringComparison.OrdinalIgnoreCase);
        var isList = type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase);
        var isHook = type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase);
        var isComingUp = type.Equals("Coming up hook", StringComparison.OrdinalIgnoreCase);
        var usesNumber = isMusic || isList || isHook || isComingUp;

        HourMusicSourceLabel.Visibility = isMusic ? Visibility.Visible : Visibility.Collapsed;
        HourMusicSourceBox.Visibility = isMusic ? Visibility.Visible : Visibility.Collapsed;
        HourMusicBlockNumberBox.Visibility = usesNumber ? Visibility.Visible : Visibility.Collapsed;

        HourReferenceLabel.Text = isHook
            ? "Lijst / hitlijst (editie volgt werkdatum)"
            : isList
                ? "Lijst / hitlijst"
                : isComingUp
                    ? "Welke toekomstige song teasen?"
                    : type.Equals("Random uit map", StringComparison.OrdinalIgnoreCase)
                        ? "Bibliotheekmap"
                        : type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
                            ? "Advertentieblok"
                            : IsExternalTemplateElementType1504(type)
                                ? "Externe bron / showprofiel"
                                : type is "Specifiek item" or "Jingle" or "Promo" or "Voicetrack" or "Nieuws"
                                    ? "Bibliotheekitem"
                                    : "Muziektemplate / map / lijst / advertentieblok / specifiek item";

        HourNumberLabel.Text = isHook
            ? "Overzicht vóór #"
            : isList
                ? "Lijstpositie #"
                : isComingUp
                    ? "Max. hookduur"
                    : isMusic
                        ? "Muziekblok"
                        : "";

        HourElementHelpText.Text = isHook
            ? "Hookoverzicht: kies de lijstfamilie en de positie vóór welke het overzicht moet komen. De inhoud van het overzicht (aantal hooks, richting, maximale duur, nummerjingles en effect) wordt per lijsteditie opgeslagen. Een expliciet Hookoverzicht-element gebruikt zijn eigen positie als trigger; de automatische triggerposities gelden daarnaast voor de directe lijstplanner."
            : isComingUp
                ? "Coming up hook: Rotation One reserveert hier ruimte, plant eerst het volledige uur en zoekt daarna de echte toekomstige muzieksong. Kies bijvoorbeeld 'Eerste song na volgende reclame'. Ontbrekende hooks worden buiten de zware plannerlus voorbereid en daarna in deze positie ingevuld. De bestaande hookcache/MMD wordt hergebruikt."
                : IsExternalTemplateElementType1504(type)
                    ? "Shows & externe items: kies een profiel uit de centrale externe bibliotheek. Nieuws mag als dynamische bron worden gepland vóór het actuele bestand bestaat. Een opgenomen show kiest automatisch de DJ voor deze weekdag/weekrotatie. Rotation One reserveert de ingestelde duur en schrijft bij export een Playout One-manifest zodat de echte bron vlak voor uitzending opnieuw kan worden gecontroleerd."
                    : "Bij 'Standaard muziektemplate uit toewijzingsrooster' blijft alleen het bloknummer vaststaan. De matrix kiest per station, dag en uur automatisch het juiste muzieksjabloon. 'Random uit map' kiest bij iedere planning één song uit exact de geselecteerde bibliotheekmap. Een Lijstpositie bewaart de algemene lijstnaam en positie. Advertising blijft strikt B1→blok 1, B2→blok 2, enzovoort.";
    }

    RankedList? ResolveHourHookSettingsList(HourTemplateElement element)
    {
        var family = string.IsNullOrWhiteSpace(element.ListName) ? element.Reference : element.ListName;
        family = string.IsNullOrWhiteSpace(family) || family.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase) ? "Top 50" : family.Trim();

        var exact = ResolveListEdition(family, PlanningDate.Date);
        if (exact is not null) return exact;

        if (_activeRankedList is not null)
        {
            var activeFamily = _activeRankedList.IsWeeklyChart ? _activeRankedList.ChartName : _activeRankedList.Name;
            if (activeFamily.Equals(family, StringComparison.OrdinalIgnoreCase)) return _activeRankedList;
        }

        return _rankedLists
            .Where(x => x.IsWeeklyChart
                ? x.ChartName.Equals(family, StringComparison.OrdinalIgnoreCase)
                : x.Name.Equals(family, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.IsWeeklyChart ? x.ChartYear : 0)
            .ThenByDescending(x => x.IsWeeklyChart ? x.ChartWeek : 0)
            .ThenByDescending(x => x.ImportedAt)
            .FirstOrDefault();
    }

    void RefreshHourHookOverviewEditor(HourTemplateElement? element)
    {
        if (HourHookOverviewPanel is null) return;
        var isHook = element is not null && element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase);
        HourHookOverviewPanel.Visibility = isHook ? Visibility.Visible : Visibility.Collapsed;
        if (!isHook || element is null) return;

        var list = ResolveHourHookSettingsList(element);
        var controlsEnabled = list is not null;
        HourHookEnabledCheck.IsEnabled = controlsEnabled;
        HourHookTriggersEdit.IsEnabled = controlsEnabled;
        HourHookCountEdit.IsEnabled = controlsEnabled;
        HourHookDirectionBox.IsEnabled = controlsEnabled;
        HourHookMaxSecondsEdit.IsEnabled = controlsEnabled;
        HourHookNumberJingleCheck.IsEnabled = controlsEnabled;
        HourHookNumberJingleFolderEdit.IsEnabled = controlsEnabled;

        if (list is null)
        {
            HourHookEnabledCheck.IsChecked = false;
            HourHookTriggersEdit.Text = "";
            HourHookCountEdit.Text = "10";
            HourHookDirectionBox.SelectedIndex = 0;
            HourHookMaxSecondsEdit.Text = "10";
            HourHookNumberJingleCheck.IsChecked = true;
            HourHookNumberJingleFolderEdit.Text = "";
            HourHookEffectSummaryText.Text = "Effect tussen hooks: geen lijsteditie beschikbaar";
            HourHookSequencePreviewText.Text = "Geen hookvolgorde beschikbaar zolang de lijsteditie ontbreekt.";
            HourHookResolvedEditionText.Text = $"Geen editie gevonden voor '{element.ListName}' op werkdatum {PlanningDate:dd/MM/yyyy}. Maak/importeer eerst de juiste lijsteditie.";
            return;
        }

        HourHookEnabledCheck.IsChecked = list.HookOverviewEnabled;
        HourHookTriggersEdit.Text = list.HookOverviewTriggerPositionsCsv ?? "";
        HourHookCountEdit.Text = Math.Clamp(list.HookOverviewCount, 1, 30).ToString();
        HourHookDirectionBox.SelectedIndex = list.HookOverviewDirection.Equals("Komende", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        HourHookMaxSecondsEdit.Text = Math.Clamp(list.HookMaxSeconds, 1, 10).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        HourHookNumberJingleCheck.IsChecked = list.HookNumberJingleBeforeEach;
        HourHookNumberJingleFolderEdit.Text = list.NumberJingleFolder ?? "";

        var effect = ResolveHookEffectSong(list);
        HourHookEffectSummaryText.Text = effect is null
            ? "Effect tussen hooks: geen"
            : $"Effect tussen hooks: {effect.Artist} – {effect.Title}";

        var previewPositions = HookOverviewPositions(list, Math.Clamp(element.ListPosition, 1, 500)).ToList();
        var includeNumbersInPreview = list.HookNumberJingleBeforeEach && !string.IsNullOrWhiteSpace(list.NumberJingleFolder);
        var previewParts = previewPositions
            .Select(position => (includeNumbersInPreview ? $"Nummer {position} → " : "") + $"Hook #{position}")
            .ToList();
        var joiner = effect is null ? " → " : " → effect → ";
        HourHookSequencePreviewText.Text = previewParts.Count == 0
            ? $"Voor #{Math.Clamp(element.ListPosition, 1, 500)} zijn met deze richting geen geldige hookposities beschikbaar."
            : $"Voor #{Math.Clamp(element.ListPosition, 1, 500)}: {string.Join(joiner, previewParts)}";

        var resolvedFamily = string.IsNullOrWhiteSpace(element.ListName) ? element.Reference : element.ListName;
        resolvedFamily = string.IsNullOrWhiteSpace(resolvedFamily) || resolvedFamily.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase) ? "Top 50" : resolvedFamily.Trim();
        var exact = ResolveListEdition(resolvedFamily, PlanningDate.Date);
        var editionMode = ReferenceEquals(exact, list)
            ? $"editie voor werkdatum {PlanningDate:dd/MM/yyyy}"
            : $"nieuwste beschikbare editie (voor werkdatum {PlanningDate:dd/MM/yyyy} is geen exacte editie geladen)";
        var jingleFolder = string.IsNullOrWhiteSpace(list.NumberJingleFolder) ? "geen nummerjinglemap" : $"nummerjingles: {list.NumberJingleFolder}";
        HourHookResolvedEditionText.Text = $"{list.EditionLabel} • {editionMode} • {jingleFolder}";
    }

    void SaveHourHookListSettings_Click(object sender, RoutedEventArgs e)
    {
        if (HourElementsGrid.SelectedItem is not HourTemplateElement element || !element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
            return;

        var list = ResolveHourHookSettingsList(element);
        if (list is null)
        {
            WpfMessageBox.Show("Voor deze lijst is geen editie beschikbaar. Maak of importeer eerst de juiste lijsteditie.", "Hookoverzicht", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var count = int.TryParse(HourHookCountEdit.Text.Trim(), out var parsedCount) ? Math.Clamp(parsedCount, 1, 30) : 10;
        var maxSeconds = double.TryParse(
            HourHookMaxSecondsEdit.Text.Trim().Replace(',', '.'),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsedSeconds)
            ? Math.Clamp(parsedSeconds, 1, 10)
            : 10;

        list.HookOverviewEnabled = HourHookEnabledCheck.IsChecked == true;
        list.HookOverviewTriggerPositionsCsv = HourHookTriggersEdit.Text.Trim();
        list.HookOverviewCount = count;
        list.HookOverviewDirection = (HourHookDirectionBox.SelectedItem as ComboBoxItem)?.Content?.ToString()?.StartsWith("Komende", StringComparison.OrdinalIgnoreCase) == true
            ? "Komende"
            : "Afgelopen";
        list.HookMaxSeconds = maxSeconds;
        list.HookNumberJingleBeforeEach = HourHookNumberJingleCheck.IsChecked != false;
        list.NumberJingleFolder = HourHookNumberJingleFolderEdit.Text.Trim();

        if (ReferenceEquals(_activeRankedList, list))
        {
            ChartJingleFolderEdit.Text = list.NumberJingleFolder;
            LoadHookOverviewSettingsToUi();
        }
        RankingListsList.Items.Refresh();
        RefreshHourHookOverviewEditor(element);
        StatusText.Text = $"Hookinstellingen opgeslagen voor {list.EditionLabel}: {count} hooks, {list.HookOverviewDirection}, max. {maxSeconds:0.##} sec.";
    }

    async void GenerateHourHookListMp3s_Click(object sender, RoutedEventArgs e)
    {
        if (HourElementsGrid.SelectedItem is not HourTemplateElement element || !element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
            return;

        var list = ResolveHourHookSettingsList(element);
        if (list is null)
        {
            WpfMessageBox.Show("Voor deze lijst is geen editie beschikbaar. Maak of importeer eerst de juiste lijsteditie.", "Hookoverzicht", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // Neem eerst de zichtbare waarden over zodat de gegenereerde MP3's dezelfde maxduur gebruiken.
        SaveHourHookListSettings_Click(sender, e);
        var songs = list.Entries
            .Select(x => ResolveRankingEntrySong(x, true))
            .Where(x => x is not null)
            .Cast<Song>()
            .Distinct()
            .ToList();
        if (songs.Count == 0)
        {
            WpfMessageBox.Show("Deze lijsteditie bevat nog geen gekoppelde songs.", "Hookoverzicht", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = await BuildAndExportHooksAsync(songs, true, null, list.HookMaxSeconds);
        StatusText.Text = $"{list.EditionLabel} • {result.Summary}";
        RefreshHourHookOverviewEditor(element);
    }

    void OpenHourHookListSettings_Click(object sender, RoutedEventArgs e)
    {
        if (HourElementsGrid.SelectedItem is not HourTemplateElement element || !element.Type.Equals("Hookoverzicht", StringComparison.OrdinalIgnoreCase))
            return;

        var list = ResolveHourHookSettingsList(element);
        MainTabs.SelectedItem = ListsTab;
        if (list is null)
        {
            RankingStatusText.Text = $"Geen lijsteditie gevonden voor '{element.ListName}' op {PlanningDate:dd/MM/yyyy}. Maak of importeer eerst de juiste editie.";
            return;
        }

        RankingListsList.SelectedItem = list;
        RankingListsList.ScrollIntoView(list);
        HookOverviewSettingsExpander.IsExpanded = true;
        HookOverviewSettingsExpander.BringIntoView();
        LoadHookOverviewSettingsToUi();
        RankingStatusText.Text = $"Hookinstellingen geopend voor {list.EditionLabel}.";
    }

}

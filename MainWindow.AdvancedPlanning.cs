using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Collections.ObjectModel;
using System.Text;
using System.Xml.Linq;
using System.Text.Json;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WinForms = System.Windows.Forms;
using WpfMessageBox = System.Windows.MessageBox;
using IOPath = System.IO.Path;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ObservableCollection<RotationAnalysisRow> _rotationAnalysisRows = new();
    readonly ObservableCollection<RotationAnalysisRow> _turnoverRows = new();
    readonly ObservableCollection<ScheduleAlternativeRow> _scheduleAlternativeRows = new();
    readonly ObservableCollection<ConflictRow> _conflictRows = new();
    readonly ObservableCollection<PlaylistVersionInfo> _playlistVersions = new();
    CancellationTokenSource? _rankingImportCts;
    readonly DispatcherTimer _advancedBackupTimer = new() { Interval = TimeSpan.FromMinutes(10) };

    void InitializeAdvancedPlanning()
    {
        if (RotationAnalyzerGrid is not null) RotationAnalyzerGrid.ItemsSource = _rotationAnalysisRows;
        if (TurnoverDashboardGrid is not null) TurnoverDashboardGrid.ItemsSource = _turnoverRows;
        if (ScheduleAlternativesGrid is not null) ScheduleAlternativesGrid.ItemsSource = _scheduleAlternativeRows;
        if (ConflictSolverGrid is not null) ConflictSolverGrid.ItemsSource = _conflictRows;
        if (PlaylistVersionsGrid is not null) PlaylistVersionsGrid.ItemsSource = _playlistVersions;
        if (RotationHorizonBox is not null) RotationHorizonBox.SelectedIndex = 0;
        if (BackupFolderEdit is not null && string.IsNullOrWhiteSpace(BackupFolderEdit.Text))
            BackupFolderEdit.Text = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VersuzMusicPlanner", "Backups");
        _advancedBackupTimer.Tick += (_, _) =>
        {
            try
            {
                // 1.5.01: geen grote projectbackup midden in een hookanalyse/render.
                // De hookjob bewaart zijn eigen kleine checkpoint na ieder item.
                if (IsHookWorkActive1501) return;
                if (_songs.Count > 0 && BackupFolderEdit is not null && !string.IsNullOrWhiteSpace(BackupFolderEdit.Text))
                    CreateAutomaticBackup(BackupFolderEdit.Text, false);
            }
            catch { }
        };
        _advancedBackupTimer.Start();
    }

    IEnumerable<HourBlock> GetVisiblePlannedHours()
    {
        if (_periodPlans.Count > 0)
            return _periodPlans.OrderBy(x => x.Key).SelectMany(x => x.Value);
        return _hours;
    }

    void AnalyzeRotation_Click(object sender, RoutedEventArgs e)
    {
        var days = int.TryParse((RotationHorizonBox.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var d) ? d : 7;
        _rotationAnalysisRows.Clear();
        var planned = GetVisiblePlannedHours().SelectMany(h => h.Items).Where(i => i.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase)).ToList();
        var categories = _songs.Where(s => s.Active).GroupBy(s => string.IsNullOrWhiteSpace(s.Category) ? "Onbekend" : s.Category);
        foreach (var g in categories.OrderBy(x => x.Key))
        {
            var songs = g.Count();
            var historicalSlots = planned.Count(x => x.Category.Equals(g.Key, StringComparison.OrdinalIgnoreCase));
            var slots = historicalSlots > 0 ? historicalSlots : Math.Max(1, (int)Math.Round(days * 24.0 * songs / Math.Max(1, _songs.Count(s => s.Active)) * 12));
            var average = songs == 0 || slots == 0 ? 0 : days * 24.0 * songs / slots;
            var min = average <= 0 ? 0 : average * .72;
            var max = average <= 0 ? 0 : average * 1.35;
            var target = g.Average(s => Math.Max(1, s.TargetRotationMinutes)) / 60.0;
            var risk = average <= 0 ? "Geen exposure" : average < target * .7 ? "Overrotatie" : average > target * 1.45 ? "Onderrotatie" : "Gezond";
            _rotationAnalysisRows.Add(new RotationAnalysisRow { Category = g.Key, Songs = songs, PlannedSlots = slots, AverageHours = average, MinimumHours = min, MaximumHours = max, Risk = risk });
        }
        RotationAnalyzerStatus.Text = $"Voorspelling voor {days} dagen • {_rotationAnalysisRows.Count} categorieën • gebaseerd op actieve songs, doelrotatie en bestaande planning.";
    }

    void RefreshTurnoverDashboard_Click(object sender, RoutedEventArgs e)
    {
        _turnoverRows.Clear();
        var all = GetVisiblePlannedHours().SelectMany(h => h.Items)
            .Where(i => i.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.Start).ToList();
        foreach (var g in all.GroupBy(i => string.IsNullOrWhiteSpace(i.Category) ? "Onbekend" : i.Category).OrderBy(x => x.Key))
        {
            var diffs = g.OrderBy(x => x.Start).Zip(g.OrderBy(x => x.Start).Skip(1), (a, b) => (b.Start - a.Start).TotalHours).Where(x => x >= 0).ToList();
            _turnoverRows.Add(new RotationAnalysisRow
            {
                Category = g.Key,
                Songs = g.Where(x => x.SongId.HasValue).Select(x => x.SongId!.Value).Distinct().Count(),
                PlannedSlots = g.Count(),
                AverageHours = diffs.Count == 0 ? 0 : diffs.Average(),
                MinimumHours = diffs.Count == 0 ? 0 : diffs.Min(),
                MaximumHours = diffs.Count == 0 ? 0 : diffs.Max(),
                Risk = diffs.Count == 0 ? "Onvoldoende data" : "Gemeten"
            });
        }
        TurnoverStatusText.Text = $"{all.Count} muziekitems onderzocht over {GetVisiblePlannedHours().Select(h => h.HourStart.Date).Distinct().Count()} dag(en).";
    }

    void FindScheduleAlternatives_Click(object sender, RoutedEventArgs e)
    {
        _scheduleAlternativeRows.Clear();
        if (PlaylistGrid.SelectedItem is not PlaylistItem current || !current.SongId.HasValue)
        {
            ScheduleEditorStatus.Text = "Selecteer eerst een song in Playlists.";
            return;
        }
        var when = current.Start;
        var currentSong = _songs.FirstOrDefault(s => s.Id == current.SongId.Value);
        foreach (var song in _songs.Where(s => s.Active && s.Id != current.SongId.Value)
                     .Where(s => string.IsNullOrWhiteSpace(current.Category) || s.Category.Equals(current.Category, StringComparison.OrdinalIgnoreCase))
                     .Take(5000))
        {
            var reasons = new List<string>();
            double score = 100;
            var last = song.Occurrences.Where(o => o.When <= when).OrderByDescending(o => o.When).FirstOrDefault();
            if (last is not null)
            {
                var rest = (when - last.When).TotalMinutes;
                if (rest < Math.Max(30, song.TargetRotationMinutes * .5)) { score -= 55; reasons.Add($"te recent ({rest:0} min)"); }
                else reasons.Add($"rust {rest:0} min");
            }
            if (currentSong is not null)
            {
                score -= Math.Abs(song.Energy - currentSong.Energy) * 4;
                if (ArtistIdentityService.Overlaps(song.Artist, currentSong.Artist)) { score -= 70; reasons.Add("zelfde artiest/deelnemer"); }
                if (song.Duration > current.Duration + TimeSpan.FromSeconds(45)) { score -= 12; reasons.Add("duurder dan positie"); }
            }
            score += Math.Min(18, song.Priority / 6.0);
            var decision = score >= 80 ? "Sterke vervanger" : score >= 60 ? "Mogelijk" : "Afgewezen";
            _scheduleAlternativeRows.Add(new ScheduleAlternativeRow { SongId = song.Id, Artist = song.Artist, Title = song.Title, Category = song.Category, Score = Math.Round(score, 1), Decision = decision, Reasons = string.Join(" • ", reasons) });
        }
        var ordered = _scheduleAlternativeRows.OrderByDescending(x => x.Score).Take(100).ToList();
        _scheduleAlternativeRows.Clear(); foreach (var row in ordered) _scheduleAlternativeRows.Add(row);
        ScheduleEditorStatus.Text = $"{_scheduleAlternativeRows.Count} beste alternatieven voor {current.Artist} – {current.Title}.";
    }

    void ApplyScheduleAlternative_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistGrid.SelectedItem is not PlaylistItem current || ScheduleAlternativesGrid.SelectedItem is not ScheduleAlternativeRow row) return;
        var song = _songs.FirstOrDefault(s => s.Id == row.SongId); if (song is null) return;
        current.SongId = song.Id; current.Artist = song.Artist; current.Title = song.Title; current.Category = song.Category; current.Duration = song.Duration;
        PlaylistGrid.Items.Refresh();
        ScheduleEditorStatus.Text = $"Vervangen door {song.Artist} – {song.Title}. Controleer daarna conflicten.";
    }

    void ScanConflicts_Click(object sender, RoutedEventArgs e)
    {
        _conflictRows.Clear();
        var items = GetVisiblePlannedHours().SelectMany(h => h.Items).OrderBy(i => i.Start).ToList();
        var songs = items.Where(i => i.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var group in songs.GroupBy(i => i.SongId ?? -1))
        {
            var ordered = group.OrderBy(i => i.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                var diff = ordered[i].Start - ordered[i - 1].Start;
                if (diff.TotalMinutes < 120)
                    _conflictRows.Add(new ConflictRow { When = ordered[i].Start, Severity = "Fout", Rule = "Titelafstand", Item = $"{ordered[i].Artist} – {ordered[i].Title}", Problem = $"slechts {diff.TotalMinutes:0} minuten rust", Suggestion = "Vervang door een hoog scorend alternatief uit dezelfde categorie." });
            }
        }
        foreach (var group in songs.GroupBy(i => i.Artist.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => !string.IsNullOrWhiteSpace(g.Key)))
        {
            var ordered = group.OrderBy(i => i.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                var diff = ordered[i].Start - ordered[i - 1].Start;
                if (diff.TotalMinutes < 90)
                    _conflictRows.Add(new ConflictRow { When = ordered[i].Start, Severity = "Waarschuwing", Rule = "Artiestafstand", Item = ordered[i].Artist, Problem = $"slechts {diff.TotalMinutes:0} minuten artiestenrust", Suggestion = "Gebruik schedule editor om dit item te vervangen." });
            }
        }
        foreach (var h in GetVisiblePlannedHours())
        {
            var ordered = h.Items.OrderBy(i => i.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
                if (ordered[i].Start < ordered[i - 1].Start)
                    _conflictRows.Add(new ConflictRow { When = ordered[i].Start, Severity = "Fout", Rule = "Timing", Item = ordered[i].Title, Problem = "playlistvolgorde en starttijd spreken elkaar tegen", Suggestion = "Herbereken starttijden of vergrendel vaste ankers." });
        }
        ConflictStatusText.Text = $"{_conflictRows.Count} conflicten gevonden. Dubbelklik een regel om naar de datum te springen.";
    }

    void AutoSolveConflicts_Click(object sender, RoutedEventArgs e)
    {
        var solved = 0;
        foreach (var conflict in _conflictRows.Where(c => !c.Fixed && c.Rule == "Titelafstand").ToList())
        {
            var hour = GetVisiblePlannedHours().FirstOrDefault(h => h.Items.Any(i => i.Start == conflict.When));
            var item = hour?.Items.FirstOrDefault(i => i.Start == conflict.When);
            if (item is null || !item.SongId.HasValue) continue;
            var replacement = _songs.Where(s => s.Active && s.Id != item.SongId.Value && s.Category.Equals(item.Category, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.Priority).ThenBy(s => s.LastPlayed ?? DateTime.MinValue).FirstOrDefault();
            if (replacement is null) continue;
            item.SongId = replacement.Id; item.Artist = replacement.Artist; item.Title = replacement.Title; item.Duration = replacement.Duration;
            conflict.Fixed = true; conflict.Suggestion = $"Automatisch vervangen door {replacement.Artist} – {replacement.Title}"; solved++;
        }
        ConflictSolverGrid.Items.Refresh(); PlaylistGrid.Items.Refresh();
        ConflictStatusText.Text = $"{solved} conflicten automatisch hersteld. Voer daarna opnieuw een scan uit.";
    }

    string CurrentApprovalUserName()
        => _currentUser.DisplayName.Length > 0 ? _currentUser.DisplayName : _currentUser.UserName;

    string ComputePlanningFingerprint(IEnumerable<HourBlock> hours)
    {
        var sb = new StringBuilder();
        foreach (var hour in hours.OrderBy(h => h.HourStart))
        {
            sb.Append(hour.HourStart.ToString("O")).Append('|').Append(hour.Station).Append('|').Append(hour.TemplateName).Append('|').Append(hour.MusicTemplateName).AppendLine();
            foreach (var i in hour.Items.OrderBy(i => i.Start))
            {
                sb.Append(i.Start.ToString("O")).Append('|').Append(i.SongId?.ToString() ?? "").Append('|').Append(i.Type).Append('|').Append(i.Artist).Append('|').Append(i.Title).Append('|')
                  .Append(i.Duration.TotalSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|').Append(i.Locked).Append('|')
                  .Append(i.FadeInSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(i.FadeOutSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(i.OverlapSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(i.StartNextOffsetSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(i.GainDb.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(i.IsSweeper).Append('|').Append(i.SweeperDuckDb.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(i.SweeperBedOffsetSeconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|').Append(i.TransitionCurve);
                if (i.SongId.HasValue)
                {
                    var song = _songs.FirstOrDefault(x => x.Id == i.SongId.Value);
                    if (song is not null)
                    {
                        foreach (var marker in song.CueMarkers
                            .Select(m => (Name: CanonicalMixMarkerName(m.Name), m.Seconds))
                            .Where(m => !string.IsNullOrWhiteSpace(m.Name))
                            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(m => m.Seconds))
                        {
                            sb.Append('|').Append(marker.Name).Append('=')
                              .Append(marker.Seconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                        }
                    }
                }
                sb.AppendLine();
            }
        }
        var hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash);
    }

    PlaylistVersionInfo CreatePlaylistVersionSnapshot(string station, DateTime date, IReadOnlyCollection<HourBlock> hours, bool approveImmediately)
    {
        var items = hours.SelectMany(h => h.Items).OrderBy(i => i.Start).ToList();
        var user = CurrentApprovalUserName();
        var version = new PlaylistVersionInfo
        {
            CreatedBy = user,
            Station = station,
            Date = date.Date,
            Name = $"{station} {date:dd-MM-yyyy} v{_playlistVersions.Count(v => v.Date.Date == date.Date && StationNamesEqual(v.Station, station)) + 1}",
            Status = approveImmediately ? "Goedgekeurd" : (_currentUser.IsAdministrator ? "Klaar voor goedkeuring" : "Concept DJ"),
            ApprovedBy = approveImmediately ? user : "",
            ApprovedAt = approveImmediately ? DateTime.Now : null,
            ItemCount = items.Count,
            PlanningFingerprint = ComputePlanningFingerprint(hours),
            Items = items.Select(i => new PlaylistVersionItem
            {
                Start = i.Start, SongId = i.SongId, Type = i.Type, Artist = i.Artist, Title = i.Title, Category = i.Category,
                DurationSeconds = i.Duration.TotalSeconds, Locked = i.Locked, PresenterText = i.PresenterText,
                FadeInSeconds = i.FadeInSeconds, FadeOutSeconds = i.FadeOutSeconds, OverlapSeconds = i.OverlapSeconds,
                StartNextOffsetSeconds = i.StartNextOffsetSeconds, GainDb = i.GainDb, IsSweeper = i.IsSweeper,
                SweeperDuckDb = i.SweeperDuckDb, SweeperBedOffsetSeconds = i.SweeperBedOffsetSeconds, TransitionCurve = i.TransitionCurve,
                CueMarkers = i.SongId.HasValue
                    ? (_songs.FirstOrDefault(s => s.Id == i.SongId.Value)?.CueMarkers
                        .Select(m => new PlaylistVersionCueMarker { Name = CanonicalMixMarkerName(m.Name), Seconds = m.Seconds, Source = m.Source })
                        .Where(m => !string.IsNullOrWhiteSpace(m.Name)).OrderBy(m => m.Seconds).ToList() ?? new List<PlaylistVersionCueMarker>())
                    : new List<PlaylistVersionCueMarker>()
            }).ToList()
        };
        _playlistVersions.Add(version);
        return version;
    }

    void CreatePlaylistVersion_Click(object sender, RoutedEventArgs e)
    {
        SaveActiveStationPlanningContext();
        var hours = GetStationPlannedHoursForDay(CurrentStation, PlanningDate.Date);
        if (hours.Count == 0) { VersionStatusText.Text = "Geen geplande uren voor deze dag."; return; }
        var version = CreatePlaylistVersionSnapshot(CurrentStation, PlanningDate.Date, hours, false);
        PlaylistVersionsGrid.SelectedItem = version;
        VersionStatusText.Text = $"Versie {version.Name} vastgelegd door {version.CreatedBy}. Mixpunten zijn onderdeel van de snapshot.";
    }

    void ApprovePlaylistVersion_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistVersionsGrid.SelectedItem is not PlaylistVersionInfo version) return;
        if (!_currentUser.IsAdministrator && !_currentUser.Permissions.Contains("Approve", StringComparer.OrdinalIgnoreCase))
        {
            WpfMessageBox.Show("Alleen een music director of administrator kan definitief goedkeuren."); return;
        }
        version.Status = "Goedgekeurd"; version.ApprovedBy = CurrentApprovalUserName(); version.ApprovedAt = DateTime.Now;
        // Nieuwe versies hebben al een fingerprint. Voor oude projecten leggen we bij goedkeuring
        // de huidige dag vast, zodat wijzigingen na goedkeuring opnieuw goedkeuring vereisen.
        if (string.IsNullOrWhiteSpace(version.PlanningFingerprint))
        {
            var hours = GetStationPlannedHoursForDay(version.Station, version.Date);
            if (hours.Count > 0) version.PlanningFingerprint = ComputePlanningFingerprint(hours);
        }
        PlaylistVersionsGrid.Items.Refresh(); VersionStatusText.Text = $"Goedgekeurd door {version.ApprovedBy}. Latere playlist- of mixwijzigingen maken deze goedkeuring automatisch ongeldig voor export.";
    }

    void CopyPlanningPeriodToApproval_Click(object sender, RoutedEventArgs e)
    {
        var start = PeriodStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = PeriodEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        ApprovalPeriodStartPicker.SelectedDate = start.Date;
        ApprovalPeriodEndPicker.SelectedDate = end.Date;
        VersionStatusText.Text = $"Goedkeuringsperiode overgenomen: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}.";
    }

    void ApprovePlaylistPeriod_Click(object sender, RoutedEventArgs e)
    {
        if (!_currentUser.IsAdministrator && !_currentUser.Permissions.Contains("Approve", StringComparer.OrdinalIgnoreCase))
        {
            WpfMessageBox.Show("Alleen een music director of administrator kan een periode definitief goedkeuren."); return;
        }

        SaveActiveStationPlanningContext();
        var station = CurrentStation;
        var start = (ApprovalPeriodStartPicker.SelectedDate ?? PeriodStartPicker.SelectedDate ?? PlanningDate.Date).Date;
        var end = (ApprovalPeriodEndPicker.SelectedDate ?? PeriodEndPicker.SelectedDate ?? start).Date;
        if (end < start) (start, end) = (end, start);
        ApprovalPeriodStartPicker.SelectedDate = start;
        ApprovalPeriodEndPicker.SelectedDate = end;

        var approved = 0;
        var skipped = new List<DateTime>();
        PlaylistVersionInfo? last = null;
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            var hours = GetStationPlannedHoursForDay(station, date);
            if (hours.Count == 0) { skipped.Add(date); continue; }
            // Altijd een verse snapshot: zo is exact duidelijk welke playlist + mix is goedgekeurd.
            last = CreatePlaylistVersionSnapshot(station, date, hours, true);
            approved++;
        }
        if (last is not null) PlaylistVersionsGrid.SelectedItem = last;
        PlaylistVersionsGrid.Items.Refresh();
        VersionStatusText.Text = approved == 0
            ? $"Geen geplande dagen gevonden voor {station} in deze periode."
            : $"{approved} dag(en) van {station} vastgelegd én goedgekeurd voor {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}." + (skipped.Count > 0 ? $" {skipped.Count} dag(en) zonder planning overgeslagen." : "");
    }

    void ComparePlaylistVersions_Click(object sender, RoutedEventArgs e)
    {
        var selected = PlaylistVersionsGrid.SelectedItems.Cast<PlaylistVersionInfo>().Take(2).ToList();
        if (selected.Count < 2) { VersionStatusText.Text = "Selecteer twee versies met Ctrl om ze te vergelijken."; return; }
        var a = selected[0]; var b = selected[1];
        var max = Math.Max(a.Items.Count, b.Items.Count); var changes = 0;
        for (var i = 0; i < max; i++)
        {
            var ai = i < a.Items.Count ? a.Items[i] : null; var bi = i < b.Items.Count ? b.Items[i] : null;
            if (ai?.SongId != bi?.SongId || ai?.Type != bi?.Type || ai?.Start != bi?.Start) changes++;
        }
        VersionStatusText.Text = $"Vergelijking {a.Name} ↔ {b.Name}: {changes} gewijzigde posities, {a.ItemCount} versus {b.ItemCount} items.";
    }

    void ChooseBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new WinForms.FolderBrowserDialog { SelectedPath = BackupFolderEdit.Text };
        if (dlg.ShowDialog() == WinForms.DialogResult.OK)
        {
            BackupFolderEdit.Text = dlg.SelectedPath;
            if (AutomaticBackupFolder1503Edit is not null) AutomaticBackupFolder1503Edit.Text = dlg.SelectedPath;
            _settings.AutomaticBackupFolder = dlg.SelectedPath;
        }
    }

    void BackupProjectNow_Click(object sender, RoutedEventArgs e)
    {
        var folder = BackupFolderEdit.Text.Trim(); if (folder.Length == 0) return;
        var file = CreateAutomaticBackup(folder, true);
        BackupStatusText.Text = "Back-up gemaakt: " + file;
    }


    string CreateAutomaticBackup(string folder, bool pretty)
    {
        Directory.CreateDirectory(folder);
        var file = IOPath.Combine(folder, $"VersuzPlanner_AutoBackup_{DateTime.Now:yyyyMMdd_HHmmss}.json");
        var payload = new { CreatedAt = DateTime.Now, Station = CurrentStation, Date = PlanningDate, Settings = _settings, Versions = _playlistVersions, PeriodPlans = _periodPlans.ToDictionary(k => k.Key, v => v.Value.Select(h => new { h.HourStart, Items = h.Items.ToList() }).ToList()) };
        File.WriteAllText(file, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = pretty }));
        CleanupBackups(folder);
        return file;
    }

    void RestoreLatestBackup_Click(object sender, RoutedEventArgs e)
    {
        var folder = BackupFolderEdit.Text.Trim();
        var latest = Directory.Exists(folder) ? Directory.GetFiles(folder, "VersuzPlanner_AutoBackup_*.json").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null;
        BackupStatusText.Text = latest is null ? "Geen automatische back-up gevonden." : $"Laatste back-up: {latest}. Gebruik Openen voor volledige projectrestauratie; deze back-up blijft als veiligheidskopie beschikbaar.";
    }

    static void CleanupBackups(string folder)
    {
        foreach (var old in Directory.GetFiles(folder, "VersuzPlanner_AutoBackup_*.json").OrderByDescending(File.GetLastWriteTimeUtc).Skip(30))
            try { File.Delete(old); } catch { }
    }

    sealed class MairListDayExportResult
    {
        public DateTime Date { get; init; }
        public string Station { get; init; } = "";
        public string StationFolder { get; init; } = "";
        public string ReportPath { get; init; } = "";
        public int HourCount { get; init; }
        public int ItemCount { get; init; }
        public List<string> Warnings { get; init; } = new();
        public List<string> Files { get; init; } = new();
    }

    bool IsPlaylistDayApproved(string station, DateTime date)
    {
        var approved = _playlistVersions
            .Where(v => v.Date.Date == date.Date && StationNamesEqual(v.Station, station) && v.Status.Equals("Goedgekeurd", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.ApprovedAt ?? v.CreatedAt)
            .FirstOrDefault();
        if (approved is null) return false;
        if (string.IsNullOrWhiteSpace(approved.PlanningFingerprint)) return true; // legacy project
        var hours = GetStationPlannedHoursForDay(station, date);
        return hours.Count > 0 && approved.PlanningFingerprint.Equals(ComputePlanningFingerprint(hours), StringComparison.OrdinalIgnoreCase);
    }

    List<HourBlock> GetStationPlannedHoursForDay(string station, DateTime date)
    {
        if (_periodPlansByStation.TryGetValue(station, out var stationPlans)
            && stationPlans.TryGetValue(date.Date, out var saved))
            return saved.Where(h => StationNamesEqual(h.Station, station)).OrderBy(h => h.HourStart).ToList();

        if (date.Date == PlanningDate.Date)
            return _hours.Where(h => StationNamesEqual(h.Station, station) && h.HourStart.Date == date.Date).OrderBy(h => h.HourStart).ToList();

        return new List<HourBlock>();
    }

    void CopyPlanningPeriodToExport_Click(object sender, RoutedEventArgs e)
    {
        var start = PeriodStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = PeriodEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        ExportPeriodStartPicker.SelectedDate = start.Date;
        ExportPeriodEndPicker.SelectedDate = end.Date;
        _settings.MairListExportPeriodStart = start.Date;
        _settings.MairListExportPeriodEnd = end.Date;
        ExportMairListStatus.Text = $"Exportperiode overgenomen: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}.";
    }

    async void ExportMairList_Click(object sender, RoutedEventArgs e)
    {
        SaveActiveStationPlanningContext();
        var station = CurrentStation;
        var date = PlanningDate.Date;
        var approvedOnly = ExportApprovedOnlyCheck.IsChecked == true;
        if (approvedOnly && !IsPlaylistDayApproved(station, date))
        {
            WpfMessageBox.Show("Er is nog geen goedgekeurde playlistversie voor deze dag en dit station.");
            return;
        }

        var root = GetMairListExportRoot();
        if (RemoteClientService1505.IsRemoteSession)
            ExportFolderEdit.Text = string.IsNullOrWhiteSpace(RemoteClientService1505.ServerExportRoot) ? _settings.ExportFolder : RemoteClientService1505.ServerExportRoot;
        else
        {
            _settings.ExportFolder = root;
            ExportFolderEdit.Text = root;
        }
        var hours = GetStationPlannedHoursForDay(station, date);
        if (hours.Count == 0)
        {
            WpfMessageBox.Show("Geen geplande uren om te exporteren.");
            return;
        }

        var result = ExportMairListDayCore(station, date, hours, root);
        var serverPublished = 0;
        if (RemoteClientService1505.IsRemoteSession)
        {
            try { serverPublished = await PublishRemoteExport1507Async(); }
            catch (Exception ex) { result.Warnings.Add("Publiceren naar Rotation One Server mislukt: " + ex.Message); }
        }
        ExportMairListStatus.Text = result.Warnings.Count == 0
            ? RemoteClientService1505.IsRemoteSession
                ? $"mAirList-export klaar: {date:dd/MM/yyyy} • {result.HourCount} uur-TPI's • {serverPublished} bestand(en) gepubliceerd naar {RemoteClientService1505.ServerExportRoot}."
                : $"mAirList-export klaar: {date:dd/MM/yyyy} • {result.HourCount} uur-TPI's in {result.StationFolder}."
            : $"Export klaar met {result.Warnings.Count} waarschuwing(en). Bekijk {IOPath.GetFileName(result.ReportPath)}.";
    }

    async void ExportMairListPeriod_Click(object sender, RoutedEventArgs e)
    {
        SaveActiveStationPlanningContext();
        var station = CurrentStation;
        var start = (ExportPeriodStartPicker.SelectedDate ?? PeriodStartPicker.SelectedDate ?? PlanningDate.Date).Date;
        var end = (ExportPeriodEndPicker.SelectedDate ?? PeriodEndPicker.SelectedDate ?? start).Date;
        if (end < start) (start, end) = (end, start);
        ExportPeriodStartPicker.SelectedDate = start;
        ExportPeriodEndPicker.SelectedDate = end;
        _settings.MairListExportPeriodStart = start;
        _settings.MairListExportPeriodEnd = end;

        var root = GetMairListExportRoot();
        if (RemoteClientService1505.IsRemoteSession)
            ExportFolderEdit.Text = string.IsNullOrWhiteSpace(RemoteClientService1505.ServerExportRoot) ? _settings.ExportFolder : RemoteClientService1505.ServerExportRoot;
        else
        {
            _settings.ExportFolder = root;
            ExportFolderEdit.Text = root;
        }

        var planned = new List<(DateTime Date, List<HourBlock> Hours)>();
        var skipped = new List<DateTime>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            var hours = GetStationPlannedHoursForDay(station, date);
            if (hours.Count == 0) skipped.Add(date);
            else planned.Add((date, hours));
        }

        if (planned.Count == 0)
        {
            WpfMessageBox.Show($"Geen geplande playlists gevonden voor {station} van {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}.");
            return;
        }

        if (ExportApprovedOnlyCheck.IsChecked == true)
        {
            var notApproved = planned.Where(x => !IsPlaylistDayApproved(station, x.Date)).Select(x => x.Date).ToList();
            if (notApproved.Count > 0)
            {
                var preview = string.Join(", ", notApproved.Take(8).Select(d => d.ToString("dd/MM")));
                var more = notApproved.Count > 8 ? $" (+{notApproved.Count - 8} meer)" : "";
                WpfMessageBox.Show($"Periode niet geëxporteerd. {notApproved.Count} geplande dag(en) zijn nog niet goedgekeurd: {preview}{more}.\n\nVink 'Alleen exporteren na goedkeuring' uit om toch te exporteren.");
                return;
            }
        }

        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var allWarnings = new List<string>();
            var results = new List<MairListDayExportResult>();
            for (var index = 0; index < planned.Count; index++)
            {
                var row = planned[index];
                ExportMairListStatus.Text = $"Periode exporteren: {index + 1}/{planned.Count} • {row.Date:dd/MM/yyyy}…";
                await Dispatcher.Yield(DispatcherPriority.Background);
                var result = ExportMairListDayCore(station, row.Date, row.Hours, root);
                results.Add(result);
                allWarnings.AddRange(result.Warnings.Select(w => $"{row.Date:dd/MM/yyyy}: {w}"));
            }

            var stationFolder = EnsureStationExportFolder(station);
            var periodReport = IOPath.Combine(stationFolder, $"{start:yyyyMMdd}_{end:yyyyMMdd}_period-export-report.txt");
            var report = new StringBuilder();
            report.AppendLine("Rotation One mAirList period export report");
            report.AppendLine($"Station: {station}");
            report.AppendLine($"Periode: {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy}");
            report.AppendLine($"Geëxporteerde dagen: {results.Count}");
            report.AppendLine($"Uur-TPI's: {results.Sum(r => r.HourCount)}");
            report.AppendLine($"Playlistitems: {results.Sum(r => r.ItemCount)}");
            report.AppendLine($"Gedeelde songs-map: {GetSharedExportSongsFolder()}");
            if (skipped.Count > 0) report.AppendLine($"Overgeslagen zonder planning: {string.Join(", ", skipped.Select(d => d.ToString("dd/MM/yyyy")))}");
            report.AppendLine();
            report.AppendLine(allWarnings.Count == 0 ? "Validatie: geen problemen gevonden." : $"Validatie: {allWarnings.Count} waarschuwing(en):");
            foreach (var warning in allWarnings.Distinct()) report.AppendLine("- " + warning);
            File.WriteAllText(periodReport, report.ToString(), new UTF8Encoding(false));

            var serverPublished = 0;
            if (RemoteClientService1505.IsRemoteSession)
            {
                try { serverPublished = await PublishRemoteExport1507Async(); }
                catch (Exception ex) { allWarnings.Add("Publiceren naar Rotation One Server mislukt: " + ex.Message); }
            }

            ExportMairListStatus.Text = allWarnings.Count == 0
                ? RemoteClientService1505.IsRemoteSession
                    ? $"Periode-export klaar voor {station}: {results.Count} dagen, {results.Sum(r => r.HourCount)} uur-TPI's • {serverPublished} bestand(en) gepubliceerd naar {RemoteClientService1505.ServerExportRoot}." + (skipped.Count > 0 ? $" {skipped.Count} dag(en) zonder planning overgeslagen." : "")
                    : $"Periode-export klaar voor {station}: {results.Count} dagen, {results.Sum(r => r.HourCount)} uur-TPI's • {stationFolder}." + (skipped.Count > 0 ? $" {skipped.Count} dag(en) zonder planning overgeslagen." : "")
                : $"Periode-export klaar met {allWarnings.Count} waarschuwing(en). Bekijk {IOPath.GetFileName(periodReport)}.";
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "mAirList periode-export", MessageBoxButton.OK, MessageBoxImage.Error);
            ExportMairListStatus.Text = "Periode-export mislukt: " + ex.Message;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    MairListDayExportResult ExportMairListDayCore(string station, DateTime date, IReadOnlyCollection<HourBlock> hours, string root)
    {
        // Zorg dat een export nooit net vóór de debounce-timer met verouderde MMD's vertrekt.
        FlushQueuedMmdSync(false);
        // 1.4.61: laatste integriteitscontrole voor hitlijsten. Ook oudere/reeds geplande uren
        // worden vóór TPI-export hersteld zodat "Nummer X" altijd DIRECT vóór song #X staat.
        foreach (var hour in hours) EnsureNumberJinglesImmediatelyBeforeListSongs(hour);
        var warnings = new List<string>();
        // 1.4.73: TPI kan zelf geen cuepunten dragen. Daarom herschrijven we vlak vóór
        // publicatie de companion MMD van iedere externe hook. Zo krijgt ook een reeds
        // eerder geplande/gecachete hook de actuele StartNext + FadeOut fail-safe.
        if (HookAudioService.RefreshMmdBeforeExport)
        {
            foreach (var hookItem in hours.SelectMany(h => h.Items)
                         .Where(IsExternalHookPlaylistItem173)
                         .GroupBy(x => x.FileName ?? "", StringComparer.OrdinalIgnoreCase)
                         .Select(g => g.First()))
                RefreshHookCompanionForExport173(hookItem, warnings);
        }

        // 1.4.81: alle NIEUWE/Rotation One-bestanden die als File-item naar mAirList gaan
        // krijgen vóór de TPI wordt gepubliceerd nog één geforceerde MMD/ID3-sync.
        // Rotation One exporteert bewust geen MLP meer: MMD is de enige cuepoint-master
        // voor File-items en kan daardoor niet door een oude playlist-snapshot worden overschreven.
        RefreshRotationOneFileMetadataForExport179(hours, warnings);

        var exported = new List<string>();
        var stationFolder = EnsureStationExportFolder(station);
        var sharedSongsFolder = GetSharedExportSongsFolder();
        EnsureAdvertisingPlaceholderAudio();

        var dailyTpi = IOPath.Combine(stationFolder, $"{date:yyyyMMdd}.tpi");
        WriteTpiFile(dailyTpi, hours.SelectMany(h => h.Items).OrderBy(i => i.Start), warnings, station, date);
        exported.Add(IOPath.GetFileName(dailyTpi));

        foreach (var hour in hours.OrderBy(h => h.HourStart))
        {
            var hourlyTpi = IOPath.Combine(stationFolder, $"{hour.HourStart:yyyyMMddHH}.tpi");
            WriteTpiFile(hourlyTpi, hour.Items.OrderBy(i => i.Start), warnings, station, date);
            exported.Add(IOPath.GetFileName(hourlyTpi));


            // 1.4.81: verwijder een eventueel MLP-bestand uit oudere Rotation One-versies.
            // Zo kan mAirList nooit per ongeluk opnieuw een oude playlist-snapshot laden.
            var legacyHourlyMlp = IOPath.Combine(stationFolder, $"{hour.HourStart:yyyyMMddHH}.mlp");
            TryDeleteLegacyMlp180(legacyHourlyMlp, warnings);

            // 1.4.52: canonical uurfiles worden atomair overschreven. Dit manifest laat
            // Rotation One (en later de live mAirList-koppeling) exact zien welke planning-
            // versie/fingerprint op schijf staat, zonder aan bestandsnamen te hoeven rommelen.
            var hourManifest = IOPath.Combine(stationFolder, $"{hour.HourStart:yyyyMMddHH}.rotationone.json");
            WriteRotationOnePublishManifest(hourManifest, station, date, new[] { hour }, "hour");
            exported.Add(IOPath.GetFileName(hourManifest));

        }

        var baseName = $"{SafeFilePart(station)}_{date:yyyyMMdd}";
        ExportM3uFallback(IOPath.Combine(stationFolder, baseName + ".m3u8"), hours);
        TryDeleteLegacyMlp180(IOPath.Combine(stationFolder, baseName + ".mlp"), warnings);
        exported.Add(baseName + ".m3u8");
        var dayManifest = IOPath.Combine(stationFolder, $"{date:yyyyMMdd}.rotationone.json");
        WriteRotationOnePublishManifest(dayManifest, station, date, hours, "day");
        exported.Add(IOPath.GetFileName(dayManifest));

        var reportPath = IOPath.Combine(stationFolder, $"{date:yyyyMMdd}_export-report.txt");
        var report = new StringBuilder();
        report.AppendLine("Rotation One mAirList export report");
        report.AppendLine($"Station: {station}");
        report.AppendLine($"Datum: {date:dd/MM/yyyy}");
        report.AppendLine($"Uren: {hours.Count}");
        report.AppendLine($"Items: {hours.Sum(h => h.Items.Count)}");
        report.AppendLine($"Gedeelde Rotation One-audio: {sharedSongsFolder}");
        report.AppendLine("Lokale/extra songs worden één keer in deze gedeelde songs-map bewaard; stations krijgen geen eigen audiokopie.");
        report.AppendLine();
        report.AppendLine("Bestanden:");
        foreach (var name in exported) report.AppendLine("- " + name);
        report.AppendLine();
        report.AppendLine(warnings.Count == 0 ? "Validatie: geen problemen gevonden." : $"Validatie: {warnings.Count} waarschuwing(en):");
        foreach (var warning in warnings.Distinct()) report.AppendLine("- " + warning);
        report.AppendLine();
        report.AppendLine("Mix: Rotation One publiceert geen MLP meer. Voor nieuwe/Rotation One-bestanden is de companion MMD de enige cuepoint-master en de TPI de enige mAirList-playlistimport.");
        report.AppendLine("Versiebeheer: yyyymmddhh.tpi is het canonieke publicatiebestand en wordt atomair vervangen. Het bijhorende .rotationone.json bevat de planning-fingerprint van de laatst gepubliceerde versie.");
        report.AppendLine("TPI: één impliciet muziekblok (Block 1). Alle F-regels gebruiken globaal MDD,Duration. Met MMD-master voor DB-songs actief worden ook bereikbare mAirListDB-songs als F geëxporteerd zodat hun actuele companion MMD wordt ingelezen; anders blijven ze I-regels.");
        report.AppendLine("Advertising: de volledige uurplanning blijft één extern muziekblok. Elke Rotation One-regel met Type=Advertising wordt op exact dezelfde positie als TPI File-item met mAirList Item Type=Advertising geëxporteerd.");
        File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(false));

        return new MairListDayExportResult
        {
            Date = date,
            Station = station,
            StationFolder = stationFolder,
            ReportPath = reportPath,
            HourCount = hours.Count,
            ItemCount = hours.Sum(h => h.Items.Count),
            Warnings = warnings,
            Files = exported
        };
    }

    string EnsureAdvertisingPlaceholderAudio()
    {
        var path = IOPath.Combine(GetSharedExportSongsFolder(), "RotationOne_Advertising_Placeholder.wav");
        if (File.Exists(path) && new FileInfo(path).Length >= 140) return path;

        // Eén milliseconde PCM-silence: geldig en betrouwbaar decodeerbaar WAV-bestand, maar praktisch onhoorbaar.
        // Het bestand dient uitsluitend om TPI een File-item te laten maken waaraan
        // mAirList via kolom 7 het echte Item Type 'Advertising' kan toekennen.
        Directory.CreateDirectory(IOPath.GetDirectoryName(path)!);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        using var bw = new BinaryWriter(fs, Encoding.ASCII, leaveOpen: false);
        const short channels = 1;
        const int sampleRate = 48000;
        const short bitsPerSample = 16;
        const short blockAlign = channels * (bitsPerSample / 8);
        const int byteRate = sampleRate * blockAlign;
        const int sampleCount = 48; // 1 ms @ 48 kHz
        const int dataSize = sampleCount * blockAlign;
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + dataSize);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write(bitsPerSample);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(dataSize);
        bw.Write(new byte[dataSize]);
        return path;
    }

    void WriteTpiFile(string path, IEnumerable<PlaylistItem> items, List<string> warnings, string station, DateTime exportDate)
    {
        Directory.CreateDirectory(IOPath.GetDirectoryName(path)!);

        var lines = new List<string>
        {
            TpiLine("", "", "R", $"Rotation One {station} {exportDate:yyyy-MM-dd}"),
            TpiLine("", "", "R", "UTF-8, tab-delimited. Eén extern muziekblok; zonder B-regels is Block 1 volgens de TPI-specificatie automatisch actief."),
            TpiLine("", "", "R", "Rotation One gebruikt uitsluitend TPI + companion MMD; er wordt geen MLP gepubliceerd."),
            TpiLine("", "", "R", "Voor alle F-regels is MMD de master: alleen MDD,Duration; geen AutoCue, Normalize of DatabaseLookup."),
            TpiLine("", "", "O", "ImportTasks", "MDD,Duration")
        };

        var ordered = items.OrderBy(i => i.Start).ToList();
        var exportedItems = 0;
        var databaseIds = 0;
        var fileItems = 0;
        var advertisingItems = 0;
        var advertisingBlocks = new List<int>();
        var dummyItems = 0;

        foreach (var item in ordered)
        {
            var time = item.Start.ToString("HH:mm:ss");
            var timing = DetectTpiTiming(item);

            // 1.5.04: Playout One hoeft een dynamische nieuws/show-bron niet uit de
            // zichtbare titel te raden. Elke externe playlistpositie krijgt een compact
            // machineleesbaar contract in de TPI én een apart .roexternal.json-manifest.
            if (!string.IsNullOrWhiteSpace(item.ExternalProfileId))
                lines.Add(TpiLine("", "", "R", ExternalContractComment1504(item)));

            if (item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase) ||
                item.Type.Contains("reclame", StringComparison.OrdinalIgnoreCase))
            {
                var match = System.Text.RegularExpressions.Regex.Match($"{item.Notes} {item.Title}", @"(?:AdvertisingBlock=|blok\s*)(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var adBlock = item.TemplateAdvertisingBlockNumber > 0
                    ? item.TemplateAdvertisingBlockNumber
                    : match.Success && int.TryParse(match.Groups[1].Value, out var parsed) ? Math.Clamp(parsed, 1, 99) : 1;
                var adTitle = string.IsNullOrWhiteSpace(item.Title) ? $"Advertising block {adBlock}" : item.Title;

                // Als Rotation One de echte advertentie-TPI heeft ingelezen, staat hier het
                // echte spotbestand. Exporteer dat rechtstreeks; alleen een ontbrekend blok
                // valt nog terug op de stille placeholder.
                var adFile = item.FileName;
                if (!string.IsNullOrWhiteSpace(adFile))
                {
                    if (RemoteClientService1505.IsRemoteSession)
                        adFile = ResolveRemoteServerMediaPath1507(adFile, warnings);
                    else
                    {
                        var localCheck = ResolveLocalPath(adFile);
                        if (!File.Exists(localCheck)) warnings.Add($"Advertising audio niet gevonden: {adFile}");
                    }
                }
                if (string.IsNullOrWhiteSpace(adFile)) adFile = EnsureAdvertisingPlaceholderAudio();
                adFile = MapExportPathForRemote1507(adFile);

                lines.Add(TpiLine(time, timing, "F", adFile, adTitle, item.Artist, "Advertising"));
                exportedItems++;
                fileItems++;
                advertisingItems++;
                advertisingBlocks.Add(adBlock);
                continue;
            }

            var song = ResolvePlaylistItemSongFromCurrentLibrary(item);

            // 1.4.81: bestaande mAirListDB-songs kunnen optioneel óók via de F+MMD-route
            // worden aangeboden. Dat is de enige TPI-route waarbij mAirList de actuele companion
            // MMD opnieuw importeert. Als deze optie uit staat, behouden we de klassieke I-regel
            // (en dus de mAirList database-ID) maar geldt de metadata uit het DB-record.
            string? forcedDbMmdFile = null;
            if (song is not null && song.Id > 0 && _settings.ForceMmdMasterExportForMairListDbSongs)
                forcedDbMmdFile = PrepareDatabaseSongMmdMasterForExport181(song, warnings);

            if (song is not null && song.Id > 0 && string.IsNullOrWhiteSpace(forcedDbMmdFile))
            {
                lines.Add(TpiLine(time, timing, "I", song.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                exportedItems++;
                databaseIds++;
                continue;
            }

            // Negatieve ID's zijn songs/jingles die rechtstreeks in Rotation One zijn geïmporteerd.
            // Ze bestaan dus NIET in mAirListDB: F + volledig filename is de betrouwbare route.
            // Voor een positieve DB-song in MMD-mastermodus wijst forcedDbMmdFile naar exact het
            // audiobestand waar vlak vóór deze export de actuele companion MMD naast is geschreven.
            var file = !string.IsNullOrWhiteSpace(forcedDbMmdFile)
                ? forcedDbMmdFile
                : song is not null && song.Id < 0
                    ? (RemoteClientService1505.IsRemoteSession ? EnsureRemoteServerAudioForExport1507(song, warnings) : EnsureLocalSongAudioInSharedExportFolder(song, warnings))
                    : ResolveExportAudioPath1507(song, item, warnings);
            if (string.IsNullOrWhiteSpace(file)) file = song?.FileName;
            if (string.IsNullOrWhiteSpace(file)) file = item.FileName;
            if (!string.IsNullOrWhiteSpace(file))
            {
                var fullFile = file;
                try
                {
                    if (!IOPath.IsPathRooted(fullFile)) fullFile = IOPath.GetFullPath(fullFile);
                }
                catch { }

                // 1.4.68: TPI F-paden naar Rotation One-owned audio zijn altijd ASCII-safe.
                // Dit voorkomt dat mAirList/Windows een bestandsnaam met diakritische tekens
                // anders interpreteert (bv. Luísa in TPI terwijl fysiek Luisa bestaat).
                fullFile = EnsurePlaylistExternalFileAsciiPath(item, fullFile, song, warnings);
                fullFile = MapExportPathForRemote1507(fullFile);

                // 1.4.81: ImportTasks=MDD,Duration staat één keer bovenaan de TPI en blijft
                // voor ALLE F-regels actief. We zetten hem bewust nergens meer terug naar '*',
                // want '*' kan AutoCue/Normalize/DatabaseLookup opnieuw activeren.
                var companionMmdExists = RemoteClientService1505.IsRemoteSession ? song is not null : File.Exists(fullFile + ".mmd");
                if (companionMmdExists)
                    lines.Add(TpiLine("", "", "R", $"MMD-master: {fullFile}.mmd"));
                else if (song is not null && (song.Id < 0 || !string.IsNullOrWhiteSpace(forcedDbMmdFile)))
                    warnings.Add($"Companion MMD ontbreekt voor File-import: {fullFile}.mmd");

                if (!string.IsNullOrWhiteSpace(forcedDbMmdFile) && song is not null)
                    lines.Add(TpiLine("", "", "R", $"mAirListDB ID {song.Id} bewust als F geëxporteerd zodat actuele MMD wordt ingelezen."));

                lines.Add(TpiLine(time, timing, "F", fullFile, item.Title, item.Artist, MapMairListItemType(item)));
                exportedItems++;
                fileItems++;
                if (!IOPath.IsPathRooted(fullFile)) warnings.Add($"Relatief audiopad voor {item.Artist} - {item.Title}: {fullFile}");
                else if (!RemoteClientService1505.IsRemoteSession && !File.Exists(fullFile)) warnings.Add($"Audiobestand niet gevonden op deze pc: {fullFile}");
                continue;
            }

            // Niet-audio technische items blijven zichtbaar als Dummy. Een nog niet
            // ingeladen weeklijstpositie krijgt een gerichte waarschuwing zodat een
            // Top/Hitlijst niet per ongeluk met placeholders naar mAirList vertrekt.
            var fallbackTitle = string.IsNullOrWhiteSpace(item.Title) ? "Onbekend playlistitem" : item.Title;
            lines.Add(TpiLine(time, timing, "D", fallbackTitle));
            exportedItems++;
            dummyItems++;
            if (!string.IsNullOrWhiteSpace(item.ExternalProfileId))
                warnings.Add($"Externe bron nog niet als audio beschikbaar: {item.Title} op {item.Start:dd/MM/yyyy HH:mm} ({item.ExternalStatus}). Playout One kan dit via het .roexternal.json-manifest vlak voor uitzending opnieuw resolven.");
            else if (item.Type.Equals("Lijstpositie", StringComparison.OrdinalIgnoreCase)
                || item.PlanningContext.Equals("ListPositionPlaceholder", StringComparison.OrdinalIgnoreCase))
                warnings.Add($"Weeklijst nog niet ingevuld: {item.ListName} #{item.ListKey?.ToString() ?? "?"} op {item.Start:dd/MM/yyyy HH:mm}. Laad de lijstpositie opnieuw in vóór de definitieve export.");
            else
                warnings.Add($"Geen mAirList-ID of audiobestand voor {item.Artist} - {item.Title}; als dummy geëxporteerd.");
        }

        // Maak lege/corrupte TPI's onmogelijk. Ook de diagnoseregel zit al in de
        // tijdelijke file: er wordt dus NOOIT nog aan de live .tpi geappend nadat hij
        // gepubliceerd is. Dat is belangrijk wanneer mAirList tegelijk naar dit bestand kijkt.
        lines.Add(TpiLine("", "", "R", $"Exportcontrole: {exportedItems} items; {databaseIds} via mAirList ID; {fileItems} via filename; {advertisingItems} advertising; blokken [{string.Join(",", advertisingBlocks)}]; {dummyItems} dummy"));
        var payload = string.Join("\r\n", lines) + "\r\n";
        WriteTextAtomic(path, payload);

        if (ordered.Count > 0 && exportedItems == 0)
            throw new IOException($"TPI bevat geen playlistitems terwijl Rotation One {ordered.Count} items had: {path}");
        if (new FileInfo(path).Length <= 0)
            throw new IOException($"TPI-validatie mislukt: {path} is leeg na export.");

        WriteExternalManifest1504(path, ordered, station, exportDate);
    }

    static bool IsExternalHookPlaylistItem173(PlaylistItem item)
        => item is not null
           && (item.Type.Contains("hook", StringComparison.OrdinalIgnoreCase)
               || item.PlanningContext.Contains("HookClip", StringComparison.OrdinalIgnoreCase))
           && !string.IsNullOrWhiteSpace(item.FileName)
           && item.FileName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);

    Song? ResolveHookSourceSongForExport173(PlaylistItem item)
    {
        long? ParseTaggedId(string tag)
        {
            var notes = item.Notes ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(notes,
                $@"(?:^|[•|;\s]){System.Text.RegularExpressions.Regex.Escape(tag)}\s*=\s*(-?\d+)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return match.Success && long.TryParse(match.Groups[1].Value,
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var id) ? id : null;
        }

        var tagged = ParseTaggedId("SourceSongId") ?? ParseTaggedId("TargetSongId");
        if (tagged.HasValue)
        {
            var exact = _songs.FirstOrDefault(x => x.Id == tagged.Value);
            if (exact is not null) return exact;
        }

        // Backwards compatibility voor hooks uit 1.4.64-1.4.72:
        // bestandsnaam eindigt op __<absolute song id>_HOOK.mp3.
        var fileName = IOPath.GetFileName(item.FileName ?? "");
        var suffix = System.Text.RegularExpressions.Regex.Match(fileName,
            @"__(\d+)_HOOK\.mp3$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (suffix.Success && long.TryParse(suffix.Groups[1].Value,
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var absId))
        {
            var byId = _songs.FirstOrDefault(x => Math.Abs(x.Id) == absId);
            if (byId is not null) return byId;
        }
        return null;
    }

    static double ReadHookMaxForExport173(PlaylistItem item)
    {
        var notes = item.Notes ?? "";
        var match = System.Text.RegularExpressions.Regex.Match(notes,
            @"(?:HookMax|ComingUpMax)\s*=\s*([0-9]+(?:[.,][0-9]+)?)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success && double.TryParse(match.Groups[1].Value.Replace(',', '.'),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var parsed))
            return Math.Clamp(parsed, 1, 10);
        return Math.Clamp(item.Duration.TotalSeconds > 0 ? item.Duration.TotalSeconds : 10, 1, 10);
    }

    void RefreshHookCompanionForExport173(PlaylistItem item, List<string> warnings)
    {
        try
        {
            var fullFile = item.FileName ?? "";
            if (string.IsNullOrWhiteSpace(fullFile)) return;
            if (!IOPath.IsPathRooted(fullFile)) fullFile = IOPath.GetFullPath(fullFile);
            if (!File.Exists(fullFile)) return;

            var source = ResolveHookSourceSongForExport173(item);
            if (source is null)
            {
                warnings.Add($"Hook-MMD niet vernieuwd: bronsong niet teruggevonden voor {item.Title}.");
                return;
            }
            var result = MairListMmdService.WriteHookCompanion(source, fullFile, ReadHookMaxForExport173(item));
            if (!result.Success)
                warnings.Add($"Hook-MMD niet vernieuwd voor {item.Title}: {result.Message}");
        }
        catch (Exception ex)
        {
            warnings.Add($"Hook-MMD exportcontrole mislukt voor {item.Title}: {ex.Message}");
        }
    }

    string? PrepareDatabaseSongMmdMasterForExport181(Song song, List<string> warnings)
    {
        if (song is null || song.Id <= 0) return null;
        try
        {
            if (RemoteClientService1505.IsRemoteSession && !string.IsNullOrWhiteSpace(song.ServerFileName))
            {
                if (SyncRemoteMmdSidecar1507(song, song.ServerFileName, warnings)) return song.ServerFileName;
                warnings.Add($"MMD-master op server niet beschikbaar voor DB-ID {song.Id} ({song.Display}); I-regel gebruikt.");
                return null;
            }
            // Voor een DB-song mogen we alleen F gebruiken wanneer het ORIGINELE pad dat
            // mAirList zelf kent op deze machine bereikbaar is. Een lokale padvertaling kan
            // op de Rotation One-pc bestaan maar op de playout-pc ongeldig zijn; die mag dus
            // nooit per ongeluk in de TPI terechtkomen.
            if (string.IsNullOrWhiteSpace(song.FileName)) return null;
            string preferred;
            try { preferred = Path.GetFullPath(NormalizeWindowsPath(song.FileName)); }
            catch { return null; }
            if (!File.Exists(preferred))
            {
                warnings.Add($"MMD-master niet mogelijk voor DB-ID {song.Id} ({song.Display}): origineel mAirList-pad niet bereikbaar; I-regel gebruikt.");
                return null;
            }

            var snapshot = SnapshotSongForMmd(song);
            var mmd = MairListMmdService.WriteOrUpdate(snapshot, preferred);
            if (!mmd.Success)
            {
                warnings.Add($"MMD-master schrijven mislukt voor DB-ID {song.Id} ({song.Display}): {mmd.Message}; I-regel gebruikt.");
                return null;
            }

            if (MediaTagSyncService.SupportsStandardId3(preferred))
            {
                var tag = MediaTagSyncService.WriteStandardTags(snapshot, preferred);
                if (!tag.Success) warnings.Add($"ID3 writeback mislukt voor DB-ID {song.Id} ({song.Display}): {tag.Message}");
            }

            if (!File.Exists(preferred + ".mmd"))
            {
                warnings.Add($"MMD-master ontbreekt na schrijven voor DB-ID {song.Id} ({song.Display}); I-regel gebruikt.");
                return null;
            }
            return preferred;
        }
        catch (Exception ex)
        {
            warnings.Add($"MMD-master exportcontrole mislukt voor DB-ID {song.Id} ({song.Display}): {ex.Message}; I-regel gebruikt.");
            return null;
        }
    }

    static string DetectTpiTiming(PlaylistItem item)
    {
        var text = $"{item.Type} {item.Notes}";
        if (text.Contains("hard", StringComparison.OrdinalIgnoreCase) || text.Contains("fixed", StringComparison.OrdinalIgnoreCase) && item.Locked) return "H";
        if (text.Contains("soft", StringComparison.OrdinalIgnoreCase)) return "S";
        if (text.Contains("backtim", StringComparison.OrdinalIgnoreCase)) return "B";
        if (text.Contains("exclude", StringComparison.OrdinalIgnoreCase) || text.Contains("uit backtim", StringComparison.OrdinalIgnoreCase)) return "E";
        return "N";
    }

    static string MapMairListItemType(PlaylistItem item)
    {
        var type = item.Type ?? "";
        // 1.4.78: alle gegenereerde Rotation One-hooks gaan naar mAirList als Music,
        // niet als Jingle. Dit geldt voor hitlijst-hooks en Coming Up-hooks. Intern
        // blijft Type=Hook behouden zodat de Rotation One-logica ze kan herkennen.
        if (IsExternalHookPlaylistItem173(item) || type.Contains("hook", StringComparison.OrdinalIgnoreCase)) return "Music";
        if (type.Contains("jingle", StringComparison.OrdinalIgnoreCase) || type.Contains("imaging", StringComparison.OrdinalIgnoreCase) || item.IsSweeper) return "Jingle";
        if (type.Contains("news", StringComparison.OrdinalIgnoreCase) || type.Contains("nieuws", StringComparison.OrdinalIgnoreCase)) return "News";
        if (type.Contains("advert", StringComparison.OrdinalIgnoreCase) || type.Contains("reclame", StringComparison.OrdinalIgnoreCase)) return "Advertising";
        if (type.Contains("show", StringComparison.OrdinalIgnoreCase) || type.Contains("extern audio", StringComparison.OrdinalIgnoreCase)) return "Music";
        if (type.Contains("music", StringComparison.OrdinalIgnoreCase) || type.Contains("muziek", StringComparison.OrdinalIgnoreCase)) return "Music";
        return "Unknown";
    }

    static string TpiLine(string start, string timing, string type, params string[] data)
        => string.Join("\t", new[] { CleanTpiField(start), CleanTpiField(timing), CleanTpiField(type) }.Concat(data.Select(CleanTpiField)));

    static string CleanTpiField(string? value)
        => (value ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Trim();

    static string SafeFilePart(string value)
    {
        var invalid = IOPath.GetInvalidFileNameChars();
        var cleaned = new string((value ?? "Station").Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "Station" : cleaned.Replace(' ', '_');
    }

    void ExportM3uFallback(string path, IReadOnlyCollection<HourBlock> hours)
    {
        var m3u = new StringBuilder("#EXTM3U\r\n");
        foreach (var i in hours.SelectMany(h => h.Items).OrderBy(i => i.Start))
        {
            if (i.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)) continue;
            var song = ResolvePlaylistItemSongFromCurrentLibrary(i);
            var file = RemoteClientService1505.IsRemoteSession
                ? ResolveExportAudioPath1507(song, i)
                : song is not null && song.Id < 0 ? EnsureLocalSongAudioInSharedExportFolder(song) : ResolveSongAudioPath(song);
            if (string.IsNullOrWhiteSpace(file)) file = song?.FileName;
            if (string.IsNullOrWhiteSpace(file)) file = i.FileName;
            if (string.IsNullOrWhiteSpace(file)) continue;
            file = EnsurePlaylistExternalFileAsciiPath(i, file, song);
            file = MapExportPathForRemote1507(file);
            m3u.AppendLine($"#EXTINF:{Math.Max(0, (int)i.Duration.TotalSeconds)},{i.Artist} - {i.Title}");
            m3u.AppendLine(file);
        }
        File.WriteAllText(path, m3u.ToString(), new UTF8Encoding(true));
    }

    static List<List<PlaylistItem>> SplitHourAtAdvertising(IEnumerable<PlaylistItem> items)
    {
        var result = new List<List<PlaylistItem>> { new() };
        foreach (var item in items.OrderBy(i => i.Start))
        {
            if (item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase) || item.Type.Contains("reclame", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(new List<PlaylistItem>());
                continue;
            }
            result[^1].Add(item);
        }
        return result;
    }

    /// <summary>
    /// 1.4.79 – publicatiesync voor alle audio die Rotation One zelf beheert (lokale/nieuwe
    /// songs met negatieve ID). Hooks worden vlak hiervoor al via WriteHookCompanion ververst.
    /// We schrijven MMD én – waar mogelijk – ID3 naar exact het pad dat de export gebruikt.
    /// Zo wordt vóór iedere TPI-publicatie gegarandeerd dat de actuele sidecar op schijf staat.
    /// </summary>
    void RefreshRotationOneFileMetadataForExport179(IReadOnlyCollection<HourBlock> hours, List<string> warnings)
    {
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in hours.SelectMany(h => h.Items).OrderBy(x => x.Start))
        {
            if (item.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase) || IsExternalHookPlaylistItem173(item)) continue;
            var song = ResolvePlaylistItemSongFromCurrentLibrary(item);
            if (song is null || song.Id > 0) continue;

            if (RemoteClientService1505.IsRemoteSession)
            {
                var serverFile = EnsureRemoteServerAudioForExport1507(song, warnings);
                if (!string.IsNullOrWhiteSpace(serverFile) && done.Add(serverFile)) SyncRemoteMmdSidecar1507(song, serverFile, warnings);
                continue;
            }

            var file = EnsureLocalSongAudioInSharedExportFolder(song);
            if (string.IsNullOrWhiteSpace(file)) file = ResolveSongAudioPath(song);
            if (string.IsNullOrWhiteSpace(file)) file = song.FileName;
            if (string.IsNullOrWhiteSpace(file)) file = item.FileName;
            if (string.IsNullOrWhiteSpace(file)) continue;
            file = EnsurePlaylistExternalFileAsciiPath(item, file, song);
            if (!File.Exists(file) || !done.Add(file)) continue;

            var snapshot = SnapshotSongForMmd(song);
            var mmd = MairListMmdService.WriteOrUpdate(snapshot, file);
            if (!mmd.Success) warnings.Add($"MMD publicatiesync mislukt voor {song.Display}: {mmd.Message}");

            if (MediaTagSyncService.SupportsStandardId3(file))
            {
                var tag = MediaTagSyncService.WriteStandardTags(snapshot, file);
                if (!tag.Success) warnings.Add($"ID3 publicatiesync mislukt voor {song.Display}: {tag.Message}");
            }
        }
    }

    // 1.4.81: MLP-export verwijderd. TPI + companion MMD is de enige mAirList-route.
    // Verwijder oude MLP-bestanden uit vorige exports om verwarring en verouderde cue-data te voorkomen.
    static void TryDeleteLegacyMlp180(string path, List<string> warnings)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            warnings.Add($"Oud MLP-bestand kon niet worden verwijderd ({IOPath.GetFileName(path)}): {ex.Message}");
        }
    }

    static void WriteTextAtomic(string path, string payload)
    {
        Directory.CreateDirectory(IOPath.GetDirectoryName(path)!);
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, payload, new UTF8Encoding(false));
        using (var verify = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (verify.Length <= 0) throw new IOException($"Tijdelijke export bleef leeg: {path}");
        }
        File.Move(tempPath, path, true);
    }

    void WriteRotationOnePublishManifest(string path, string station, DateTime date, IReadOnlyCollection<HourBlock> hours, string scope)
    {
        var model = new
        {
            rotationOneVersion = AppVersion1544.Current,
            station,
            date = date.ToString("yyyy-MM-dd"),
            scope,
            exportedUtc = DateTime.UtcNow.ToString("O"),
            planningFingerprint = ComputePlanningFingerprint(hours),
            hours = hours.OrderBy(h => h.HourStart).Select(h => h.HourStart.ToString("yyyy-MM-ddTHH:mm:ss")).ToArray(),
            canonicalFiles = hours.OrderBy(h => h.HourStart).Select(h => $"{h.HourStart:yyyyMMddHH}.tpi").ToArray()
        };
        WriteTextAtomic(path, JsonSerializer.Serialize(model, new JsonSerializerOptions { WriteIndented = true }));
    }

}

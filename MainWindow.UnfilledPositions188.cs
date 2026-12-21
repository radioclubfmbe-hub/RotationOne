using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ObservableCollection<UnfilledMusicPositionRow188> _unfilledMusicPositions188 = new();
    bool _unfilledMusicPositionsInitialized188;
    CancellationTokenSource? _unfilledAnalysisCts189;
    bool _unfilledAnalysisRunning189;

    public sealed class UnfilledMusicPositionRow188
    {
        public DateTime When { get; init; }
        public string WhenText => When.ToString("dd/MM/yyyy HH:mm");
        public string Station { get; init; } = "";
        public string HourTemplate { get; init; } = "";
        public string MusicBlock { get; init; } = "";
        public int BlockNumber { get; init; }
        public int PositionOrder { get; init; }
        public string Source { get; init; } = "";
        public int CandidateCount { get; init; }
        public int RuleBlockedCount { get; init; }
        public int ValidCandidateCount { get; init; }
        public string FailureType { get; init; } = "";
        public string TopReason { get; init; } = "";
        public string ErrorReason { get; init; } = "";
        public string CandidateDetails { get; init; } = "";
        public bool FailedByRules { get; init; }
        internal HourBlock? Hour { get; init; }
        internal PlaylistItem? ErrorItem { get; init; }
    }

    void UnfilledPositionsTab_Loaded(object sender, RoutedEventArgs e)
    {
        if (_unfilledMusicPositionsInitialized188) return;
        _unfilledMusicPositionsInitialized188 = true;
        UnfilledFromPicker.SelectedDate = PlanningDate.Date.AddDays(-7);
        UnfilledToPicker.SelectedDate = PlanningDate.Date;
        UnfilledOnlyRulesCheck.IsChecked = true;
        PopulateUnfilledPositionStations188();
        UnfilledPositionsGrid.ItemsSource = _unfilledMusicPositions188;
    }

    void UnfilledStationBox_DropDownOpened(object sender, EventArgs e) => PopulateUnfilledPositionStations188();

    void PopulateUnfilledPositionStations188()
    {
        if (UnfilledStationBox is null) return;
        var old = UnfilledStationBox.SelectedItem?.ToString();
        var stations = new[] { "Alle zenders" }.Concat(_stations.Select(x => x.Name))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        UnfilledStationBox.ItemsSource = stations;
        UnfilledStationBox.SelectedItem = stations.FirstOrDefault(x => x.Equals(old, StringComparison.OrdinalIgnoreCase))
            ?? stations.FirstOrDefault(x => x.Equals(CurrentStation, StringComparison.OrdinalIgnoreCase))
            ?? stations.FirstOrDefault();
    }

    static bool IsMusicBlockPlanningError188(PlaylistItem item)
        => item.IsPlanningError
           && item.Type.Equals("FOUT", StringComparison.OrdinalIgnoreCase)
           && item.Source.Equals("Plannerfout", StringComparison.OrdinalIgnoreCase)
           && !string.IsNullOrWhiteSpace(item.PlanningBlockName)
           && item.PlanningPositionOrder > 0;

    MusicBlockPosition? ResolveErrorPosition188(PlaylistItem error)
    {
        if (error.PlanningBlockName.Equals("Random uit map", StringComparison.OrdinalIgnoreCase))
        {
            return new MusicBlockPosition
            {
                BlockNumber = Math.Max(1, error.PlanningBlockNumber),
                Order = Math.Max(1, error.PlanningPositionOrder),
                IncludeFolders = error.PlanningIncludeFolders,
                MinEnergy = 1,
                MaxEnergy = 5,
                MaxDurationSeconds = 24 * 60 * 60,
                Notes = "Audit Random uit map"
            };
        }

        var block = _musicBlocks.FirstOrDefault(x => x.Name.Equals(error.PlanningBlockName, StringComparison.OrdinalIgnoreCase));
        return block?.Positions.FirstOrDefault(x => x.BlockNumber == error.PlanningBlockNumber && x.Order == error.PlanningPositionOrder);
    }

    List<Song> BaseCandidatesForError188(HourBlock hour, PlaylistItem error, MusicBlockPosition? position)
    {
        if (error.PlanningBlockName.Equals("Random uit map", StringComparison.OrdinalIgnoreCase))
            return CandidateItemsInExactFolder(error.PlanningIncludeFolders).DistinctBy(x => x.Id).ToList();
        if (position is null) return new List<Song>();

        // Neem ook kandidaten uit echte AlternateCategoryFallback-regels mee. Als de primaire
        // map leeg is maar een fallbackbron volledig door regels wordt geblokkeerd, moet dit
        // rapport terecht als 'mislukt door regels' classificeren en niet als 'lege bron'.
        return CandidateSongs(position, error.Start)
            .Concat(AlternateCategoryCandidateGroups186(position, error.Start, hour.Station, hour).SelectMany(x => x.Songs))
            .DistinctBy(x => x.Id)
            .ToList();
    }

    UnfilledMusicPositionRow188 BuildUnfilledPositionRow188(HourBlock hour, PlaylistItem error, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var position = ResolveErrorPosition188(error);
        var candidates = BaseCandidatesForError188(hour, error, position);

        // 1.4.89 performance: historie, muzieksnapshot en volledige regelcatalogus worden
        // één keer per lege positie opgebouwd i.p.v. opnieuw voor iedere kandidaat.
        var previous = PlannedItemsBefore(error.Start, hour.Station, hour).ToList();
        var previousMusic = PreviousMusicSongs(previous);
        var fastSnapshot = BuildPlanningFastSnapshot(previous, previousMusic, error.Start);
        var flattenedRules = _ruleGroups.SelectMany(g => FlattenRuleGroupWithDepth(g, 0)).ToList();

        var evaluated = new List<(Song Song, List<string> Blocks, bool Passes, IReadOnlyList<SchedulerRule> ActiveRules)>();
        var reasonCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var song in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var activeRules = ActiveRules(error.Start, song, hour.Station, hour, flattenedRules).ToList();
            var blocks = ExplainHardRuleBlocks(song, error.Start, hour.Station, hour, previous, activeRules);
            var passes = blocks.Count == 0 && PassesHardRules(song, error.Start, hour.Station, hour, previous, previousMusic, fastSnapshot, activeRules);
            if (!passes && blocks.Count == 0) blocks.Add("Interne plannerbeperking: kandidaat faalt de finale hard-rule evaluator.");
            if (!passes)
            {
                foreach (var reason in blocks)
                {
                    var compact = CompactReason186(reason);
                    if (string.IsNullOrWhiteSpace(compact)) compact = "andere regel";
                    reasonCounts[compact] = reasonCounts.TryGetValue(compact, out var count) ? count + 1 : 1;
                }
            }
            evaluated.Add((song, blocks, passes, activeRules));
        }

        var blockedCount = evaluated.Count(x => !x.Passes);
        var validCount = evaluated.Count(x => x.Passes);
        var failedByRules = candidates.Count > 0 && blockedCount == candidates.Count;
        string failureType;
        if (failedByRules) failureType = "Mislukt door regels";
        else if (candidates.Count == 0) failureType = "Bron / positie / metadata";
        else if (validCount > 0) failureType = "Planner had geldige alternatieven – automatisch herstelbaar";
        else failureType = "Niet geclassificeerd";

        var topReason = reasonCounts.OrderByDescending(x => x.Value).ThenBy(x => x.Key)
            .Select(x => $"{x.Value}× {x.Key}").FirstOrDefault();
        if (string.IsNullOrWhiteSpace(topReason) && validCount > 0) topReason = $"{validCount} geldige kandidaat/kandidaten beschikbaar";
        if (string.IsNullOrWhiteSpace(topReason)) topReason = error.ErrorReason;
        if (string.IsNullOrWhiteSpace(topReason)) topReason = "—";

        var detail = new StringBuilder();
        detail.AppendLine($"Playlist: {hour.HourStart:dd/MM/yyyy HH:00} • {hour.Station}");
        detail.AppendLine($"Uurtemplate: {hour.TemplateName}");
        detail.AppendLine($"Muziekblok: {error.PlanningBlockName} • blok {error.PlanningBlockNumber} • positie {error.PlanningPositionOrder}");
        detail.AppendLine($"Bron: {error.PlanningIncludeFolders}");
        detail.AppendLine();
        detail.AppendLine($"Kandidaten na map/positie-eisen: {candidates.Count}");
        detail.AppendLine($"Door regels geblokkeerd: {blockedCount}");
        detail.AppendLine($"Regelgeldige kandidaten: {validCount}");
        detail.AppendLine($"Classificatie: {failureType}");
        detail.AppendLine($"Plannerfout: {error.ErrorReason}");

        if (validCount > 0)
        {
            detail.AppendLine();
            detail.AppendLine("⚠ DEZE POSITIE HAD EEN GELDIGE SONG KUNNEN KRIJGEN.");
            detail.AppendLine("Vanaf v1.4.91 wordt deze positie automatisch ingevuld zodra minstens één kandidaat de finale harde-regelcontrole haalt; score is alleen rangorde.");
        }

        if (reasonCounts.Count > 0)
        {
            detail.AppendLine();
            detail.AppendLine("AFWIJSREDENEN");
            foreach (var reason in reasonCounts.OrderByDescending(x => x.Value).ThenBy(x => x.Key))
                detail.AppendLine($"{reason.Value}× {reason.Key}");
        }

        detail.AppendLine();
        detail.AppendLine("KANDIDATENANALYSE (max. 20 zichtbaar; aantallen hierboven zijn over de volledige bron)");
        var detailLimit = Math.Max(50, Math.Min(_settings.CandidatePoolSize, 250));
        var detailRows = evaluated.Take(detailLimit)
            .Select(x => new
            {
                x.Song, x.Blocks, x.Passes,
                // Achtergrondanalyse mag geen StationProfile aanmaken via Song.GetProfile.
                // Deze lichte basisrang is uitsluitend voor de volgorde in dit rapport;
                // de volledige plannerscore zie je in Playlists > kandidaatanalyse.
                RankScore = x.Song.Priority + (x.Song.Energy * 3.0) + ((Math.Clamp(x.Song.PlanningWeight, 0, 1000) - 100) * 0.12)
            })
            .OrderByDescending(x => x.Passes)
            .ThenByDescending(x => x.RankScore)
            .Take(20)
            .ToList();
        var rank = 1;
        foreach (var row in detailRows)
        {
            detail.AppendLine($"{rank++}. {row.Song.Artist} – {row.Song.Title} • {(row.Passes ? "GELDIG" : "GEBLOKKEERD")}");
            foreach (var reason in row.Blocks.Take(4)) detail.AppendLine("   - " + reason);
        }
        if (evaluated.Count == 0) detail.AppendLine("Geen kandidaten gevonden die de bron- en positie-eisen halen.");

        return new UnfilledMusicPositionRow188
        {
            When = error.Start,
            Station = hour.Station,
            HourTemplate = hour.TemplateName,
            MusicBlock = error.PlanningBlockName,
            BlockNumber = error.PlanningBlockNumber,
            PositionOrder = error.PlanningPositionOrder,
            Source = error.PlanningIncludeFolders,
            CandidateCount = candidates.Count,
            RuleBlockedCount = blockedCount,
            ValidCandidateCount = validCount,
            FailureType = failureType,
            TopReason = topReason,
            ErrorReason = error.ErrorReason,
            CandidateDetails = detail.ToString(),
            FailedByRules = failedByRules,
            Hour = hour,
            ErrorItem = error
        };
    }

    async void AnalyzeUnfilledPositions_Click(object sender, RoutedEventArgs e)
    {
        if (_unfilledAnalysisRunning189) return;
        PopulateUnfilledPositionStations188();
        var station = UnfilledStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var start = (UnfilledFromPicker.SelectedDate ?? PlanningDate.Date.AddDays(-7)).Date;
        var end = (UnfilledToPicker.SelectedDate ?? PlanningDate.Date).Date;
        if (end < start) (start, end) = (end, start);
        var onlyRules = UnfilledOnlyRulesCheck.IsChecked == true;

        // Eerst uitsluitend echte FOUT-posities verzamelen. Dit is snel en voorkomt dat
        // gewone gevulde muziekposities opnieuw door de volledige rule-engine gaan.
        var jobs = ExposureHours186(station, start, end)
            .SelectMany(hour => hour.Items.Where(IsMusicBlockPlanningError188).Select(error => (Hour: hour, Error: error)))
            .OrderBy(x => x.Error.Start)
            .ToList();

        _unfilledAnalysisCts189?.Cancel();
        _unfilledAnalysisCts189?.Dispose();
        _unfilledAnalysisCts189 = new CancellationTokenSource();
        var token = _unfilledAnalysisCts189.Token;
        _unfilledAnalysisRunning189 = true;
        if (UnfilledAnalyzeButton189 is not null) UnfilledAnalyzeButton189.IsEnabled = false;
        if (UnfilledCancelButton189 is not null) UnfilledCancelButton189.IsEnabled = true;
        if (UnfilledProgress189 is not null) { UnfilledProgress189.Minimum = 0; UnfilledProgress189.Maximum = Math.Max(1, jobs.Count); UnfilledProgress189.Value = 0; }
        _unfilledMusicPositions188.Clear();

        if (jobs.Count == 0)
        {
            UnfilledPositionsStatusText.Text = $"Geen niet-ingevulde muziekblokposities gevonden voor {start:dd/MM/yyyy}–{end:dd/MM/yyyy}.";
            FinishUnfilledAnalysis189();
            return;
        }

        try
        {
            var progress = new Progress<(int Done, int Total, DateTime When, int Candidates)>(p =>
            {
                if (UnfilledProgress189 is not null) UnfilledProgress189.Value = p.Done;
                UnfilledPositionsStatusText.Text = $"Analyse {p.Done}/{p.Total} ({(100.0 * p.Done / Math.Max(1, p.Total)):0}%) • {p.When:dd/MM HH:mm} • laatste positie: {p.Candidates} kandidaten. Je kunt dit annuleren; Rotation One blijft bruikbaar.";
            });

            var rows = await Task.Run(() =>
            {
                var result = new List<UnfilledMusicPositionRow188>(jobs.Count);
                for (var i = 0; i < jobs.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var row = BuildUnfilledPositionRow188(jobs[i].Hour, jobs[i].Error, token);
                    result.Add(row);
                    ((IProgress<(int Done, int Total, DateTime When, int Candidates)>)progress).Report((i + 1, jobs.Count, row.When, row.CandidateCount));
                }
                return result;
            }, token);

            var allRows = rows.OrderBy(x => x.When).ThenBy(x => x.Station).ThenBy(x => x.BlockNumber).ThenBy(x => x.PositionOrder).ToList();
            // 1.4.91: "regel/selectiefouten" omvat óók posities waar geldige kandidaten
            // bestonden. Die waren in 1.4.89 juist verborgen door de standaardfilter.
            var visibleRows = onlyRules ? allRows.Where(x => x.FailedByRules || x.ValidCandidateCount > 0).ToList() : allRows;
            foreach (var row in visibleRows) _unfilledMusicPositions188.Add(row);

            var ruleFailures = allRows.Count(x => x.FailedByRules);
            var sourceFailures = allRows.Count(x => x.CandidateCount == 0);
            var recoverable = allRows.Count(x => x.ValidCandidateCount > 0);
            var otherFailures = allRows.Count - ruleFailures - sourceFailures - recoverable;
            UnfilledPositionsStatusText.Text = $"Klaar • {allRows.Count} lege muziekpositie(s) • {ruleFailures} puur door regels • {sourceFailures} bron/positie/metadata • {recoverable} had geldige alternatieven • {Math.Max(0, otherFailures)} andere. {(onlyRules ? "Filter: regelblokkeringen + herstelbare selectiefouten." : "Alle oorzaken zichtbaar.")}";
        }
        catch (OperationCanceledException)
        {
            UnfilledPositionsStatusText.Text = "Analyse geannuleerd. De reeds bestaande playlists zijn niet gewijzigd.";
        }
        catch (Exception ex)
        {
            UnfilledPositionsStatusText.Text = "Analyse kon niet worden voltooid: " + ex.Message;
        }
        finally
        {
            FinishUnfilledAnalysis189();
        }
    }

    void CancelUnfilledAnalysis189_Click(object sender, RoutedEventArgs e)
    {
        if (!_unfilledAnalysisRunning189) return;
        UnfilledPositionsStatusText.Text = "Analyse wordt geannuleerd…";
        _unfilledAnalysisCts189?.Cancel();
    }

    void FinishUnfilledAnalysis189()
    {
        _unfilledAnalysisRunning189 = false;
        if (UnfilledAnalyzeButton189 is not null) UnfilledAnalyzeButton189.IsEnabled = true;
        if (UnfilledCancelButton189 is not null) UnfilledCancelButton189.IsEnabled = false;
        _unfilledAnalysisCts189?.Dispose();
        _unfilledAnalysisCts189 = null;
    }

    UnfilledMusicPositionRow188? SelectedUnfilledPosition188() => UnfilledPositionsGrid?.SelectedItem as UnfilledMusicPositionRow188;

    void UnfilledShowCandidateAnalysis_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedUnfilledPosition188();
        if (row is null) return;
        ShowAuditText186($"Niet ingevulde positie — {row.When:dd/MM HH:mm} — {row.MusicBlock} #{row.PositionOrder}", row.CandidateDetails);
    }

    void UnfilledOpenPlaylist_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedUnfilledPosition188();
        if (row is null) return;

        var stationItem = StationBox.Items.Cast<object>().FirstOrDefault(x => StationNamesEqual(x?.ToString(), row.Station));
        if (stationItem is not null && !StationNamesEqual(CurrentStation, row.Station)) StationBox.SelectedItem = stationItem;
        if (PlanningDatePicker.SelectedDate?.Date != row.When.Date) PlanningDatePicker.SelectedDate = row.When.Date;

        var hour = _hours.FirstOrDefault(x => x.HourStart.Hour == row.When.Hour && StationNamesEqual(x.Station, row.Station));
        if (hour is null)
        {
            System.Windows.MessageBox.Show("Deze playlistpositie kon niet in de huidige werkcontext worden geopend.", "Niet ingevulde positie", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MainTabs.SelectedItem = PlaylistsTab;
        HoursGrid.SelectedItem = hour;
        HoursGrid.ScrollIntoView(hour);
        var error = hour.Items.FirstOrDefault(x => IsMusicBlockPlanningError188(x)
            && x.PlanningBlockName.Equals(row.MusicBlock, StringComparison.OrdinalIgnoreCase)
            && x.PlanningBlockNumber == row.BlockNumber
            && x.PlanningPositionOrder == row.PositionOrder);
        if (error is not null)
        {
            PlaylistGrid.SelectedItem = error;
            PlaylistGrid.ScrollIntoView(error);
            UpdatePlaylistSelectionAnalysis(error);
        }
    }

    void UnfilledReplan_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedUnfilledPosition188();
        if (row is null) return;
        UnfilledOpenPlaylist_Click(sender, e);
        if (HoursGrid.SelectedItem is HourBlock && PlaylistGrid.SelectedItem is PlaylistItem item && item.IsPlanningError)
        {
            ReplanSelectedError_Click(sender, e);
            AnalyzeUnfilledPositions_Click(sender, e);
        }
    }
}

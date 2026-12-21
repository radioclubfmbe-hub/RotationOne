using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.91: een FOUT-muziekpositie is geen eindresultaat zolang er nog minstens één
    // kandidaat is die de finale harde-regelcontrole doorstaat. Score is uitsluitend
    // een rangorde: ook een negatieve score blijft volledig planbaar.
    bool TryRepairPlanningError190(HourBlock hour, PlaylistItem error, out Song? selectedSong, out string result)
    {
        selectedSong = null;
        result = "";
        if (!IsMusicBlockPlanningError188(error))
        {
            result = "Geen herstelbare muziekblokfout.";
            return false;
        }

        var position = ResolveErrorPosition188(error);
        if (position is null)
        {
            error.ErrorReason = "De oorspronkelijke muziektemplate/map of positie bestaat niet meer.";
            result = error.ErrorReason;
            return false;
        }

        var reservedSongIds = hour.Items
            .Where(x => !ReferenceEquals(x, error) && !x.IsPlanningError && x.SongId.HasValue && x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase))
            .Select(x => x.SongId!.Value)
            .ToHashSet();
        var isRandomFolder = error.PlanningBlockName.Equals("Random uit map", StringComparison.OrdinalIgnoreCase);

        List<Song> candidates;
        if (isRandomFolder)
        {
            candidates = BuildRandomFolderCandidatePool(error.PlanningIncludeFolders, error.Start, hour.Station, hour)
                .Where(x => !reservedSongIds.Contains(x.Id))
                .ToList();
            selectedSong = SelectRandomRuleAwareCandidate(candidates);
        }
        else
        {
            // BuildCandidatePool bevat uitsluitend kandidaten die PassesHardRules halen en
            // is al op score gesorteerd. Geen tweede revalidatie en vooral GEEN scoregrens.
            candidates = BuildCandidatePool(position, error.Start, hour.Station, hour)
                .Where(x => !reservedSongIds.Contains(x.Id))
                .ToList();

            // Safety-net: als de snelle pool onverwacht leeg is, scan de volledige primaire
            // bron + fallbackbronnen. Ook hier is een negatieve score gewoon geldig.
            if (candidates.Count == 0)
                candidates = ExhaustiveValidCandidates189(position, error.Start, hour.Station, hour)
                    .Where(x => !reservedSongIds.Contains(x.Id))
                    .ToList();

            selectedSong = SelectBestCandidate(candidates, error.Start, hour.Station, hour);
        }

        if (selectedSong is null)
        {
            error.ErrorReason = isRandomFolder
                ? ExplainNoRandomFolderCandidate(error.PlanningIncludeFolders, error.Start, hour.Station, hour)
                : ExplainNoCandidate(position, error.Start, hour.Station, hour);
            result = error.ErrorReason;
            return false;
        }

        var index = hour.Items.IndexOf(error);
        if (index < 0)
        {
            result = "FOUT-item bestaat niet meer in het uur.";
            return false;
        }

        var originalDuration = error.Duration;
        var replacement = new PlaylistItem
        {
            SongId = selectedSong.Id,
            Start = error.Start,
            Type = isRandomFolder ? (string.IsNullOrWhiteSpace(selectedSong.ItemType) ? "Muziek" : selectedSong.ItemType) : "Muziek",
            Artist = selectedSong.Artist,
            Title = selectedSong.Title,
            Category = selectedSong.Category,
            Duration = selectedSong.Duration,
            Station = hour.Station,
            FileName = ResolveSongAudioPath(selectedSong),
            Source = isRandomFolder
                ? $"Random uit map – {error.PlanningIncludeFolders}"
                : $"{error.PlanningBlockName} – blok {error.PlanningBlockNumber}",
            PlanningBlockName = error.PlanningBlockName,
            PlanningBlockNumber = error.PlanningBlockNumber,
            PlanningPositionOrder = error.PlanningPositionOrder,
            PlanningIncludeFolders = error.PlanningIncludeFolders,
            PlanningContext = string.IsNullOrWhiteSpace(error.PlanningContext) ? NextMusicPlanningContext(hour) : error.PlanningContext
        };

        // Belangrijk voor opeenvolgende zero-duration FOUT-items: verschuif op collectievolgorde,
        // niet alleen op Start > originalStart. Anders kunnen positie 20/21/22 op exact dezelfde
        // kloktijd blijven staan nadat positie 19 is hersteld.
        var tail = hour.Items.Skip(index + 1).ToList();
        var delta = replacement.Duration - originalDuration;
        foreach (var item in tail)
        {
            // Een echte vaste klokanker stopt de reflow. Een FOUT-item is technisch Locked,
            // maar is inhoudelijk juist een nog te plannen muziekpositie en moet dus mee schuiven.
            if (item.Locked && !item.IsPlanningError) break;
            if (!item.Locked || item.IsPlanningError) item.Start = item.Start.Add(delta);
        }

        hour.Items[index] = replacement;
        SortHour(hour);
        result = $"{selectedSong.Artist} – {selectedSong.Title}";
        return true;
    }

    int AutoRepairPlanningErrorsInHour190(HourBlock hour, bool rebuildImaging)
    {
        var repaired = 0;
        for (var pass = 0; pass < 6; pass++)
        {
            var errors = hour.Items.Where(IsMusicBlockPlanningError188).OrderBy(x => x.Start).ThenBy(x => x.PlanningPositionOrder).ToList();
            if (errors.Count == 0) break;
            var changed = false;
            foreach (var error in errors)
            {
                if (!hour.Items.Contains(error)) continue;
                if (!TryRepairPlanningError190(hour, error, out var song, out _)) continue;
                repaired++;
                changed = true;
                AppendPlanningLog($"AUTO-HERSTEL 1.4.91: {error.ErrorLocation} → {song!.Artist} – {song.Title}\n");
            }
            if (!changed) break;
        }

        if (repaired > 0 && rebuildImaging)
        {
            ApplyStationJinglePlanning(hour);
            EnsureTuneOfWeekPair(hour);
            RepairListNumberJingleTimingAfterImaging(hour);
            ProtectTuneOfWeekPair186(hour);
            SortHour(hour);
        }
        return repaired;
    }

    IEnumerable<HourBlock> MutableStationHours190(string station, DateTime start, DateTime end)
    {
        // Voor het actieve station is _periodPlans de live/nieuwste werkset (Plan periode
        // schrijft hier rechtstreeks in). Gebruik die dus vóór een eventueel oudere snapshot
        // in _periodPlansByStation.
        if (StationNamesEqual(station, _activeStationContext))
        {
            var found = false;
            foreach (var day in _periodPlans.Where(x => x.Key.Date >= start.Date && x.Key.Date <= end.Date).OrderBy(x => x.Key))
            {
                foreach (var hour in day.Value.Where(x => StationNamesEqual(x.Station, station)).OrderBy(x => x.HourStart))
                {
                    found = true;
                    yield return hour;
                }
            }
            if (!found)
            {
                foreach (var hour in _hours.Where(x => x.HourStart.Date >= start.Date && x.HourStart.Date <= end.Date && StationNamesEqual(x.Station, station)).OrderBy(x => x.HourStart))
                    yield return hour;
            }
            yield break;
        }

        if (_periodPlansByStation.TryGetValue(station, out var stored))
            foreach (var day in stored.Where(x => x.Key.Date >= start.Date && x.Key.Date <= end.Date).OrderBy(x => x.Key))
                foreach (var hour in day.Value.OrderBy(x => x.HourStart))
                    yield return hour;
    }

    void SyncRepairedStationContext190(string station)
    {
        if (!StationNamesEqual(station, _activeStationContext)) return;

        // Als alleen de huidige dag in _hours actief was, leg die eerst vast als live dag.
        if (_periodPlans.Count == 0 && _hours.Count > 0 && _hours.All(h => StationNamesEqual(h.Station, station)))
            _periodPlans[PlanningDate.Date] = _hours.Select(CloneHour).ToList();

        // Schrijf de gerepareerde live werkset terug naar de stationssnapshot, niet andersom.
        _periodPlansByStation[station] = _periodPlans.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Where(h => StationNamesEqual(h.Station, station)).Select(CloneHour).ToList());

        if (_periodPlans.TryGetValue(PlanningDate.Date, out var currentDay))
        {
            _hours.Clear();
            foreach (var hour in currentDay.Select(CloneHour)) _hours.Add(hour);
            if (_hours.Count > 0)
            {
                var selectedIndex = HoursGrid.SelectedIndex;
                HoursGrid.SelectedIndex = Math.Clamp(selectedIndex < 0 ? 0 : selectedIndex, 0, _hours.Count - 1);
                if (HoursGrid.SelectedItem is HourBlock selected) PlaylistGrid.ItemsSource = selected.Items;
            }
        }
    }

    async Task<(int Repaired, int Remaining)> RepairPeriodErrors190Async(string stationSelection, DateTime start, DateTime end)
    {
        if (end < start) (start, end) = (end, start);
        var stations = stationSelection.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)
            ? _periodPlansByStation.Keys.OrderBy(x => x).ToList()
            : new List<string> { stationSelection };
        if (stations.Count == 0 && !string.IsNullOrWhiteSpace(CurrentStation)) stations.Add(CurrentStation);

        var jobs = stations.SelectMany(st => MutableStationHours190(st, start, end).Select(h => (Station: st, Hour: h)))
            .OrderBy(x => x.Hour.HourStart).ToList();
        var total = Math.Max(1, jobs.Count);
        var repaired = 0;

        BeginPlanningProgress($"Fouten opnieuw plannen • {start:dd/MM/yyyy}–{end:dd/MM/yyyy}");
        try
        {
            for (var i = 0; i < jobs.Count; i++)
            {
                _planningCts!.Token.ThrowIfCancellationRequested();
                repaired += AutoRepairPlanningErrorsInHour190(jobs[i].Hour, rebuildImaging: true);
                UpdatePlanningProgress(i + 1, total, $"Fouten opnieuw plannen • {jobs[i].Station} • {jobs[i].Hour.HourStart:dd/MM HH:00} • {repaired} hersteld");
                if (i % 2 == 0) await Dispatcher.Yield(DispatcherPriority.Background);
            }

            foreach (var station in stations) SyncRepairedStationContext190(station);
            if (!string.IsNullOrWhiteSpace(_currentProjectPath))
            {
                try { SaveProjectToPath(_currentProjectPath, false); } catch { }
            }

            var remaining = stations.Sum(st => MutableStationHours190(st, start, end).Sum(h => h.Items.Count(IsMusicBlockPlanningError188)));
            StatusText.Text = $"Fouten opnieuw plannen klaar • {repaired} positie(s) automatisch ingevuld • {remaining} echte fout(en) zonder geldige kandidaat blijven over.";
            PlaylistGrid.Items.Refresh();
            return (repaired, remaining);
        }
        finally
        {
            EndPlanningProgress();
        }
    }

    async void ReplanPeriodErrors190_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is not null) return;
        var start = (PeriodStartPicker.SelectedDate ?? PlanningDate.Date).Date;
        var end = (PeriodEndPicker.SelectedDate ?? start).Date;
        try
        {
            await RepairPeriodErrors190Async(CurrentStation, start, end);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Fouten opnieuw plannen geannuleerd. Reeds herstelde posities blijven behouden.";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "Fouten opnieuw plannen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    async void ReplanUnfilledPeriod190_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is not null || _unfilledAnalysisRunning189) return;
        var station = UnfilledStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var start = (UnfilledFromPicker.SelectedDate ?? PlanningDate.Date.AddDays(-7)).Date;
        var end = (UnfilledToPicker.SelectedDate ?? PlanningDate.Date).Date;
        try
        {
            await RepairPeriodErrors190Async(station, start, end);
            AnalyzeUnfilledPositions_Click(sender, e);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Herstel geannuleerd. Reeds opgeloste foutposities blijven ingevuld.";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "Fouten opnieuw plannen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

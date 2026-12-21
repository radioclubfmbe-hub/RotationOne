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
    // 1.4.92: een deel van één werkdag kan onafhankelijk worden verwijderd en opnieuw
    // gepland. Uren buiten de selectie blijven onaangeroerd. De selectie is inclusief:
    // 13:00 t.e.m. 16:00 betekent de uurblokken 13, 14, 15 en 16.
    (int StartHour, int EndHour) SelectedDayHourRange192()
    {
        var start = DayRangeStartHourBox?.SelectedIndex ?? 0;
        var end = DayRangeEndHourBox?.SelectedIndex ?? start;
        start = Math.Clamp(start, 0, 23);
        end = Math.Clamp(end, 0, 23);
        if (end < start) (start, end) = (end, start);
        return (start, end);
    }

    List<HourBlock> SelectedDayHours192()
    {
        var date = PlanningDate.Date;
        var (start, end) = SelectedDayHourRange192();
        return _hours
            .Where(h => h.HourStart.Date == date && h.HourStart.Hour >= start && h.HourStart.Hour <= end)
            .OrderBy(h => h.HourStart)
            .ToList();
    }

    void RefreshSelectedHourAssignments192(IReadOnlyList<HourBlock> hours)
    {
        // Als de gebruiker tussen verwijderen en herplannen het rooster of een templatekoppeling
        // heeft aangepast, neem voor uitsluitend de gekozen uren de actuele toewijzing over.
        var fresh = BuildHoursForDate(PlanningDate.Date).ToDictionary(h => h.HourStart.Hour);
        foreach (var hour in hours)
        {
            if (!fresh.TryGetValue(hour.HourStart.Hour, out var updated)) continue;
            hour.TemplateName = updated.TemplateName;
            hour.MusicTemplateName = updated.MusicTemplateName;
            hour.TransitionTemplateName = updated.TransitionTemplateName;
            hour.BoundaryMinute = updated.BoundaryMinute;
            hour.ForceNextHour = updated.ForceNextHour;
            hour.Command = updated.Command;
        }
    }

    static List<List<PlaylistItem>> SnapshotHourItems192(IEnumerable<HourBlock> hours)
        => hours.Select(h => h.Items.Select(Clone).ToList()).ToList();

    static void RestoreHourItems192(IReadOnlyList<HourBlock> hours, IReadOnlyList<List<PlaylistItem>> snapshot)
    {
        for (var i = 0; i < Math.Min(hours.Count, snapshot.Count); i++)
        {
            hours[i].Items.Clear();
            foreach (var item in snapshot[i]) hours[i].Items.Add(Clone(item));
        }
    }

    void SaveCurrentDayRangeState192()
    {
        // Bewaar de volledige dagcache, maar verander uitsluitend de items die hierboven
        // expliciet zijn aangepast. Zo blijven uurtemplates en alle uren buiten de selectie intact.
        _periodPlans[PlanningDate.Date] = _hours.Select(CloneHour).ToList();
    }

    void RefreshHourRangeUi192(IReadOnlyList<HourBlock> changedHours)
    {
        if (HoursGrid.SelectedItem is HourBlock selected && changedHours.Contains(selected))
        {
            PlaylistGrid.ItemsSource = selected.Items;
            PlaylistGrid.Items.Refresh();
            HourSummaryText.Text = $"{selected.Items.Count} items • uurtemplate {selected.TemplateName} • muziekblok {selected.MusicTemplateName}";
        }
        HoursGrid.Items.Refresh();
        RefreshPlaylistCoverage196();
    }

    void DeleteSelectedHourRange192_Click(object sender, RoutedEventArgs e)
    {
        PrepareTemplateEditorsForPlanning();
        var date = PlanningDate.Date;
        var (start, end) = SelectedDayHourRange192();
        var hours = SelectedDayHours192();
        if (hours.Count == 0)
        {
            System.Windows.MessageBox.Show("Er zijn geen uurblokken voor deze selectie. Klik eerst op 'Bouw dag'.", "Uren verwijderen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = System.Windows.MessageBox.Show(
            $"Playlistitems verwijderen op {date:dd/MM/yyyy} van {start:00}:00 t.e.m. {end:00}:59?\n\n" +
            "Alleen deze uurblokken worden leeggemaakt. Uren vóór en na de selectie, uurtemplates en muziektemplatekoppelingen blijven behouden.",
            "Geselecteerde uren verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;

        var removedItems = hours.Sum(h => h.Items.Count);
        foreach (var hour in hours) hour.Items.Clear();
        SaveCurrentDayRangeState192();
        RefreshHourRangeUi192(hours);
        AppendPlanningLog($"Uurselectie verwijderd: {date:dd/MM/yyyy} • {start:00}:00 t.e.m. {end:00}:59 • {removedItems} items. Overige uren behouden.\n");
        StatusText.Text = $"{date:dd/MM/yyyy} • {start:00}:00–{end:00}:59 verwijderd • {hours.Count} uurblokken leeg • overige uren ongewijzigd.";
    }

    async void PlanSelectedHourRange192_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is not null)
        {
            StatusText.Text = "Er loopt al een planning. Annuleer die eerst of wacht tot ze klaar is.";
            return;
        }

        PrepareTemplateEditorsForPlanning();
        var date = PlanningDate.Date;
        var (start, end) = SelectedDayHourRange192();
        var hours = SelectedDayHours192();
        if (hours.Count == 0)
        {
            System.Windows.MessageBox.Show("Er zijn geen uurblokken voor deze selectie. Klik eerst op 'Bouw dag'.", "Uren plannen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (hours.Any(h => h.Items.Count > 0))
        {
            var overwrite = System.Windows.MessageBox.Show(
                $"Minstens één uur tussen {start:00}:00 en {end:00}:59 bevat al playlistitems.\n\n" +
                "Opnieuw plannen vervangt uitsluitend de geselecteerde uren. Alle andere uren blijven staan. Doorgaan?",
                "Geselecteerde uren opnieuw plannen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (overwrite != MessageBoxResult.Yes) return;
        }

        // Pas na de bestaande bevestiging naar de serverqueue sturen. Zo behoudt remote
        // exact dezelfde "alleen geselecteerde uren vervangen"-veiligheid als lokaal.
        if (await QueueServerPlanning1516Async("Range", date, date, start, end)) return;

        BeginHighPerformancePlanning193();

        // Neem eventuele rooster-/templatewijzigingen mee zonder de overige uren opnieuw op te bouwen.
        RefreshSelectedHourAssignments192(hours);
        var original = SnapshotHourItems192(hours);
        List<List<PlaylistItem>>? best = null;
        var bestScore = double.PositiveInfinity;
        var variants = Math.Clamp(_settings.PlanningVariants, 1, 50);
        var totalSteps = Math.Max(1, variants * hours.Count);
        var completed = 0;
        var deferComingUpHooks193 = _settings.TurboPlanning && variants > 1;
        var uiYieldInterval193 = PlanningUiYieldInterval193();

        BeginPlanningProgress($"Uren plannen • {date:dd/MM/yyyy} • {start:00}:00–{end:00}:59");
        BeginBulkPlanningLog();
        try
        {
            await PrepareHookCacheForHoursAsync(hours, _planningCts!.Token, $"Uurselectie {date:dd/MM/yyyy} {start:00}-{end:00}");
            await Dispatcher.Yield(DispatcherPriority.Render);

            for (var variant = 1; variant <= variants; variant++)
            {
                _planningCts.Token.ThrowIfCancellationRequested();

                // Iedere variant begint met lege geselecteerde uren. Uren buiten de selectie
                // worden nooit gewist en vormen dus normale planningscontext voor de selectie.
                foreach (var hour in hours) hour.Items.Clear();

                for (var i = 0; i < hours.Count; i++)
                {
                    _planningCts.Token.ThrowIfCancellationRequested();
                    var hour = hours[i];
                    UpdatePlanningProgress(completed, totalSteps,
                        $"{date:dd/MM/yyyy} • variant {variant}/{variants} • uur {hour.HourText} starten ({i + 1}/{hours.Count})");
                    if (!deferComingUpHooks193 || i % uiYieldInterval193 == 0)
                        await Dispatcher.Yield(DispatcherPriority.Background);

                    PlanHour(hour, false);
                    if (!deferComingUpHooks193)
                    {
                        await PrepareComingUpHooksForPlannedHoursAsync(new[] { hour }, _planningCts.Token,
                            $"Uurselectie {date:dd/MM/yyyy} • {hour.HourText} • coming up");
                        FinalizeComingUpHooksInHour171(hour);
                    }
                    if (!deferComingUpHooks193)
                        AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);
                    completed++;
                    UpdatePlanningProgress(completed, totalSteps,
                        $"{date:dd/MM/yyyy} • variant {variant}/{variants} • uur {hour.HourText} • {hour.Items.Count} items");
                    if (!deferComingUpHooks193 || (i + 1) % uiYieldInterval193 == 0 || i + 1 == hours.Count)
                        await Dispatcher.Yield(DispatcherPriority.Background);
                }

                // De overige uren zijn voor elke variant identiek. ScorePlannedDay kan dus
                // veilig de volledige dag scoren; alleen de geselecteerde uren verschillen.
                var score = ScorePlannedDay();
                if (score < bestScore)
                {
                    bestScore = score;
                    best = SnapshotHourItems192(hours);
                }
            }

            if (best is not null) RestoreHourItems192(hours, best);
            if (deferComingUpHooks193)
            {
                await PrepareComingUpHooksForPlannedHoursAsync(hours, _planningCts.Token,
                    $"Uurselectie {date:dd/MM/yyyy} • definitieve coming up");
                foreach (var hour in hours) FinalizeComingUpHooksInHour171(hour);
            }
            foreach (var hour in hours) AutoRepairPlanningErrorsInHour190(hour, rebuildImaging: true);

            SaveCurrentDayRangeState192();
            RefreshHourRangeUi192(hours);
            AppendPlanningLog($"Uurselectie gepland: {date:dd/MM/yyyy} • {start:00}:00 t.e.m. {end:00}:59 • {hours.Count} uren • {variants} variant(en) • score {bestScore:0.0}. Overige uren behouden.\n");
            StatusText.Text = $"Uurselectie gepland • {date:dd/MM/yyyy} • {start:00}:00–{end:00}:59 • {hours.Count} uren • overige uren ongewijzigd.";
            AutoCommitRemotePlanning1507("uurselectie");
        }
        catch (OperationCanceledException)
        {
            if (best is not null)
                RestoreHourItems192(hours, best);
            else
                RestoreHourItems192(hours, original);
            SaveCurrentDayRangeState192();
            RefreshHourRangeUi192(hours);
            StatusText.Text = "Uurselectieplanning geannuleerd • laatste volledige variant/originele toestand hersteld.";
        }
        catch (Exception ex)
        {
            RestoreHourItems192(hours, original);
            SaveCurrentDayRangeState192();
            RefreshHourRangeUi192(hours);
            System.Windows.MessageBox.Show(ex.Message, "Uurselectie plannen", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Uurselectieplanning gestopt door een fout • oorspronkelijke selectie hersteld.";
        }
        finally
        {
            var perf193 = EndHighPerformancePlanning193();
            if (!string.IsNullOrWhiteSpace(perf193)) AppendPlanningLog(perf193 + "\n");
            EndBulkPlanningLog();
            EndPlanningProgress();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    async void PlanMultipleStations_Click(object sender, RoutedEventArgs e)
    {
        if (_planningCts is not null)
        {
            StatusText.Text = "Er loopt al een planning. Annuleer die eerst of wacht tot ze klaar is.";
            return;
        }

        PrepareTemplateEditorsForPlanning();
        var stationNames = _stations
            .Select(x => x.Name?.Trim() ?? "")
            .Where(x => !string.IsNullOrWhiteSpace(x) && !IsGlobalStationName(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (stationNames.Count == 0)
        {
            WpfMessageBox.Show("Er zijn geen concrete stations gevonden om te plannen.", "Meerdere stations plannen");
            return;
        }

        var selectedStations = ShowMultiStationPlannerDialog(stationNames);
        if (selectedStations is null || selectedStations.Count == 0) return;

        var start = PeriodStartPicker.SelectedDate ?? PlanningDate.Date;
        var end = PeriodEndPicker.SelectedDate ?? start;
        if (end < start) (start, end) = (end, start);
        if (await QueueServerPlanning1516Async("MultiStation", start, end, 0, 23, selectedStations)) return;

        var originalStation = CurrentStation;
        var originalDate = PlanningDate;
        SaveActiveStationPlanningContext();

        var dayCount = (end.Date - start.Date).Days + 1;
        var variants = Math.Clamp(_settings.PlanningVariants, 1, 50);
        var totalSteps = Math.Max(1, selectedStations.Count * dayCount * variants * 24);
        var completedStations = new List<string>();
        var scoresByStation = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        BeginHighPerformancePlanning193();
        _buildingPeriod = true;
        BeginBulkPlanningLog();
        BeginPlanningProgress($"Meerdere stations plannen • {selectedStations.Count} stations • {start:dd/MM/yyyy}–{end:dd/MM/yyyy}");
        UpdatePlanningProgress(0, totalSteps, $"Voorbereiden • {selectedStations.Count} stations × {dayCount} dagen × {variants} varianten");
        await Dispatcher.Yield(DispatcherPriority.Render);

        try
        {
            for (var stationIndex = 0; stationIndex < selectedStations.Count; stationIndex++)
            {
                _planningCts!.Token.ThrowIfCancellationRequested();
                var station = selectedStations[stationIndex];
                ActivateStationForMultiPlan(station);

                // Elke zender krijgt een eigen periodecache. Daardoor kunnen regels, history,
                // templates, TOTH, Tune of the Week, imaging en traffic nooit tussen stations lekken.
                // Geplande dagen buiten de gekozen periode blijven onaangeroerd.
                var preservedDays = _periodPlans
                    .Where(kv => kv.Key.Date < start.Date || kv.Key.Date > end.Date)
                    .ToDictionary(kv => kv.Key, kv => kv.Value.Select(CloneHour).ToList());
                _periodPlans.Clear();
                foreach (var preserved in preservedDays) _periodPlans[preserved.Key] = preserved.Value;
                var stationScore = 0.0;

                for (var dayIndex = 0; dayIndex < dayCount; dayIndex++)
                {
                    _planningCts.Token.ThrowIfCancellationRequested();
                    var date = start.Date.AddDays(dayIndex);
                    _hours.Clear();
                    foreach (var hour in BuildHoursForDate(date)) _hours.Add(hour);
                    PreparePeriodHistoryCache(date);

                    var completedBase = ((stationIndex * dayCount) + dayIndex) * variants * 24;
                    var label = $"{station} • {date:dd/MM/yyyy} ({dayIndex + 1}/{dayCount}) • station {stationIndex + 1}/{selectedStations.Count}";
                    stationScore += await PlanCurrentDayVariantsAsync(false, _planningCts.Token, completedBase, totalSteps, label);
                    _periodPlans[date] = _hours.Select(CloneHour).ToList();
                    await Dispatcher.Yield(DispatcherPriority.Background);
                }

                SaveActiveStationPlanningContext();
                scoresByStation[station] = stationScore;
                completedStations.Add(station);
                AppendPlanningLog($"Multi-station: {station} klaar • {dayCount} dagen • score {stationScore:0.0}.\n");
            }
        }
        catch (OperationCanceledException)
        {
            SaveActiveStationPlanningContext();
            StatusText.Text = $"Multi-stationplanning geannuleerd • {completedStations.Count}/{selectedStations.Count} stations volledig bewaard.";
        }
        catch (Exception ex)
        {
            SaveActiveStationPlanningContext();
            WpfMessageBox.Show(ex.Message, "Multi-station planningsfout", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = $"Multi-stationplanning gestopt • {completedStations.Count}/{selectedStations.Count} stations volledig bewaard.";
        }
        finally
        {
            _buildingPeriod = false;
            ClearPeriodHistoryCache();
            var perf193 = EndHighPerformancePlanning193();
            if (!string.IsNullOrWhiteSpace(perf193)) AppendPlanningLog(perf193 + "\n");
            EndPlanningProgress();
            EndBulkPlanningLog();

            // Keer terug naar de context waarin de gebruiker gestart is; alle nieuw geplande
            // stations blijven in _periodPlansByStation bewaard en worden met het project opgeslagen.
            PlanningDatePicker.SelectedDate = originalDate.Date;
            ActivateStationForMultiPlan(originalStation);
        }

        if (completedStations.Count == selectedStations.Count)
        {
            var scoreText = string.Join(" • ", completedStations.Select(s => $"{s}: {scoresByStation.GetValueOrDefault(s):0.0}"));
            StatusText.Text = $"Multi-stationplanning klaar • {completedStations.Count} stations • {dayCount} dagen per station. {scoreText}";
            AutoCommitRemotePlanning1507("multi-stationplanning");
        }
    }

    void ActivateStationForMultiPlan(string station)
    {
        station = string.IsNullOrWhiteSpace(station) ? "Alle zenders" : station.Trim();
        var match = StationBox.Items.Cast<object>()
            .FirstOrDefault(x => StationNamesEqual(x?.ToString(), station));

        _switchingStationContext = true;
        try
        {
            if (match is not null) StationBox.SelectedItem = match;
            else if (IsGlobalStationName(station)) StationBox.SelectedItem = StationBox.Items.Cast<object>().FirstOrDefault(x => IsGlobalStationName(x?.ToString()));
        }
        finally { _switchingStationContext = false; }

        SwitchStationContext(station);
    }

    List<string>? ShowMultiStationPlannerDialog(IReadOnlyList<string> stations)
    {
        var dialog = new Window
        {
            Title = "Rotation One – meerdere stations plannen",
            Owner = this,
            Width = 520,
            Height = Math.Min(720, 250 + stations.Count * 34),
            MinWidth = 460,
            MinHeight = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(11, 19, 34)),
            Foreground = System.Windows.Media.Brushes.White
        };

        var root = new DockPanel { Margin = new Thickness(18) };
        dialog.Content = root;

        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(new TextBlock { Text = "Welke stations wil je in één batch plannen?", FontSize = 20, FontWeight = FontWeights.SemiBold });
        header.Children.Add(new TextBlock
        {
            Text = "Ieder station gebruikt zijn eigen rooster, uurtemplates, muziekblokken, Rules & Separation, TOTH, Tune of the Week, jingleplanning, traffic en eigen historie. Via RotationOne.Server worden meerdere stations vanaf 1.5.47 in geïsoleerde workers parallel gepland; binnen elk station blijven de uren strikt chronologisch zodat alle separation- en historyregels correct blijven. Lokale planning zonder server blijft veilig sequentieel.",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.75,
            Margin = new Thickness(0, 6, 0, 0)
        });
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var buttons = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        var leftButtons = new StackPanel { Orientation = Orientation.Horizontal };
        var allButton = new Button { Content = "Alles", MinWidth = 75, Margin = new Thickness(0, 0, 6, 0) };
        var noneButton = new Button { Content = "Geen", MinWidth = 75 };
        leftButtons.Children.Add(allButton); leftButtons.Children.Add(noneButton);
        buttons.Children.Add(leftButtons);
        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(rightButtons, Dock.Right);
        var planButton = new Button { Content = "Plan geselecteerde stations", MinWidth = 190, Margin = new Thickness(6, 0, 0, 0), IsDefault = true };
        var cancelButton = new Button { Content = "Annuleren", MinWidth = 90, Margin = new Thickness(6, 0, 0, 0), IsCancel = true };
        rightButtons.Children.Add(planButton); rightButtons.Children.Add(cancelButton);
        buttons.Children.Add(rightButtons);

        var panel = new StackPanel();
        var checks = new List<CheckBox>();
        foreach (var station in stations)
        {
            var check = new CheckBox
            {
                Content = station,
                IsChecked = true,
                FontSize = 15,
                Margin = new Thickness(4, 5, 4, 5),
                Tag = station
            };
            checks.Add(check);
            panel.Children.Add(check);
        }
        var scroll = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        root.Children.Add(scroll);

        allButton.Click += (_, _) => checks.ForEach(x => x.IsChecked = true);
        noneButton.Click += (_, _) => checks.ForEach(x => x.IsChecked = false);
        planButton.Click += (_, _) =>
        {
            if (!checks.Any(x => x.IsChecked == true))
            {
                WpfMessageBox.Show("Selecteer minstens één station.", "Meerdere stations plannen");
                return;
            }
            dialog.DialogResult = true;
        };

        if (dialog.ShowDialog() != true) return null;
        return checks.Where(x => x.IsChecked == true).Select(x => x.Tag?.ToString() ?? "").Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
    }
}

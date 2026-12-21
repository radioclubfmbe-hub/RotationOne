using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ObservableCollection<PlaylistCoverageRow196> _playlistCoverageRows196 = new();

    sealed class PlaylistCoverageRow196
    {
        public string Station { get; init; } = "";
        public DateTime? LatestHour { get; init; }
        public string LatestHourText { get; init; } = "Nog geen playlists";
        public string AheadText { get; init; } = "—";
        public string CheckText { get; init; } = "Niet gepland";
        public int EmptyHoursBeforeEnd { get; init; }
        public int PlannedHours { get; init; }
    }

    void InitializePlaylistCoverage196()
    {
        if (PlaylistCoverageGrid196 is not null)
            PlaylistCoverageGrid196.ItemsSource = _playlistCoverageRows196;
        RefreshPlaylistCoverage196();
    }

    void RefreshPlaylistCoverage196()
    {
        if (PlaylistCoverageGrid196 is null) return;

        var culture = CultureInfo.GetCultureInfo("nl-BE");
        var today = DateTime.Today;
        var names = _stations
            .Select(x => x.Name?.Trim() ?? "")
            .Where(x => !string.IsNullOrWhiteSpace(x) && !IsGlobalStationName(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var rows = names.Select(station =>
        {
            var populatedHours = new System.Collections.Generic.Dictionary<DateTime, HourBlock>();

            void AddHours(System.Collections.Generic.IEnumerable<HourBlock> hours)
            {
                foreach (var hour in hours.Where(h => StationNamesEqual(h.Station, station) && h.Items.Count > 0))
                    populatedHours[hour.HourStart] = hour;
            }

            if (_periodPlansByStation.TryGetValue(station, out var savedDays))
                foreach (var day in savedDays.Values) AddHours(day);

            // De actieve werkset kan recenter zijn dan de centrale station-cache (bv. vlak na Plan dag).
            // Neem die live toestand mee zodat het dashboard onmiddellijk klopt zonder eerst op Opslaan te klikken.
            if (StationNamesEqual(station, _activeStationContext))
            {
                foreach (var day in _periodPlans.Values) AddHours(day);
                AddHours(_hours);
            }

            if (populatedHours.Count == 0)
                return new PlaylistCoverageRow196
                {
                    Station = station,
                    LatestHour = null,
                    LatestHourText = "Nog geen playlists",
                    AheadText = "—",
                    CheckText = "⚠ Niet gepland",
                    EmptyHoursBeforeEnd = 0,
                    PlannedHours = 0
                };

            var latest = populatedHours.Keys.Max();
            var daysAhead = (latest.Date - today).Days;
            var latestText = latest.ToString("ddd dd/MM/yyyy • HH':00'", culture);

            var gapCount = 0;
            if (latest >= today)
            {
                for (var probe = today; probe <= latest; probe = probe.AddHours(1))
                    if (!populatedHours.ContainsKey(probe)) gapCount++;
            }

            string aheadText;
            string checkText;
            if (latest.Date < today)
            {
                var behind = Math.Max(1, (today - latest.Date).Days);
                aheadText = $"{behind} d achter";
                checkText = "⚠ Planning eindigt in het verleden";
            }
            else if (latest.Date == today)
            {
                aheadText = "Vandaag";
                checkText = gapCount > 0 ? $"⚠ {gapCount} leeg uur vóór eindpunt" : "✓ Vandaag volledig tot eindpunt";
            }
            else
            {
                aheadText = daysAhead == 1 ? "1 dag vooruit" : $"{daysAhead} dagen vooruit";
                checkText = gapCount > 0 ? $"⚠ {gapCount} lege uren vóór eindpunt" : "✓ Aaneengesloten vanaf vandaag";
            }

            return new PlaylistCoverageRow196
            {
                Station = station,
                LatestHour = latest,
                LatestHourText = latestText,
                AheadText = aheadText,
                CheckText = checkText,
                EmptyHoursBeforeEnd = gapCount,
                PlannedHours = populatedHours.Count
            };
        }).ToList();

        _playlistCoverageRows196.Clear();
        foreach (var row in rows) _playlistCoverageRows196.Add(row);

        var planned = rows.Where(x => x.LatestHour.HasValue).ToList();
        if (rows.Count == 0)
        {
            PlaylistCoverageSummaryText196.Text = "Nog geen concrete stations aangemaakt.";
        }
        else if (planned.Count == 0)
        {
            PlaylistCoverageSummaryText196.Text = $"{rows.Count} zender(s) • nog geen playlists gemaakt.";
        }
        else
        {
            var least = planned.OrderBy(x => x.LatestHour).First();
            PlaylistCoverageSummaryText196.Text = $"{planned.Count}/{rows.Count} zender(s) met playlists • minst ver: {least.Station} t/m {least.LatestHourText}";
        }
    }

    void RefreshPlaylistCoverage196_Click(object sender, RoutedEventArgs e)
    {
        RefreshPlaylistCoverage196();
        StatusText.Text = "Playlistdekking voor alle zenders vernieuwd.";
    }

    void OpenPlaylistCoverageStation196_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistCoverageGrid196?.SelectedItem is not PlaylistCoverageRow196 row) return;

        var match = StationBox.Items.Cast<object>()
            .FirstOrDefault(x => StationNamesEqual(x?.ToString(), row.Station));
        if (match is not null) StationBox.SelectedItem = match;
        if (row.LatestHour.HasValue) PlanningDatePicker.SelectedDate = row.LatestHour.Value.Date;
        MainTabs.SelectedItem = PlaylistsTab;
        SyncMainNavigation184();
        StatusText.Text = row.LatestHour.HasValue
            ? $"{row.Station} geopend op laatste gemaakte playlistdag {row.LatestHour.Value:dd/MM/yyyy}."
            : $"{row.Station} geopend • nog geen gemaakte playlists gevonden.";
    }

    void PlaylistCoverageGrid196_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => OpenPlaylistCoverageStation196_Click(sender, new RoutedEventArgs());
}

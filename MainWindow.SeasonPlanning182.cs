using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ObservableCollection<SeasonPlanningProfile> _seasonProfiles = new();
    bool _loadingSeasonEditor182;

    static readonly string[] SeasonSourceTypes182 =
    {
        "Map", "Categorie", "Genre", "Mood", "Era", "Taal", "Alle muziek"
    };

    static readonly string[] SeasonEffectModes182 =
    {
        "Boost in seizoen", "Minder in seizoen", "Alleen in seizoen", "Blokkeren in seizoen"
    };

    void InitializeSeasonPlanning182()
    {
        SeasonProfilesList.ItemsSource = _seasonProfiles;
        SeasonSourceTypeBox.ItemsSource = SeasonSourceTypes182;
        SeasonEffectModeBox.ItemsSource = SeasonEffectModes182;
        SeasonPreviewDatePicker.SelectedDate = PlanningDate;
        RefreshSeasonStationChoices182();
        ClearSeasonEditor182();
        RefreshSeasonPreview182();
    }

    void RefreshSeasonStationChoices182()
    {
        if (SeasonStationBox is null || SeasonPreviewStationBox is null) return;
        var currentEdit = SeasonStationBox.SelectedItem?.ToString() ?? SeasonStationBox.Text;
        var currentPreview = SeasonPreviewStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var names = new[] { "Alle zenders" }
            .Concat(_stations.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) ? "" : x)
            .ToList();
        SeasonStationBox.ItemsSource = names;
        SeasonPreviewStationBox.ItemsSource = names;
        SeasonStationBox.SelectedItem = names.FirstOrDefault(x => x.Equals(currentEdit, StringComparison.OrdinalIgnoreCase)) ?? "Alle zenders";
        SeasonPreviewStationBox.SelectedItem = names.FirstOrDefault(x => x.Equals(currentPreview, StringComparison.OrdinalIgnoreCase)) ?? "Alle zenders";
    }

    void AddSeasonProfile_Click(object sender, RoutedEventArgs e)
    {
        var today = PlanningDate;
        var season = new SeasonPlanningProfile
        {
            Name = "Nieuw seizoen",
            Station = CurrentStation.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) ? "Alle zenders" : CurrentStation,
            Enabled = true,
            RepeatsYearly = true,
            StartDate = new DateTime(today.Year, 5, 15),
            EndDate = new DateTime(today.Year, 9, 15),
            SourceType = "Map",
            EffectMode = "Boost in seizoen",
            StrengthPercent = 50
        };
        _seasonProfiles.Add(season);
        SeasonProfilesList.SelectedItem = season;
        SeasonProfilesList.ScrollIntoView(season);
        RefreshSeasonPreview182();
        StatusText.Text = "Nieuw seizoensprofiel toegevoegd. Kies de muziekbron, periode en het effect op de planning.";
    }

    void DuplicateSeasonProfile_Click(object sender, RoutedEventArgs e)
    {
        if (SeasonProfilesList.SelectedItem is not SeasonPlanningProfile source) return;
        SaveSeasonEditor182(source, false);
        var copy = new SeasonPlanningProfile
        {
            Id = Guid.NewGuid(),
            Name = source.Name + " kopie",
            Station = source.Station,
            Enabled = source.Enabled,
            RepeatsYearly = source.RepeatsYearly,
            StartDate = source.StartDate,
            EndDate = source.EndDate,
            FadeInDays = source.FadeInDays,
            FadeOutDays = source.FadeOutDays,
            SourceType = source.SourceType,
            SourceValue = source.SourceValue,
            EffectMode = source.EffectMode,
            StrengthPercent = source.StrengthPercent,
            MaximumPerHour = source.MaximumPerHour,
            MinimumSeparationMinutes = source.MinimumSeparationMinutes
        };
        _seasonProfiles.Add(copy);
        SeasonProfilesList.SelectedItem = copy;
        SeasonProfilesList.ScrollIntoView(copy);
        RefreshSeasonPreview182();
    }

    void DeleteSeasonProfile_Click(object sender, RoutedEventArgs e)
    {
        if (SeasonProfilesList.SelectedItem is not SeasonPlanningProfile profile) return;
        if (System.Windows.MessageBox.Show($"Seizoensprofiel '{profile.Name}' verwijderen?", "Seizoensplanning", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _seasonProfiles.Remove(profile);
        ClearSeasonEditor182();
        RefreshSeasonPreview182();
        StatusText.Text = "Seizoensprofiel verwijderd.";
    }

    void SeasonProfilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSeasonEditor182) return;
        if (SeasonProfilesList.SelectedItem is not SeasonPlanningProfile profile)
        {
            ClearSeasonEditor182();
            return;
        }
        LoadSeasonEditor182(profile);
    }

    void LoadSeasonEditor182(SeasonPlanningProfile profile)
    {
        _loadingSeasonEditor182 = true;
        try
        {
            SeasonNameEdit.Text = profile.Name;
            SeasonStationBox.SelectedItem = SeasonStationBox.Items.Cast<object>().FirstOrDefault(x => string.Equals(x?.ToString(), profile.Station, StringComparison.OrdinalIgnoreCase)) ?? "Alle zenders";
            SeasonEnabledCheck.IsChecked = profile.Enabled;
            SeasonAnnualCheck.IsChecked = profile.RepeatsYearly;
            SeasonStartPicker.SelectedDate = profile.StartDate;
            SeasonEndPicker.SelectedDate = profile.EndDate;
            SeasonFadeInEdit.Text = profile.FadeInDays.ToString();
            SeasonFadeOutEdit.Text = profile.FadeOutDays.ToString();
            SeasonSourceTypeBox.SelectedItem = SeasonSourceTypes182.FirstOrDefault(x => x.Equals(profile.SourceType, StringComparison.OrdinalIgnoreCase)) ?? "Map";
            SeasonSourceValueEdit.Text = profile.SourceValue;
            SeasonEffectModeBox.SelectedItem = SeasonEffectModes182.FirstOrDefault(x => x.Equals(profile.EffectMode, StringComparison.OrdinalIgnoreCase)) ?? "Boost in seizoen";
            SeasonStrengthEdit.Text = profile.StrengthPercent.ToString();
            SeasonMaxPerHourEdit.Text = profile.MaximumPerHour.ToString();
            SeasonMinSeparationEdit.Text = profile.MinimumSeparationMinutes.ToString();
            RefreshSeasonSelectedSummary182(profile);
        }
        finally { _loadingSeasonEditor182 = false; }
    }

    void ClearSeasonEditor182()
    {
        if (SeasonNameEdit is null) return;
        _loadingSeasonEditor182 = true;
        try
        {
            SeasonNameEdit.Text = "";
            SeasonStationBox.SelectedItem = "Alle zenders";
            SeasonEnabledCheck.IsChecked = true;
            SeasonAnnualCheck.IsChecked = true;
            SeasonStartPicker.SelectedDate = PlanningDate;
            SeasonEndPicker.SelectedDate = PlanningDate.AddMonths(3);
            SeasonFadeInEdit.Text = "0";
            SeasonFadeOutEdit.Text = "0";
            SeasonSourceTypeBox.SelectedItem = "Map";
            SeasonSourceValueEdit.Text = "";
            SeasonEffectModeBox.SelectedItem = "Boost in seizoen";
            SeasonStrengthEdit.Text = "50";
            SeasonMaxPerHourEdit.Text = "0";
            SeasonMinSeparationEdit.Text = "0";
            SeasonSelectedSummaryText.Text = "Kies links een seizoen of maak een nieuw profiel.";
        }
        finally { _loadingSeasonEditor182 = false; }
    }

    void SaveSeasonProfile_Click(object sender, RoutedEventArgs e)
    {
        if (SeasonProfilesList.SelectedItem is not SeasonPlanningProfile profile)
        {
            AddSeasonProfile_Click(sender, e);
            profile = SeasonProfilesList.SelectedItem as SeasonPlanningProfile ?? throw new InvalidOperationException("Seizoensprofiel kon niet worden aangemaakt.");
        }
        if (!SaveSeasonEditor182(profile, true)) return;
        SeasonProfilesList.Items.Refresh();
        RefreshSeasonPreview182();
        StatusText.Text = $"Seizoensprofiel '{profile.Name}' opgeslagen en actief in de planner.";
    }

    void CommitSeasonEditorForProjectSave182()
    {
        if (SeasonProfilesList?.SelectedItem is SeasonPlanningProfile profile)
            SaveSeasonEditor182(profile, false);
    }

    bool SaveSeasonEditor182(SeasonPlanningProfile profile, bool showErrors)
    {
        if (_loadingSeasonEditor182) return true;
        var name = SeasonNameEdit?.Text?.Trim() ?? "";
        var sourceType = SeasonSourceTypeBox?.SelectedItem?.ToString() ?? "Map";
        var sourceValue = SeasonSourceValueEdit?.Text?.Trim() ?? "";
        var start = SeasonStartPicker?.SelectedDate?.Date;
        var end = SeasonEndPicker?.SelectedDate?.Date;
        if (string.IsNullOrWhiteSpace(name) || !start.HasValue || !end.HasValue)
        {
            if (showErrors) System.Windows.MessageBox.Show("Vul een naam, startdatum en einddatum in.", "Seizoensplanning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (!sourceType.Equals("Alle muziek", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(sourceValue))
        {
            if (showErrors) System.Windows.MessageBox.Show("Kies of vul een muziekbron in, bijvoorbeeld een map, categorie of genre.", "Seizoensplanning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (SeasonAnnualCheck?.IsChecked != true && end.Value < start.Value)
        {
            if (showErrors) System.Windows.MessageBox.Show("Bij een eenmalig seizoen moet de einddatum na de startdatum liggen. Voor een periode over Nieuwjaar kun je 'Jaarlijks herhalen' gebruiken.", "Seizoensplanning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        int Parse(string? text, int fallback, int min, int max)
            => int.TryParse(text?.Trim(), out var value) ? Math.Clamp(value, min, max) : fallback;

        profile.Name = name;
        profile.Station = SeasonStationBox?.SelectedItem?.ToString() ?? "Alle zenders";
        profile.Enabled = SeasonEnabledCheck?.IsChecked == true;
        profile.RepeatsYearly = SeasonAnnualCheck?.IsChecked == true;
        profile.StartDate = start.Value;
        profile.EndDate = end.Value;
        profile.FadeInDays = Parse(SeasonFadeInEdit?.Text, profile.FadeInDays, 0, 120);
        profile.FadeOutDays = Parse(SeasonFadeOutEdit?.Text, profile.FadeOutDays, 0, 120);
        profile.SourceType = sourceType;
        profile.SourceValue = sourceType.Equals("Alle muziek", StringComparison.OrdinalIgnoreCase) ? "" : sourceValue;
        profile.EffectMode = SeasonEffectModeBox?.SelectedItem?.ToString() ?? "Boost in seizoen";
        profile.StrengthPercent = Parse(SeasonStrengthEdit?.Text, profile.StrengthPercent, 0, 300);
        profile.MaximumPerHour = Parse(SeasonMaxPerHourEdit?.Text, profile.MaximumPerHour, 0, 60);
        profile.MinimumSeparationMinutes = Parse(SeasonMinSeparationEdit?.Text, profile.MinimumSeparationMinutes, 0, 1440);
        RefreshSeasonSelectedSummary182(profile);
        return true;
    }

    void UseSelectedDatabaseFolderForSeason_Click(object sender, RoutedEventArgs e)
    {
        var tag = (FolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(tag) || tag == "*" || tag.StartsWith("@", StringComparison.OrdinalIgnoreCase) || tag.StartsWith("__", StringComparison.OrdinalIgnoreCase))
        {
            System.Windows.MessageBox.Show("Selecteer eerst in DATABASE een echte muziekmap. Voor virtuele metadatafilters kies je hier rechtstreeks Genre, Mood, Era, Taal of Categorie.", "Seizoensplanning", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SeasonSourceTypeBox.SelectedItem = "Map";
        SeasonSourceValueEdit.Text = tag;
        StatusText.Text = $"Seizoensbron ingesteld op map: {tag}";
    }

    void PreviewSeasonPlanning_Click(object sender, RoutedEventArgs e) => RefreshSeasonPreview182();

    void SeasonPreviewDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingSeasonEditor182) RefreshSeasonPreview182();
    }

    void SeasonPreviewStationBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingSeasonEditor182) RefreshSeasonPreview182();
    }

    void RefreshSeasonSelectedSummary182(SeasonPlanningProfile profile)
    {
        if (SeasonSelectedSummaryText is null) return;
        var matched = _songs.Count(song => IsMusicItemType(song.ItemType) && SeasonSourceMatches182(profile, song));
        var window = SeasonWindow182(profile, SeasonPreviewDatePicker?.SelectedDate ?? PlanningDate);
        var status = profile.Enabled && window.Inside ? $"ACTIEF • intensiteit {window.Intensity * 100:0}%" : profile.Enabled ? "Buiten periode" : "Uitgeschakeld";
        SeasonSelectedSummaryText.Text = $"{status}\n{profile.PeriodText}\n{profile.SourceText} • {matched} muziektrack(s)\n{DescribeSeasonEffect182(profile)}";
    }

    void RefreshSeasonPreview182()
    {
        if (SeasonPreviewText is null) return;
        var date = SeasonPreviewDatePicker?.SelectedDate?.Date ?? PlanningDate;
        var station = SeasonPreviewStationBox?.SelectedItem?.ToString() ?? CurrentStation;
        var active = _seasonProfiles
            .Where(x => x.Enabled && SeasonStationMatches182(x, station))
            .Select(x => (Profile: x, Window: SeasonWindow182(x, date)))
            .Where(x => x.Window.Inside)
            .OrderByDescending(x => x.Window.Intensity)
            .ThenBy(x => x.Profile.Name)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine($"{station} • {date:dddd d MMMM yyyy}");
        if (active.Count == 0)
        {
            sb.AppendLine("Geen seizoensprofielen actief. De gewone rotatie- en regelinstellingen gelden.");
        }
        else
        {
            sb.AppendLine($"{active.Count} actief(e) profiel(en):");
            foreach (var row in active)
            {
                var matched = _songs.Count(song => IsMusicItemType(song.ItemType) && SeasonSourceMatches182(row.Profile, song));
                sb.Append("✓ ").Append(row.Profile.Name)
                  .Append(" • ").Append((row.Window.Intensity * 100).ToString("0")).Append("%")
                  .Append(" • ").Append(DescribeSeasonEffect182(row.Profile))
                  .Append(" • ").Append(matched).AppendLine(" tracks");
            }
        }
        SeasonPreviewText.Text = sb.ToString().TrimEnd();
        if (SeasonProfilesList?.SelectedItem is SeasonPlanningProfile selected) RefreshSeasonSelectedSummary182(selected);
    }

    static string DescribeSeasonEffect182(SeasonPlanningProfile profile)
    {
        var extra = new List<string>();
        if (profile.EffectMode.Equals("Boost in seizoen", StringComparison.OrdinalIgnoreCase)) extra.Add($"+{profile.StrengthPercent}% voorkeur");
        else if (profile.EffectMode.Equals("Minder in seizoen", StringComparison.OrdinalIgnoreCase)) extra.Add($"-{profile.StrengthPercent}% voorkeur");
        else extra.Add(profile.EffectMode);
        if (profile.MaximumPerHour > 0) extra.Add($"max {profile.MaximumPerHour}/uur");
        if (profile.MinimumSeparationMinutes > 0) extra.Add($"min {profile.MinimumSeparationMinutes} min afstand");
        return string.Join(" • ", extra);
    }

    bool SeasonStationMatches182(SeasonPlanningProfile profile, string station)
        => profile.Station.Equals("Alle", StringComparison.OrdinalIgnoreCase)
           || profile.Station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)
           || station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)
           || profile.Station.Equals(station, StringComparison.OrdinalIgnoreCase);

    bool SeasonSourceMatches182(SeasonPlanningProfile profile, Song song)
    {
        var value = (profile.SourceValue ?? "").Trim();
        var type = (profile.SourceType ?? "Map").Trim();
        if (type.Equals("Alle muziek", StringComparison.OrdinalIgnoreCase)) return IsMusicItemType(song.ItemType);
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (type.Equals("Map", StringComparison.OrdinalIgnoreCase))
            return song.Category.Equals(value, StringComparison.OrdinalIgnoreCase)
                   || song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                       .Any(x => x.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (type.Equals("Categorie", StringComparison.OrdinalIgnoreCase)) return song.Category.Equals(value, StringComparison.OrdinalIgnoreCase);
        if (type.Equals("Genre", StringComparison.OrdinalIgnoreCase)) return SeasonTextMatches182(song.CombinedGenres, value);
        if (type.Equals("Mood", StringComparison.OrdinalIgnoreCase)) return SeasonTextMatches182(song.Mood, value);
        if (type.Equals("Era", StringComparison.OrdinalIgnoreCase)) return SeasonTextMatches182(song.EffectiveEra, value);
        if (type.Equals("Taal", StringComparison.OrdinalIgnoreCase)) return SeasonTextMatches182(song.Language, value);
        return false;
    }

    static bool SeasonTextMatches182(string? source, string wanted)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(wanted)) return false;
        if (source.Equals(wanted, StringComparison.OrdinalIgnoreCase)) return true;
        var tokens = source.Split(new[] { ',', ';', '|', '/', '\\' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return tokens.Any(x => x.Equals(wanted, StringComparison.OrdinalIgnoreCase))
               || source.Contains(wanted, StringComparison.OrdinalIgnoreCase);
    }

    readonly record struct SeasonWindowState182(bool Inside, double Intensity, DateTime Start, DateTime End);

    static SeasonWindowState182 SeasonWindow182(SeasonPlanningProfile profile, DateTime when)
    {
        var date = when.Date;
        DateTime start;
        DateTime end;
        if (!profile.RepeatsYearly)
        {
            start = profile.StartDate.Date;
            end = profile.EndDate.Date;
        }
        else
        {
            static DateTime AtYear(DateTime template, int year)
            {
                var day = Math.Min(template.Day, DateTime.DaysInMonth(year, template.Month));
                return new DateTime(year, template.Month, day);
            }
            var startThis = AtYear(profile.StartDate, date.Year);
            var endThis = AtYear(profile.EndDate, date.Year);
            var crossesYear = (profile.EndDate.Month, profile.EndDate.Day).CompareTo((profile.StartDate.Month, profile.StartDate.Day)) < 0;
            if (!crossesYear)
            {
                start = startThis;
                end = endThis;
            }
            else if (date >= startThis)
            {
                start = startThis;
                end = AtYear(profile.EndDate, date.Year + 1);
            }
            else
            {
                start = AtYear(profile.StartDate, date.Year - 1);
                end = endThis;
            }
        }

        if (end < start || date < start || date > end) return new SeasonWindowState182(false, 0, start, end);
        var intensity = 1.0;
        if (profile.FadeInDays > 0)
            intensity = Math.Min(intensity, Math.Clamp(((date - start).TotalDays + 1) / profile.FadeInDays, 0, 1));
        if (profile.FadeOutDays > 0)
            intensity = Math.Min(intensity, Math.Clamp(((end - date).TotalDays + 1) / profile.FadeOutDays, 0, 1));
        return new SeasonWindowState182(true, intensity, start, end);
    }

    IEnumerable<SeasonPlanningProfile> MatchingSeasonProfiles182(Song song, string stationName)
        => _seasonProfiles.Where(p => p.Enabled && SeasonStationMatches182(p, stationName) && SeasonSourceMatches182(p, song));

    bool PassesSeasonalPlanning182(Song song, DateTime when, string stationName, IReadOnlyList<PlaylistItem> previous)
    {
        if (!IsMusicItemType(song.ItemType) || _seasonProfiles.Count == 0) return true;
        var matched = MatchingSeasonProfiles182(song, stationName).ToList();
        if (matched.Count == 0) return true;

        var onlyProfiles = matched.Where(p => p.EffectMode.Equals("Alleen in seizoen", StringComparison.OrdinalIgnoreCase)).ToList();
        if (onlyProfiles.Count > 0 && !onlyProfiles.Any(p => SeasonWindow182(p, when).Inside)) return false;

        foreach (var profile in matched)
        {
            var window = SeasonWindow182(profile, when);
            if (!window.Inside) continue;
            if (profile.EffectMode.Equals("Blokkeren in seizoen", StringComparison.OrdinalIgnoreCase)) return false;

            if (profile.MaximumPerHour > 0)
            {
                var hourStart = when.Date.AddHours(when.Hour);
                var count = previous.Count(item => item.Start >= hourStart && item.Start < hourStart.AddHours(1)
                    && item.SongId.HasValue
                    && CachedSong(item.SongId) is Song prior
                    && SeasonSourceMatches182(profile, prior));
                if (count >= profile.MaximumPerHour) return false;
            }

            if (profile.MinimumSeparationMinutes > 0)
            {
                var tooRecent = previous.Any(item => item.Start < when
                    && (when - item.Start).TotalMinutes < profile.MinimumSeparationMinutes
                    && item.SongId.HasValue
                    && CachedSong(item.SongId) is Song prior
                    && SeasonSourceMatches182(profile, prior));
                if (tooRecent) return false;
            }
        }
        return true;
    }


    List<string> ExplainSeasonalBlocks182(Song song, DateTime when, string stationName, IReadOnlyList<PlaylistItem> previous)
    {
        var reasons = new List<string>();
        if (!IsMusicItemType(song.ItemType) || _seasonProfiles.Count == 0) return reasons;
        var matched = MatchingSeasonProfiles182(song, stationName).ToList();
        if (matched.Count == 0) return reasons;

        var onlyProfiles = matched.Where(p => p.EffectMode.Equals("Alleen in seizoen", StringComparison.OrdinalIgnoreCase)).ToList();
        if (onlyProfiles.Count > 0 && !onlyProfiles.Any(p => SeasonWindow182(p, when).Inside))
            reasons.Add("Seizoensplanning: deze muziek is ingesteld op 'Alleen in seizoen', maar geen bijbehorend seizoen is nu actief.");

        foreach (var profile in matched)
        {
            var window = SeasonWindow182(profile, when);
            if (!window.Inside) continue;
            if (profile.EffectMode.Equals("Blokkeren in seizoen", StringComparison.OrdinalIgnoreCase))
                reasons.Add($"Seizoensplanning '{profile.Name}': muziekbron is tijdens deze periode geblokkeerd.");

            if (profile.MaximumPerHour > 0)
            {
                var hourStart = when.Date.AddHours(when.Hour);
                var count = previous.Count(item => item.Start >= hourStart && item.Start < hourStart.AddHours(1)
                    && item.SongId.HasValue
                    && CachedSong(item.SongId) is Song prior
                    && SeasonSourceMatches182(profile, prior));
                if (count >= profile.MaximumPerHour)
                    reasons.Add($"Seizoensplanning '{profile.Name}': maximum {profile.MaximumPerHour} per uur is al bereikt ({count}).");
            }

            if (profile.MinimumSeparationMinutes > 0)
            {
                var priorItem = previous.Where(item => item.Start < when
                        && item.SongId.HasValue
                        && CachedSong(item.SongId) is Song prior
                        && SeasonSourceMatches182(profile, prior))
                    .OrderByDescending(item => item.Start)
                    .FirstOrDefault();
                if (priorItem is not null && (when - priorItem.Start).TotalMinutes < profile.MinimumSeparationMinutes)
                    reasons.Add($"Seizoensplanning '{profile.Name}': minimumafstand {profile.MinimumSeparationMinutes} min, werkelijk {(when - priorItem.Start).TotalMinutes:0} min.");
            }
        }
        return reasons.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    double SeasonalScoreAdjustment182(Song song, DateTime when, string stationName)
    {
        if (!IsMusicItemType(song.ItemType) || _seasonProfiles.Count == 0) return 0;
        double adjustment = 0;
        foreach (var profile in MatchingSeasonProfiles182(song, stationName))
        {
            var window = SeasonWindow182(profile, when);
            if (!window.Inside) continue;
            var strength = Math.Clamp(profile.StrengthPercent, 0, 300);
            if (profile.EffectMode.Equals("Boost in seizoen", StringComparison.OrdinalIgnoreCase))
                adjustment += strength * 1.25 * window.Intensity;
            else if (profile.EffectMode.Equals("Minder in seizoen", StringComparison.OrdinalIgnoreCase))
                adjustment -= strength * 1.25 * window.Intensity;
        }
        return adjustment;
    }
}

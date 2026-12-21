using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ObservableCollection<ExposureRow186> _exposureRows186 = new();
    bool _exposureInitialized186;

    sealed class ExposureAccumulator186
    {
        public required Song Song { get; init; }
        public int SuitablePositions;
        public int CandidateCount;
        public int RejectedCount;
        public int ValidLostCount;
        public int ScoreLossCount;
        public int CapacityLossCount;
        public int PlannedCount;
        public readonly Dictionary<string, int> Reasons = new(StringComparer.OrdinalIgnoreCase);
    }

    sealed record SlotContext186(HourBlock Hour, PlaylistItem Item, MusicBlockPosition? Position, string SourceName);
    sealed record ExposureSourceChoice186(string Value, string Display)
    {
        public override string ToString() => Display;
    }

    public sealed class ExposureRow186
    {
        public long SongId { get; init; }
        public string Artist { get; init; } = "";
        public string Title { get; init; } = "";
        public string Category { get; init; } = "";
        public string LastPlayed { get; init; } = "nooit";
        public int SuitablePositions { get; init; }
        public int CandidateCount { get; init; }
        public int RejectedCount { get; init; }
        public int PlannedCount { get; init; }
        public int ValidLostCount { get; init; }
        public string Classification { get; init; } = "";
        public string TopReason { get; init; } = "";
        public string ReasonsDetail { get; init; } = "";
        public DateTime? LastPlayedAt { get; init; }
    }

    void ExposureAuditTab_Loaded(object sender, RoutedEventArgs e)
    {
        if (_exposureInitialized186) return;
        _exposureInitialized186 = true;
        ExposureFromPicker.SelectedDate = PlanningDate.Date.AddDays(-7);
        ExposureToPicker.SelectedDate = PlanningDate.Date;
        PopulateExposureSelectors186();
        ExposureSortBox.SelectedIndex = 0;
        ExposureGrid.ItemsSource = _exposureRows186;
    }

    void ExposureStationBox_DropDownOpened(object sender, EventArgs e) => PopulateExposureSelectors186();
    void ExposureSourceBox_DropDownOpened(object sender, EventArgs e) => PopulateExposureSelectors186();

    string ExposureSourceValue186() => ExposureSourceBox.SelectedItem is ExposureSourceChoice186 choice
        ? choice.Value
        : ExposureSourceBox.SelectedItem?.ToString() ?? "Alle muziek";

    void PopulateExposureSelectors186()
    {
        if (ExposureStationBox is null || ExposureSourceBox is null) return;
        var oldStation = ExposureStationBox.SelectedItem?.ToString();
        var stations = new[] { "Alle zenders" }.Concat(_stations.Select(x => x.Name)).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        ExposureStationBox.ItemsSource = stations;
        var desired = stations.FirstOrDefault(x => x.Equals(oldStation, StringComparison.OrdinalIgnoreCase))
            ?? stations.FirstOrDefault(x => x.Equals(CurrentStation, StringComparison.OrdinalIgnoreCase))
            ?? stations.First();
        ExposureStationBox.SelectedItem = desired;

        var oldSource = ExposureSourceValue186();
        var choices = new List<ExposureSourceChoice186> { new("Alle muziek", "Alle muziek") };
        choices.AddRange(_folders
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .Select(x => new ExposureSourceChoice186(string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath,
                string.IsNullOrWhiteSpace(x.FullPath) ? x.Name : x.FullPath)));
        choices.AddRange(_songs.Select(x => x.Category).Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => new ExposureSourceChoice186(x, x)));
        choices.AddRange(_templateReferenceChoices
            .Where(x => x.Type.Equals("Random uit map", StringComparison.OrdinalIgnoreCase) && IsVirtualDatabaseReference169(x.Value))
            .Select(x => new ExposureSourceChoice186(x.Value, x.Display)));
        choices = choices.GroupBy(x => x.Value, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .OrderBy(x => x.Value.Equals("Alle muziek", StringComparison.OrdinalIgnoreCase) ? "" : x.Display, StringComparer.OrdinalIgnoreCase).ToList();
        ExposureSourceBox.ItemsSource = choices;
        ExposureSourceBox.SelectedItem = choices.FirstOrDefault(x => x.Value.Equals(oldSource, StringComparison.OrdinalIgnoreCase)) ?? choices[0];
    }

    IEnumerable<HourBlock> ExposureHours186(string station, DateTime start, DateTime end)
    {
        var rows = new List<HourBlock>();
        foreach (var stationPlans in _periodPlansByStation)
        {
            if (!station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) && !stationPlans.Key.Equals(station, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var day in stationPlans.Value)
                if (day.Key.Date >= start.Date && day.Key.Date <= end.Date) rows.AddRange(day.Value);
        }
        foreach (var day in _periodPlans)
            if (day.Key.Date >= start.Date && day.Key.Date <= end.Date)
                rows.AddRange(day.Value.Where(h => station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) || h.Station.Equals(station, StringComparison.OrdinalIgnoreCase)));
        rows.AddRange(_hours.Where(h => h.HourStart.Date >= start.Date && h.HourStart.Date <= end.Date
            && (station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) || h.Station.Equals(station, StringComparison.OrdinalIgnoreCase))));
        return rows.GroupBy(h => $"{h.Station}|{h.HourStart:O}", StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(h => h.HourStart);
    }

    bool SongMatchesExposureSource186(Song song, string source)
    {
        if (string.IsNullOrWhiteSpace(source) || source.Equals("Alle muziek", StringComparison.OrdinalIgnoreCase)) return IsMusicItemType(song.ItemType);
        if (IsVirtualDatabaseReference169(source))
            return ResolveVirtualPlanningSource169(source)?.Any(x => x.Id == song.Id) == true;
        if (song.Category.Equals(source, StringComparison.OrdinalIgnoreCase)) return true;
        if (song.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(x => x.Equals(source, StringComparison.OrdinalIgnoreCase))) return true;
        var folder = _folders.FirstOrDefault(x => x.FullPath.Equals(source, StringComparison.OrdinalIgnoreCase) || x.Name.Equals(source, StringComparison.OrdinalIgnoreCase));
        return folder is not null && SongIsInFolder(song, folder.Id);
    }

    SlotContext186? BuildSlotContext186(HourBlock hour, PlaylistItem item)
    {
        if (!item.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase) || !item.SongId.HasValue) return null;
        if (item.Source.StartsWith("Tune of the Week", StringComparison.OrdinalIgnoreCase) || item.IsListItem) return null;
        MusicBlockPosition? position = null;
        if (!string.IsNullOrWhiteSpace(item.PlanningBlockName))
        {
            var block = _musicBlocks.FirstOrDefault(x => x.Name.Equals(item.PlanningBlockName, StringComparison.OrdinalIgnoreCase));
            position = block?.Positions.FirstOrDefault(x => x.BlockNumber == item.PlanningBlockNumber && x.Order == item.PlanningPositionOrder);
        }
        var sourceName = position?.IncludeFolders;
        if (string.IsNullOrWhiteSpace(sourceName)) sourceName = item.PlanningIncludeFolders;
        if (string.IsNullOrWhiteSpace(sourceName)) sourceName = item.Category;
        return new SlotContext186(hour, item, position, sourceName ?? "");
    }

    IReadOnlyList<Song> BaseSongsForSlot186(SlotContext186 slot)
    {
        var source = slot.SourceName.Trim();
        if (slot.Position?.FolderId is long folderId && _databaseFolderIdIndex.TryGetValue(folderId, out var byId)) return byId;
        if (!string.IsNullOrWhiteSpace(source) && _databaseFolderIndex.TryGetValue(source, out var indexed)) return indexed;
        var parsedId = ParseFolderId(source);
        if (parsedId.HasValue && _databaseFolderIdIndex.TryGetValue(parsedId.Value, out var parsed)) return parsed;
        if (string.IsNullOrWhiteSpace(source)) return _songs.Where(x => IsMusicItemType(x.ItemType)).ToList();
        return _songs.Where(s => s.Category.Equals(source, StringComparison.OrdinalIgnoreCase)
            || s.AllFolders.Split(" | ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(x => x.Equals(source, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    static string BaseProblem186(Song song, MusicBlockPosition? position)
    {
        if (!song.Active) return "metadata/probleem: song inactief";
        if (!song.AutoPlanningEnabled) return "metadata/probleem: automatische planning uit";
        if (song.Duration <= TimeSpan.Zero) return "metadata/probleem: duur ontbreekt";
        if (position is not null)
        {
            if (song.Energy < position.MinEnergy || song.Energy > position.MaxEnergy) return $"positie-eis: energie {song.Energy} buiten {position.MinEnergy}-{position.MaxEnergy}";
            if (position.MaxDurationSeconds > 0 && song.Duration.TotalSeconds > position.MaxDurationSeconds) return $"positie-eis: duur {song.DurationText} te lang";
        }
        return "";
    }

    static string CompactReason186(string reason)
    {
        var r = reason ?? "";
        if (r.Contains("Artiest", StringComparison.OrdinalIgnoreCase)) return "artiestafstand";
        if (r.Contains("categorie", StringComparison.OrdinalIgnoreCase)) return "categorieafstand/quotum";
        if (r.Contains("energie", StringComparison.OrdinalIgnoreCase)) return "energy mismatch";
        if (r.Contains("genre", StringComparison.OrdinalIgnoreCase)) return "genre-regel";
        if (r.Contains("taal", StringComparison.OrdinalIgnoreCase)) return "taal-regel";
        if (r.Contains("songduur", StringComparison.OrdinalIgnoreCase) || r.Contains("duur", StringComparison.OrdinalIgnoreCase)) return "duurregel";
        if (r.Contains("dagdeel", StringComparison.OrdinalIgnoreCase) || r.Contains("uur", StringComparison.OrdinalIgnoreCase)) return "tijd/dagdeel-regel";
        if (r.Contains("seizoen", StringComparison.OrdinalIgnoreCase)) return "seizoen niet actief";
        if (r.Contains("songrust", StringComparison.OrdinalIgnoreCase) || r.Contains("Titel", StringComparison.OrdinalIgnoreCase) || r.Contains("track", StringComparison.OrdinalIgnoreCase)) return "song-/titelafstand";
        var cut = r.IndexOfAny(new[] { ':', '[', '•' });
        var compact = cut > 0 ? r[..cut] : r;
        return compact.Length > 58 ? compact[..58] + "…" : compact;
    }

    static void AddReason186(ExposureAccumulator186 acc, string reason)
    {
        var key = CompactReason186(reason);
        if (string.IsNullOrWhiteSpace(key)) key = "andere regel";
        acc.Reasons[key] = acc.Reasons.TryGetValue(key, out var count) ? count + 1 : 1;
    }

    void AnalyzeExposure_Click(object sender, RoutedEventArgs e)
    {
        PopulateExposureSelectors186();
        var station = ExposureStationBox.SelectedItem?.ToString() ?? CurrentStation;
        var source = ExposureSourceValue186();
        var start = (ExposureFromPicker.SelectedDate ?? PlanningDate.Date.AddDays(-7)).Date;
        var end = (ExposureToPicker.SelectedDate ?? PlanningDate.Date).Date;
        if (end < start) (start, end) = (end, start);

        var sourcePool = IsVirtualDatabaseReference169(source)
            ? (ResolveVirtualPlanningSource169(source) ?? Array.Empty<Song>())
            : _songs.Where(s => SongMatchesExposureSource186(s, source));
        var sourceSongs = sourcePool.Where(s => IsMusicItemType(s.ItemType)).DistinctBy(s => s.Id).ToList();
        var acc = sourceSongs.ToDictionary(s => s.Id, s => new ExposureAccumulator186 { Song = s });
        var hours = ExposureHours186(station, start, end).ToList();
        var slots = hours.SelectMany(h => h.Items.Select(i => BuildSlotContext186(h, i)).Where(x => x is not null).Select(x => x!)).OrderBy(x => x.Item.Start).ToList();

        foreach (var hour in hours)
        {
            foreach (var actual in hour.Items.Where(x => x.Type.Equals("Muziek", StringComparison.OrdinalIgnoreCase) && x.SongId.HasValue))
                if (acc.TryGetValue(actual.SongId!.Value, out var actualAcc)) actualAcc.PlannedCount++;
        }

        foreach (var slot in slots)
        {
            var actualSong = slot.Item.SongId.HasValue ? CachedSong(slot.Item.SongId) : null;
            var actualScore = actualSong is null ? double.MinValue : ScoreSong(actualSong, slot.Item.Start, slot.Hour.Station, slot.Hour, planningPosition: slot.Position, planningContext: slot.Item.PlanningContext);
            foreach (var song in BaseSongsForSlot186(slot))
            {
                if (!acc.TryGetValue(song.Id, out var a)) continue;
                a.SuitablePositions++;
                var baseProblem = BaseProblem186(song, slot.Position);
                if (!string.IsNullOrWhiteSpace(baseProblem))
                {
                    a.RejectedCount++;
                    AddReason186(a, baseProblem);
                    continue;
                }

                a.CandidateCount++;
                var blocks = ExplainHardRuleBlocks(song, slot.Item.Start, slot.Hour.Station, slot.Hour);
                if (blocks.Count > 0 || !PassesHardRules(song, slot.Item.Start, slot.Hour.Station, slot.Hour))
                {
                    a.RejectedCount++;
                    foreach (var reason in blocks.DefaultIfEmpty("harde plannerregel")) AddReason186(a, reason);
                    continue;
                }
                if (slot.Item.SongId == song.Id) continue;

                a.ValidLostCount++;
                var score = ScoreSong(song, slot.Item.Start, slot.Hour.Station, slot.Hour, planningPosition: slot.Position, planningContext: slot.Item.PlanningContext);
                if (actualSong is not null && actualScore >= score - 0.001)
                {
                    a.ScoreLossCount++;
                    AddReason186(a, "andere kandidaat hogere score");
                }
                else
                {
                    a.CapacityLossCount++;
                    AddReason186(a, "capaciteitsprobleem / positie reeds gevuld");
                }
            }
        }

        var rows = new List<ExposureRow186>();
        foreach (var a in acc.Values)
        {
            var timeline = BuildCompleteSongTimeline(a.Song)
                .Where(x => x.When.Date <= end && (station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) || x.Station.Equals(station, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(x => x.When).ToList();
            // "Laatste keer" is bewust de laatste werkelijk verlopen/historische passage,
            // niet de laatste reeds geplande toekomstige spin binnen de rapportperiode.
            var historyCutoff = end.AddDays(1).AddTicks(-1);
            if (historyCutoff > DateTime.Now) historyCutoff = DateTime.Now;
            var last = timeline.Where(x => x.Kind == OccurrenceKind.History && x.When <= historyCutoff)
                .OrderByDescending(x => x.When).FirstOrDefault();
            var metadataProblem = !a.Song.Active || !a.Song.AutoPlanningEnabled || a.Song.Duration <= TimeSpan.Zero;
            string classification;
            if (metadataProblem) classification = "Metadata/probleem";
            else if (a.SuitablePositions == 0) classification = "Nooit aangeboden";
            else if (a.CandidateCount == 0 || (a.RejectedCount > 0 && a.ValidLostCount == 0 && a.PlannedCount == 0)) classification = "Wel kandidaat, maar afgewezen";
            else if (a.PlannedCount == 0 && a.ValidLostCount > 0 && a.ScoreLossCount > 0) classification = "Wel geldig, maar verloren op score";
            else if (a.PlannedCount == 0 && a.CapacityLossCount > 0) classification = "Capaciteitsprobleem";
            else classification = a.PlannedCount > 0 ? "Geplaatst" : "Niet geplaatst";

            var reasonLines = a.Reasons.OrderByDescending(x => x.Value).ThenBy(x => x.Key).Select(x => $"{x.Value}× {x.Key}").ToList();
            rows.Add(new ExposureRow186
            {
                SongId = a.Song.Id,
                Artist = a.Song.Artist,
                Title = a.Song.Title,
                Category = a.Song.Category,
                LastPlayedAt = last?.When,
                LastPlayed = last?.When.ToString("dd/MM HH:mm") ?? "nooit",
                SuitablePositions = a.SuitablePositions,
                CandidateCount = a.CandidateCount,
                RejectedCount = a.RejectedCount,
                PlannedCount = a.PlannedCount,
                ValidLostCount = a.ValidLostCount,
                Classification = classification,
                TopReason = reasonLines.FirstOrDefault() ?? (classification == "Nooit aangeboden" ? "geen templatepositie voor bron" : "—"),
                ReasonsDetail = string.Join(Environment.NewLine, reasonLines)
            });
        }

        var sort = (ExposureSortBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? ExposureSortBox.Text;
        IEnumerable<ExposureRow186> ordered = sort switch
        {
            "1x gespeeld" => rows.OrderBy(x => x.PlannedCount == 1 ? 0 : 1).ThenBy(x => x.PlannedCount),
            "Minste exposure" => rows.OrderBy(x => x.PlannedCount).ThenByDescending(x => x.SuitablePositions),
            "Langst niet gespeeld" => rows.OrderBy(x => x.LastPlayedAt ?? DateTime.MinValue),
            "Meeste afwijzingen" => rows.OrderByDescending(x => x.RejectedCount),
            _ => rows.OrderBy(x => x.PlannedCount == 0 ? 0 : 1).ThenBy(x => x.PlannedCount).ThenByDescending(x => x.RejectedCount)
        };

        _exposureRows186.Clear();
        foreach (var row in ordered) _exposureRows186.Add(row);
        var zero = rows.Count(x => x.PlannedCount == 0);
        ExposureStatusText.Text = $"{sourceSongs.Count} songs • {slots.Count} normale muziekposities onderzocht • {zero} song(s) 0× gespeeld • periode {start:dd/MM/yyyy}–{end:dd/MM/yyyy}. Candidate- en afwijsredenen komen rechtstreeks uit de actieve plannerregels.";
    }

    PlaylistItem? SelectedPlaylistItem186() => PlaylistGrid?.SelectedItem as PlaylistItem ?? DjPlaylistGrid?.SelectedItem as PlaylistItem;
    Song? SelectedPlaylistSong186()
    {
        var item = SelectedPlaylistItem186();
        return item?.SongId is long id ? CachedSong(id) : null;
    }

    HourBlock? HourForItem186(PlaylistItem item)
        => _hours.FirstOrDefault(h => h.Items.Contains(item))
           ?? _periodPlans.Values.SelectMany(x => x).FirstOrDefault(h => h.Items.Contains(item))
           ?? _periodPlansByStation.Values.SelectMany(x => x.Values).SelectMany(x => x).FirstOrDefault(h => h.Items.Contains(item));

    static string DistanceText186(TimeSpan distance)
    {
        var sign = distance < TimeSpan.Zero ? "-" : "";
        distance = distance.Duration();
        if (distance.TotalDays >= 1) return $"{sign}{(int)distance.TotalDays}d {distance.Hours}u{distance.Minutes:00}";
        return $"{sign}{(int)distance.TotalHours}u{distance.Minutes:00}";
    }

    void ShowHistoryWindow186(string title, IEnumerable<(DateTime When, Song Song, string Station, string Source)> occurrences, DateTime reference, string summary)
    {
        var rows = occurrences.OrderBy(x => x.When).Select(x => new HistoryAuditRow186
        {
            Section = Math.Abs((x.When - reference).TotalSeconds) < 1 ? "HUIDIG" : x.When < reference ? "VORIGE" : "VOLGENDE",
            WhenText = x.When.ToString("dd/MM/yyyy HH:mm:ss"),
            DistanceText = Math.Abs((x.When - reference).TotalSeconds) < 1 ? "nu" : x.When < reference ? DistanceText186(reference - x.When) + " geleden" : DistanceText186(x.When - reference) + " gepland",
            Artist = x.Song.Artist,
            Title = x.Song.Title,
            Category = x.Song.Category,
            Source = $"{x.Station} • {x.Source}"
        }).ToList();
        new HistoryAuditWindow(title, summary, rows) { Owner = this }.ShowDialog();
    }

    List<(DateTime When, Song Song, string Station, string Source)> SongOccurrences186(Song song, string? stationName = null)
        => BuildCompleteSongTimeline(song)
            .Where(x => string.IsNullOrWhiteSpace(stationName) || stationName.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) || x.Station.Equals(stationName, StringComparison.OrdinalIgnoreCase))
            .Select(x => (x.When, song, x.Station, x.Source))
            .DistinctBy(x => $"{x.When:O}|{x.Station}|{x.Source}").ToList();

    void PlaylistWhenSongPlayed_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedPlaylistItem186(); var song = SelectedPlaylistSong186(); if (item is null || song is null) return;
        var occ = SongOccurrences186(song, item.Station);
        var ordered = occ.Select(x => x.When).OrderBy(x => x).ToList();
        var gaps = ordered.Zip(ordered.Skip(1), (a,b) => b-a).Where(x => x > TimeSpan.Zero).ToList();
        var active = ActiveRules(item.Start, song, item.Station, HourForItem186(item)).Where(x => x.HardRule && x.Kind is RuleKind.MinimumTitleSeparation or RuleKind.MinimumSongRest or RuleKind.MinimumTrackSeparationInFolder).Select(x => x.Value).DefaultIfEmpty(song.GetProfile(item.Station).MinimumRotationMinutes).Max();
        var summary = $"Gemiddelde afstand: {(gaps.Count == 0 ? "—" : DistanceText186(TimeSpan.FromMinutes(gaps.Average(x => x.TotalMinutes))))}   •   Kortste afstand: {(gaps.Count == 0 ? "—" : DistanceText186(gaps.Min()))}   •   Regel vereist: {(active > 0 ? DistanceText186(TimeSpan.FromMinutes(active)) : "geen minimum")}   •   verleden én reeds geplande toekomst zijn opgenomen.";
        ShowHistoryWindow186(song.Display, occ, item.Start, summary);
    }

    void PlaylistWhenArtistPlayed_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedPlaylistItem186(); var song = SelectedPlaylistSong186(); if (item is null || song is null) return;
        var related = _songs.Where(x => IsMusicItemType(x.ItemType) && ArtistIdentityService.Overlaps(x.Artist, song.Artist)).ToList();
        var occ = related.SelectMany(s => SongOccurrences186(s, item.Station)).DistinctBy(x => $"{x.When:O}|{x.Song.Id}|{x.Station}").ToList();
        var times = occ.OrderBy(x => x.When).Select(x => x.When).ToList();
        var gaps = times.Zip(times.Skip(1), (a,b) => b-a).Where(x => x > TimeSpan.Zero).ToList();
        var required = ActiveRules(item.Start, song, item.Station, HourForItem186(item)).Where(x => x.HardRule && x.Kind == RuleKind.MinimumArtistSeparation).Select(x => x.Value).DefaultIfEmpty(0).Max();
        var summary = $"Artiestafstand vereist: {(required > 0 ? DistanceText186(TimeSpan.FromMinutes(required)) : "geen minimum")}   •   Kortste geplande/gevonden afstand: {(gaps.Count == 0 ? "—" : DistanceText186(gaps.Min()))}   •   samenwerkingen tellen mee via de centrale artiest-identiteit.";
        ShowHistoryWindow186(song.Artist.ToUpperInvariant(), occ, item.Start, summary);
    }

    void PlaylistWhenCategoryPlayed_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedPlaylistItem186(); var song = SelectedPlaylistSong186(); if (item is null || song is null) return;
        var related = _songs.Where(x => x.Category.Equals(song.Category, StringComparison.OrdinalIgnoreCase)).ToList();
        var occ = related.SelectMany(s => SongOccurrences186(s, item.Station)).DistinctBy(x => $"{x.When:O}|{x.Song.Id}|{x.Station}").ToList();
        var required = ActiveRules(item.Start, song, item.Station, HourForItem186(item)).Where(x => x.HardRule && x.Kind == RuleKind.MinimumCategorySeparation).Select(x => x.Value).DefaultIfEmpty(0).Max();
        var summary = $"Categorie: {song.Category}   •   minimumafstand categorie: {(required > 0 ? DistanceText186(TimeSpan.FromMinutes(required)) : "geen minimum")}   •   verleden én geplande toekomst opgenomen.";
        ShowHistoryWindow186(song.Category, occ, item.Start, summary);
    }

    void PlaylistOpenSongDatabase_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedPlaylistSong186(); if (song is null) return;
        DatabaseTab.IsSelected = true;
        DatabaseSearchBox.Text = song.Display;
        DatabaseSongsGrid.SelectedItem = song;
        DatabaseSongsGrid.ScrollIntoView(song);
    }

    void PlaylistPlaySong_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedPlaylistSong186(); if (song is null) return;
        DatabaseTab.IsSelected = true;
        DatabaseSongsGrid.SelectedItem = song;
        _selectedSong = song;
        PlaySelectedSong_Click(sender, e);
    }

    IReadOnlyList<Song> CandidatesForPlaylistItem186(PlaylistItem item, HourBlock hour)
    {
        var slot = BuildSlotContext186(hour, item);
        if (slot is null) return Array.Empty<Song>();
        return BaseSongsForSlot186(slot).Where(x => string.IsNullOrWhiteSpace(BaseProblem186(x, slot.Position))).DistinctBy(x => x.Id).ToList();
    }

    void ShowAuditText186(string title, string body) => new AuditTextWindow(title, body) { Owner = this }.ShowDialog();

    void PlaylistWhyChosen_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedPlaylistItem186(); var song = SelectedPlaylistSong186(); if (item is null || song is null) return;
        var hour = HourForItem186(item); if (hour is null) return;
        var slot = BuildSlotContext186(hour, item);
        var candidates = CandidatesForPlaylistItem186(item, hour)
            .Select(s =>
            {
                var blocks = ExplainHardRuleBlocks(s, item.Start, hour.Station, hour);
                var passes = blocks.Count == 0 && PassesHardRules(s, item.Start, hour.Station, hour);
                if (!passes && blocks.Count == 0) blocks.Add("Interne plannerbeperking: kandidaat faalt de finale hard-rule evaluator.");
                return new { Song = s, Blocks = blocks, Passes = passes, Score = ScoreSong(s, item.Start, hour.Station, hour, planningPosition: slot?.Position, planningContext: item.PlanningContext) };
            })
            .OrderByDescending(x => x.Score).ToList();
        var selected = candidates.FirstOrDefault(x => x.Song.Id == song.Id);
        var valid = candidates.Where(x => x.Passes).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"POSITIE  {item.Start:dd/MM/yyyy HH:mm:ss} • {hour.Station} • {item.PlanningBlockName} blok {item.PlanningBlockNumber} positie {item.PlanningPositionOrder}");
        sb.AppendLine($"GEKOZEN   {song.Display}");
        sb.AppendLine($"SCORE     {selected?.Score ?? ScoreSong(song, item.Start, hour.Station, hour):0.0}");
        sb.AppendLine($"KANDIDATEN {candidates.Count} totaal • {valid.Count} geldig");
        sb.AppendLine();
        sb.AppendLine("RANGSCHIKKING GELDIGE KANDIDATEN");
        var n = 1;
        foreach (var row in valid.Take(15)) sb.AppendLine($"{n++,2}. {row.Score,8:0.0}  {row.Song.Artist} – {row.Song.Title}{(row.Song.Id == song.Id ? "   ← GEKOZEN" : "")}");
        sb.AppendLine();
        if (selected?.Blocks.Count > 0) { sb.AppendLine("WAARSCHUWING: de gekozen song heeft volgens de actuele regels nu blokkeringen:"); foreach (var r in selected.Blocks) sb.AppendLine("• " + r); }
        else sb.AppendLine(valid.FirstOrDefault()?.Song.Id == song.Id ? "✓ De gekozen song is geldig en staat bovenaan de actuele geldige score-rangschikking." : "ℹ De playlist kan handmatig gewijzigd zijn of met een eerdere regelaanpak zijn gegenereerd; hierboven staat de actuele herberekening.");
        ShowAuditText186($"Waarom is deze song gekozen? — {song.Display}", sb.ToString());
    }

    void PlaylistEffectiveRules_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedPlaylistItem186(); var song = SelectedPlaylistSong186(); if (item is null || song is null) return;
        var hour = HourForItem186(item);
        var active = ActiveRules(item.Start, song, item.Station, hour).OrderByDescending(x => x.HardRule).ThenBy(x => x.Scope).ThenBy(x => x.Name).ToList();
        var blocks = ExplainHardRuleBlocks(song, item.Start, item.Station, hour);
        var sb = new StringBuilder();
        sb.AppendLine($"{song.Display} • {item.Start:dd/MM/yyyy HH:mm:ss} • {item.Station}");
        sb.AppendLine($"Actieve regels: {active.Count} • harde blokkeringen op dit moment: {blocks.Count}");
        sb.AppendLine();
        foreach (var rule in active)
        {
            var violated = blocks.Any(x => x.Contains(rule.Name, StringComparison.OrdinalIgnoreCase) || x.Contains(rule.Kind.ToString(), StringComparison.OrdinalIgnoreCase));
            sb.AppendLine($"{(violated ? "✗" : "✓")} {(rule.HardRule ? "HARD" : "SOFT"),4} • {rule.Name} • {rule.RuleTypeDisplay}");
            sb.AppendLine($"    instelling: {rule.SettingDisplay} • scope: {rule.ScopeDisplay} / {rule.ScopeValue} • station: {(rule.StationId.HasValue ? StationLabel170(rule.StationId) : "globaal")} • groep: {RuleGroupPath170(rule.Id)}");
        }
        if (blocks.Count > 0) { sb.AppendLine(); sb.AppendLine("CONCRETE BLOKKERINGEN"); foreach (var r in blocks) sb.AppendLine("• " + r); }
        ShowAuditText186($"Effectieve regels — {song.Display}", sb.ToString());
    }

    void PlaylistRejectedAlternatives_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedPlaylistItem186(); var song = SelectedPlaylistSong186(); if (item is null || song is null) return;
        var hour = HourForItem186(item); if (hour is null) return;
        var slot = BuildSlotContext186(hour, item);
        var rejected = CandidatesForPlaylistItem186(item, hour)
            .Select(s =>
            {
                var blocks = ExplainHardRuleBlocks(s, item.Start, hour.Station, hour);
                var passes = blocks.Count == 0 && PassesHardRules(s, item.Start, hour.Station, hour);
                if (!passes && blocks.Count == 0) blocks.Add("Interne plannerbeperking: kandidaat faalt de finale hard-rule evaluator.");
                return new { Song=s, Blocks=blocks, Passes=passes, Score=ScoreSong(s, item.Start, hour.Station, hour, planningPosition: slot?.Position, planningContext:item.PlanningContext) };
            })
            .Where(x => !x.Passes).OrderByDescending(x => x.Score).Take(50).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"Positie {item.Start:dd/MM HH:mm:ss} • gekozen: {song.Display}");
        sb.AppendLine($"Afgewezen kandidaten met concrete harde redenen: {rejected.Count}");
        sb.AppendLine();
        var n=1;
        foreach (var r in rejected)
        {
            sb.AppendLine($"{n++,2}. score {r.Score:0.0} • {r.Song.Display}");
            foreach (var reason in r.Blocks.Take(6)) sb.AppendLine("    - " + reason);
        }
        if (rejected.Count == 0) sb.AppendLine("Geen hard afgewezen alternatieven gevonden voor deze positie. Geldige maar lager scorende kandidaten zie je via ‘Waarom is deze song gekozen?’. ");
        ShowAuditText186("Afgewezen alternatieven", sb.ToString());
    }

    ExposureRow186? SelectedExposureRow186() => ExposureGrid?.SelectedItem as ExposureRow186;
    Song? SelectedExposureSong186() => SelectedExposureRow186() is { } row ? CachedSong(row.SongId) : null;

    void ExposureOpenSong_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedExposureSong186(); if (song is null) return;
        DatabaseTab.IsSelected = true; DatabaseSearchBox.Text = song.Display; DatabaseSongsGrid.SelectedItem = song; DatabaseSongsGrid.ScrollIntoView(song);
    }

    void ExposureOpenCategory_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedExposureSong186(); if (song is null) return;
        DatabaseTab.IsSelected = true; DatabaseSearchBox.Text = song.Category;
    }

    void ExposureShowHistory_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedExposureSong186(); if (song is null) return;
        var reference = (ExposureToPicker.SelectedDate ?? PlanningDate.Date).Date.AddHours(23).AddMinutes(59);
        var station = ExposureStationBox.SelectedItem?.ToString();
        ShowHistoryWindow186(song.Display, SongOccurrences186(song, station), reference, $"Volledige beschikbare songhistorie en reeds geplande toekomst{(string.IsNullOrWhiteSpace(station) || station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase) ? "" : $" voor {station}")}.");
    }

    void ExposureShowReasons_Click(object sender, RoutedEventArgs e)
    {
        var row = SelectedExposureRow186(); if (row is null) return;
        ShowAuditText186($"Afwijsredenen — {row.Artist} – {row.Title}", $"Classificatie: {row.Classification}\nGeschikte posities: {row.SuitablePositions}\nKandidaat geweest: {row.CandidateCount}\nAfgewezen: {row.RejectedCount}\nGepland: {row.PlannedCount}\nGeldig maar verloren: {row.ValidLostCount}\n\nAFWIJSREDENEN\n{(string.IsNullOrWhiteSpace(row.ReasonsDetail) ? "Geen concrete afwijsreden geregistreerd." : row.ReasonsDetail)}");
    }

    void ExposureTestRules_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedExposureSong186(); if (song is null) return;
        var when = (ExposureToPicker.SelectedDate ?? PlanningDate.Date).Date.AddHours(12);
        var station = ExposureStationBox.SelectedItem?.ToString() ?? CurrentStation;
        if (station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) station = CurrentStation;
        var hour = ExposureHours186(station, when.Date, when.Date).FirstOrDefault(h => h.HourStart.Hour == when.Hour);
        var active = ActiveRules(when, song, station, hour).ToList();
        var blocks = ExplainHardRuleBlocks(song, when, station, hour);
        var sb = new StringBuilder($"Testmoment: {when:dd/MM/yyyy HH:mm} • {station}\nSong: {song.Display}\n\n");
        foreach (var rule in active) sb.AppendLine($"• {(rule.HardRule ? "HARD" : "SOFT")} {rule.Name} — {rule.SettingDisplay} — {rule.ScopeDisplay}/{rule.ScopeValue}");
        sb.AppendLine(); sb.AppendLine(blocks.Count == 0 ? "✓ Song is op dit testmoment niet door een harde regel geblokkeerd." : "Harde blokkeringen:");
        foreach (var b in blocks) sb.AppendLine("✗ " + b);
        ShowAuditText186($"Alle regels testen — {song.Display}", sb.ToString());
    }

    List<(SlotContext186 Slot, List<string> Blocks)> FutureSlotAudit186(Song song, int maxSlots = 1600)
    {
        var station = ExposureStationBox.SelectedItem?.ToString() ?? CurrentStation;
        if (station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) station = CurrentStation;
        var start = DateTime.Now;
        var end = start.AddDays(21);
        var result = new List<(SlotContext186, List<string>)>();
        foreach (var hour in ExposureHours186(station, start.Date, end.Date))
        {
            foreach (var item in hour.Items.OrderBy(x => x.Start))
            {
                if (item.Start < start) continue;
                var slot = BuildSlotContext186(hour, item); if (slot is null) continue;
                if (!BaseSongsForSlot186(slot).Any(x => x.Id == song.Id)) continue;
                var problem = BaseProblem186(song, slot.Position);
                var blocks = string.IsNullOrWhiteSpace(problem) ? ExplainHardRuleBlocks(song, item.Start, hour.Station, hour) : new List<string>{ problem };
                result.Add((slot, blocks));
                if (result.Count >= maxSlots) return result;
            }
        }
        return result;
    }

    void ExposureFindNextPosition_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedExposureSong186(); if (song is null) return;
        var audited = FutureSlotAudit186(song);
        var valid = audited.Where(x => x.Blocks.Count == 0 && PassesHardRules(song, x.Slot.Item.Start, x.Slot.Hour.Station, x.Slot.Hour)).Take(8).ToList();
        var blockedBefore = audited.TakeWhile(x => valid.Count == 0 || x.Slot.Item.Start < valid[0].Slot.Item.Start).Where(x => x.Blocks.Count > 0).Take(12).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("EERSTVOLGENDE GELDIGE MOMENTEN");
        if (valid.Count == 0) sb.AppendLine("Geen geldige positie gevonden in de reeds geplande komende 21 dagen.");
        foreach (var v in valid) sb.AppendLine($"✓ {v.Slot.Item.Start:dd/MM HH:mm:ss} • {v.Slot.Hour.Station} • {v.Slot.Item.PlanningBlockName} / {v.Slot.SourceName}");
        if (blockedBefore.Count > 0)
        {
            sb.AppendLine(); sb.AppendLine("WAAROM EERDERE KANSEN NIET KONDEN");
            foreach (var b in blockedBefore) sb.AppendLine($"✗ {b.Slot.Item.Start:dd/MM HH:mm} • {CompactReason186(b.Blocks[0])}");
        }
        ShowAuditText186($"Eerstvolgende positie — {song.Display}", sb.ToString());
    }

    void ExposurePlanManual_Click(object sender, RoutedEventArgs e)
    {
        var song = SelectedExposureSong186(); if (song is null) return;
        var first = FutureSlotAudit186(song).FirstOrDefault(x => x.Blocks.Count == 0 && PassesHardRules(song, x.Slot.Item.Start, x.Slot.Hour.Station, x.Slot.Hour));
        if (first.Slot is null)
        {
            MessageBox.Show("Geen geldige toekomstige positie gevonden in de reeds geplande komende 21 dagen.", "Handmatig plannen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var old = first.Slot.Item;
        if (MessageBox.Show($"{song.Display} handmatig plannen op {old.Start:dd/MM/yyyy HH:mm:ss} in {first.Slot.Hour.Station}?\n\nDe huidige song op die positie wordt vervangen; de templatepositie blijft behouden.", "Handmatig plannen", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        old.SongId = song.Id; old.Artist = song.Artist; old.Title = song.Title; old.Category = song.Category; old.Duration = song.Duration; old.FileName = ResolveSongAudioPath(song); old.Source += " • handmatig via exposure";
        SortHour(first.Slot.Hour);
        if (HoursGrid.SelectedItem == first.Slot.Hour) PlaylistGrid.Items.Refresh();
        AnalyzeExposure_Click(sender, e);
        StatusText.Text = $"Handmatig gepland: {song.Display} op {old.Start:dd/MM HH:mm:ss}.";
    }
    // 1.4.86: finale invariant voor Tune of the Week. De Tune-jingle, een eventuele
    // hitlijst-nummerjingle en de Tune-song vormen één beschermd blok. Gewone imaging
    // wordt uit dat blok verwijderd; vaste content (advertising/TOTH/Regional/command)
    // dwingt het volledige blok naar erna in plaats van ertussen te blijven staan.
    void ProtectTuneOfWeekPair186(HourBlock h)
    {
        var tuneItem = h.Items.FirstOrDefault(x => x.Source.Equals("Tune of the Week – song", StringComparison.OrdinalIgnoreCase));
        var tuneJingle = h.Items.FirstOrDefault(x => x.Source.Equals("Tune of the Week – jingle", StringComparison.OrdinalIgnoreCase));
        if (tuneItem is null || tuneJingle is null || tuneJingle.Duration <= TimeSpan.Zero) return;

        tuneItem.PlanningContext = "TuneOfWeekProtectedPair";
        tuneJingle.PlanningContext = "TuneOfWeekProtectedPair";
        tuneJingle.Notes = "PROTECTED PAIR: exclusieve TOTW-jingle staat direct vóór de gekoppelde TOTW-song; niets mag ertussen.";

        // Als deze Tune óók een hitlijsttrack is, staat de nummerjingle vóór het beschermde paar.
        // Dus: nummerjingle -> TOTW-jingle -> TOTW-song. Nooit nummerjingle tussen TOTW-jingle en song.
        var numberJingle = FindNumberJingleForListSong(h, tuneItem);
        var tuneSeconds = Math.Max(0.01, tuneJingle.Duration.TotalSeconds - tuneJingle.OverlapSeconds);
        var numberSeconds = numberJingle is null ? 0.0 : Math.Max(0.01, numberJingle.Duration.TotalSeconds - numberJingle.OverlapSeconds);

        bool IsPairMember(PlaylistItem x) => ReferenceEquals(x, tuneItem) || ReferenceEquals(x, tuneJingle) || ReferenceEquals(x, numberJingle);
        bool IsOrdinaryImaging(PlaylistItem x) => x.Type.Equals("Jingle", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Sweeper", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Promo", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Imaging", StringComparison.OrdinalIgnoreCase);
        bool IsFixedContent(PlaylistItem x) => x.Locked || IsHardClockAnchorItem(x)
            || x.Type.Equals("Advertising", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Commercial", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Reclame", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("TOTH", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Regional", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Nieuws", StringComparison.OrdinalIgnoreCase)
            || x.Type.Equals("Commando", StringComparison.OrdinalIgnoreCase)
            || x.Source.Contains("Advertising", StringComparison.OrdinalIgnoreCase)
            || x.Source.Contains("reclame", StringComparison.OrdinalIgnoreCase);
        DateTime EffectiveEnd(PlaylistItem x) => x.Start.AddSeconds(Math.Max(0, x.Duration.TotalSeconds - x.OverlapSeconds));

        void PlaceExactChain(DateTime songStart)
        {
            tuneItem.Start = songStart;
            tuneJingle.Start = songStart.AddSeconds(-tuneSeconds);
            if (numberJingle is not null)
            {
                numberJingle.Start = tuneJingle.Start.AddSeconds(-numberSeconds);
                numberJingle.PlanningContext = "ListNumberJingleBeforeTuneOfWeek";
            }
        }

        DateTime ChainStart() => numberJingle?.Start ?? tuneJingle.Start;

        void ShiftFollowingPlanableItems(DateTime oldSongStart, DateTime newSongStart, DateTime blockerEnd)
        {
            var delta = newSongStart - oldSongStart;
            if (delta <= TimeSpan.Zero) return;
            var nextFixed = h.Items.Where(x => !IsPairMember(x) && IsFixedContent(x) && x.Start >= blockerEnd)
                .OrderBy(x => x.Start).FirstOrDefault();
            foreach (var item in h.Items.Where(x => !IsPairMember(x) && !IsFixedContent(x)
                && x.Start >= oldSongStart && (nextFixed is null || x.Start < nextFixed.Start)).ToList())
                item.Start = item.Start.Add(delta);
        }

        // Eerst de exacte directe timing herstellen, ongeacht wat eerdere imaging-/nummerlogica deed.
        PlaceExactChain(tuneItem.Start);
        if (ChainStart() < h.HourStart)
        {
            var oldSongStart = tuneItem.Start;
            var newSongStart = h.HourStart.AddSeconds(numberSeconds + tuneSeconds);
            PlaceExactChain(newSongStart);
            ShiftFollowingPlanableItems(oldSongStart, newSongStart, h.HourStart);
        }

        // Herhaal omdat een TPI-/advertising-refresh het paar meerdere vaste blokken kan laten kruisen.
        // Gewone imaging wordt verwijderd; reclame/TOTH/nieuws/andere vaste inhoud blijft bestaan en
        // dwingt het VOLLEDIGE paar naar na dat vaste blok.
        for (var pass = 0; pass < Math.Max(32, h.Items.Count + 8); pass++)
        {
            var chainStart = ChainStart();
            var tuneEnd = tuneItem.Start + tuneItem.Duration;

            // Absoluut geen andere jingle/sweeper/promo in de exclusieve voorloop.
            var imagingIntruders = h.Items.Where(x => !IsPairMember(x) && IsOrdinaryImaging(x))
                .Where(x => x.Start < tuneItem.Start && EffectiveEnd(x) > tuneJingle.Start.AddMilliseconds(5))
                .ToList();
            foreach (var imaging in imagingIntruders) h.Items.Remove(imaging);

            // Vaste content mag noch tussen jingle/song staan, noch de nummer/TOTW-keten of
            // de Tune-song zelf overlappen. Verplaats de hele keten na het laatste conflict.
            var fixedIntruders = h.Items.Where(x => !IsPairMember(x) && IsFixedContent(x))
                .Where(x => (x.Duration <= TimeSpan.Zero
                                ? x.Start > chainStart && x.Start < tuneEnd
                                : x.Start < tuneEnd && EffectiveEnd(x) > chainStart.AddMilliseconds(5)))
                .OrderBy(x => x.Start).ToList();
            if (fixedIntruders.Count > 0)
            {
                var blockerEnd = fixedIntruders.Max(x => x.Duration <= TimeSpan.Zero ? x.Start : EffectiveEnd(x));
                var oldSongStart = tuneItem.Start;
                var newSongStart = blockerEnd.AddSeconds(numberSeconds + tuneSeconds);
                PlaceExactChain(newSongStart);
                ShiftFollowingPlanableItems(oldSongStart, newSongStart, blockerEnd);
                continue;
            }

            // Ook een onverwacht niet-vast item mag letterlijk niet TUSSEN TOTW-jingle en song staan.
            // We verwijderen nooit muziek: zulke planbare inhoud schuift direct achter de Tune-song.
            var between = h.Items.Where(x => !IsPairMember(x) && x.Start > tuneJingle.Start && x.Start < tuneItem.Start).OrderBy(x => x.Start).ToList();
            if (between.Count > 0)
            {
                var cursor = tuneItem.Start + tuneItem.Duration;
                foreach (var item in between)
                {
                    if (IsOrdinaryImaging(item)) { h.Items.Remove(item); continue; }
                    item.Start = cursor;
                    cursor += item.Duration;
                }
                continue;
            }
            break;
        }

        // Finale invariant – altijd opnieuw exact zetten. Hiermee kan sortering of een zero-duration
        // placeholder de exclusieve volgorde niet meer omdraaien.
        PlaceExactChain(tuneItem.Start);

        // 1.4.91: ook exact dezelfde starttijd als de TOTW-jingle is beschermd. Een gewone
        // zero-duration jingle/sweeper op die tijd zou anders na de TOTW-jingle kunnen sorteren
        // en visueel toch tussen jingle en song belanden. Vaste zero-duration ankers worden
        // door SameTimePlaylistPriority vóór de keten gesorteerd; gewone imaging verwijderen we.
        var sameStartIntruders = h.Items.Where(x => !IsPairMember(x) && x.Start == tuneJingle.Start).ToList();
        foreach (var item in sameStartIntruders)
        {
            if (IsOrdinaryImaging(item)) h.Items.Remove(item);
            else if (!IsFixedContent(item)) item.Start = tuneItem.Start + tuneItem.Duration;
        }

        // Safety-net: er mag op geen enkele codepath nog een item met een starttijd strikt tussen
        // de TOTW-jingle en de TOTW-song bestaan. Imaging wordt verwijderd; andere planbare content
        // schuift achter de song. Vaste content is hierboven reeds door relocation weggewerkt.
        var finalBetween = h.Items.Where(x => !IsPairMember(x) && x.Start > tuneJingle.Start && x.Start < tuneItem.Start).OrderBy(x => x.Start).ToList();
        var afterTune = tuneItem.Start + tuneItem.Duration;
        foreach (var item in finalBetween)
        {
            if (IsOrdinaryImaging(item)) h.Items.Remove(item);
            else if (!IsFixedContent(item)) { item.Start = afterTune; afterTune += item.Duration; }
            else AppendPlanningLog($"TOTW PROTECTION WARNING: vast item '{item.Title}' stond nog tussen Tune-jingle en Tune-song; pair wordt bij volgende integriteitscontrole opnieuw verplaatst.\n");
        }

        SortHour(h);
    }


}

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly Dictionary<string, List<Song>> _rankingArtistTitleIndex = new(StringComparer.Ordinal);
    readonly Dictionary<string, List<Song>> _rankingTitleIndex = new(StringComparer.Ordinal);
    readonly Dictionary<string, List<Song>> _rankingTokenIndex = new(StringComparer.Ordinal);
    readonly Dictionary<string, List<Song>> _rankingPathIndex = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Song>> _rankingIsrcIndex = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Song>> _rankingSpotifyIdIndex = new(StringComparer.OrdinalIgnoreCase);
    readonly DispatcherTimer _rankingLibrarySearchTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };
    readonly DispatcherTimer _rankingCandidateSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(260) };
    bool _rankingV1433Initialized;
    bool _refreshingRankingFolderTree;
    bool _updatingRankingCandidateSearch;
    Point _rankingLibraryDragStartPoint;

    void InitializeRankingLibraryV1433()
    {
        if (_rankingV1433Initialized) return;
        _rankingV1433Initialized = true;
        _rankingLibrarySearchTimer.Tick += (_, _) =>
        {
            _rankingLibrarySearchTimer.Stop();
            ApplyRankingFolderFilter();
        };
        _rankingCandidateSearchTimer.Tick += (_, _) =>
        {
            _rankingCandidateSearchTimer.Stop();
            if (SelectedRankingEntry is RankedListEntry entry)
                PopulateRankingCandidates(entry, RankingCandidateSearchBox.Text);
        };
        RefreshRankingFolderTree();
        ApplyRankingFolderFilter();
    }

    static void AddRankingLookup(Dictionary<string, List<Song>> index, string key, Song song)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        if (!index.TryGetValue(key, out var rows))
        {
            rows = new List<Song>();
            index[key] = rows;
        }
        if (!rows.Contains(song)) rows.Add(song);
    }

    static string RankingArtistTitleKey(string? artist, string? title)
        => $"{NormalizeRankingText(artist ?? "")}|{NormalizeRankingText(title ?? "")}";

    static string RankingPathKey(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        return path.Trim().Trim('"').Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
    }

    static string RankingIsrcKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        return new string(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
    }

    void RebuildRankingLookupIndexes()
    {
        _rankingArtistTitleIndex.Clear();
        _rankingTitleIndex.Clear();
        _rankingTokenIndex.Clear();
        _rankingPathIndex.Clear();
        _rankingIsrcIndex.Clear();
        _rankingSpotifyIdIndex.Clear();

        foreach (var song in _songs)
        {
            var artist = NormalizeRankingText(song.Artist);
            var title = NormalizeRankingText(song.Title);
            AddRankingLookup(_rankingArtistTitleIndex, $"{artist}|{title}", song);
            AddRankingLookup(_rankingTitleIndex, title, song);

            AddRankingLookup(_rankingPathIndex, RankingPathKey(song.LocalFileName), song);
            AddRankingLookup(_rankingPathIndex, RankingPathKey(song.FileName), song);
            AddRankingLookup(_rankingIsrcIndex, RankingIsrcKey(song.Isrc), song);
            AddRankingLookup(_rankingIsrcIndex, RankingIsrcKey(song.SpotifyIsrc), song);
            AddRankingLookup(_rankingSpotifyIdIndex, (song.SpotifyId ?? "").Trim(), song);

            var searchable = NormalizeRankingText($"{song.Artist} {song.Title} {Path.GetFileNameWithoutExtension(song.FileName)} {Path.GetFileNameWithoutExtension(song.LocalFileName)} {song.AllFolders}");
            foreach (var token in TokenSet(searchable).Where(x => x.Length >= 2))
                AddRankingLookup(_rankingTokenIndex, token, song);
        }
    }

    List<Song> GetIndexedRankingSearchPool(string rawQuery)
    {
        var normalized = NormalizeRankingText(rawQuery);
        var tokens = TokenSet(normalized).Where(x => x.Length >= 2).ToList();
        if (tokens.Count == 0) return _songs.ToList();

        var pool = new HashSet<Song>();
        foreach (var token in tokens)
            if (_rankingTokenIndex.TryGetValue(token, out var rows))
                foreach (var song in rows) pool.Add(song);

        return pool.Count == 0 ? _songs.ToList() : pool.ToList();
    }

    List<Song> GetIndexedRankingAutomaticPool(RankedListEntry entry)
    {
        var artist = NormalizeRankingText(entry.Artist);
        var title = NormalizeRankingText(entry.Title);
        if (_rankingArtistTitleIndex.TryGetValue($"{artist}|{title}", out var exact) && exact.Count > 0)
            return exact.ToList();

        var pool = new HashSet<Song>();
        if (_rankingTitleIndex.TryGetValue(title, out var titleExact))
            foreach (var song in titleExact) pool.Add(song);

        var titleTokens = TokenSet(title).Where(x => x.Length >= 2).ToList();
        foreach (var token in titleTokens)
            if (_rankingTokenIndex.TryGetValue(token, out var rows))
                foreach (var song in rows) pool.Add(song);

        if (pool.Count < 3)
        {
            foreach (var token in TokenSet(artist).Where(x => x.Length >= 2))
                if (_rankingTokenIndex.TryGetValue(token, out var rows))
                    foreach (var song in rows) pool.Add(song);
        }

        if (pool.Count == 0) return _songs.ToList();
        if (pool.Count <= 5000) return pool.ToList();

        var wanted = titleTokens.Concat(TokenSet(artist)).Distinct(StringComparer.Ordinal).ToList();
        return pool.OrderByDescending(song =>
        {
            var candidate = NormalizeRankingText($"{song.Artist} {song.Title}");
            return wanted.Count(token => candidate.Contains(token, StringComparison.Ordinal));
        }).Take(5000).ToList();
    }

    Song? ResolveRankingEntrySong(RankedListEntry entry, bool repairCache = true)
    {
        Song? ResolveRows(IEnumerable<Song>? source)
        {
            if (source is null) return null;
            var rows = source.Distinct().ToList();
            if (rows.Count == 0) return null;
            if (rows.Count == 1) return rows[0];

            var artist = NormalizeRankingText(entry.LinkedArtist);
            var title = NormalizeRankingText(entry.LinkedTitle);
            if (!string.IsNullOrWhiteSpace(artist) && !string.IsNullOrWhiteSpace(title))
            {
                var exact = rows.Where(x => NormalizeRankingText(x.Artist) == artist && NormalizeRankingText(x.Title) == title).ToList();
                if (exact.Count == 1) return exact[0];
                if (exact.Count > 0) rows = exact;
            }

            if (!string.IsNullOrWhiteSpace(entry.LinkedFolderPath))
            {
                var folder = rows.Where(x => x.AllFolders.Contains(entry.LinkedFolderPath, StringComparison.OrdinalIgnoreCase)).ToList();
                if (folder.Count == 1) return folder[0];
                if (folder.Count > 0) rows = folder;
            }

            // Alleen als laatste tie-breaker voor een reeds stabiel gevonden kandidatenpool.
            // Het technische ID is dus nooit meer de primaire identiteit van de hitlijstlink.
            if (entry.SongId.HasValue)
            {
                var cached = rows.FirstOrDefault(x => x.Id == entry.SongId.Value);
                if (cached is not null) return cached;
            }
            return rows.Count == 1 ? rows[0] : null;
        }

        Song? found = null;
        if (entry.HasStableSongLink)
        {
            var localPath = RankingPathKey(entry.LinkedLocalFileName);
            if (!string.IsNullOrWhiteSpace(localPath) && _rankingPathIndex.TryGetValue(localPath, out var localRows))
                found = ResolveRows(localRows);

            if (found is null)
            {
                var filePath = RankingPathKey(entry.LinkedFileName);
                if (!string.IsNullOrWhiteSpace(filePath) && _rankingPathIndex.TryGetValue(filePath, out var fileRows))
                    found = ResolveRows(fileRows);
            }

            if (found is null)
            {
                var isrc = RankingIsrcKey(entry.LinkedIsrc);
                if (!string.IsNullOrWhiteSpace(isrc) && _rankingIsrcIndex.TryGetValue(isrc, out var isrcRows))
                    found = ResolveRows(isrcRows);
            }

            if (found is null && !string.IsNullOrWhiteSpace(entry.LinkedSpotifyId)
                && _rankingSpotifyIdIndex.TryGetValue(entry.LinkedSpotifyId.Trim(), out var spotifyRows))
                found = ResolveRows(spotifyRows);

            if (found is null && !string.IsNullOrWhiteSpace(entry.LinkedArtist) && !string.IsNullOrWhiteSpace(entry.LinkedTitle)
                && _rankingArtistTitleIndex.TryGetValue(RankingArtistTitleKey(entry.LinkedArtist, entry.LinkedTitle), out var titleRows))
                found = ResolveRows(titleRows);
        }
        else if (entry.SongId.HasValue)
        {
            // Migratiepad voor projecten t/m 1.4.32. Zodra de song nog aanwezig is,
            // schrijven we meteen de stabiele kenmerken weg en is het ID niet langer nodig.
            found = _songs.FirstOrDefault(x => x.Id == entry.SongId.Value);
        }

        if (found is not null && repairCache)
        {
            CaptureRankingSongLink(entry, found, preserveMatchMethod: true);
            if (string.IsNullOrWhiteSpace(entry.MatchStatus) || entry.MatchStatus.Contains("herstellen", StringComparison.OrdinalIgnoreCase))
                entry.MatchStatus = "Gekoppeld";
        }
        return found;
    }

    void CaptureRankingSongLink(RankedListEntry entry, Song song, bool preserveMatchMethod = false)
    {
        entry.SongId = song.Id; // uitsluitend snelle runtime-hint / compatibiliteit
        entry.LinkedArtist = song.Artist ?? "";
        entry.LinkedTitle = song.Title ?? "";
        entry.LinkedFileName = song.FileName ?? "";
        entry.LinkedLocalFileName = song.LocalFileName ?? "";
        entry.LinkedIsrc = !string.IsNullOrWhiteSpace(song.Isrc) ? song.Isrc : song.SpotifyIsrc ?? "";
        entry.LinkedSpotifyId = song.SpotifyId ?? "";
        entry.LinkedFolderPath = song.AllFolders ?? "";
        entry.MatchedDisplay = song.Display;
        if (!preserveMatchMethod || string.IsNullOrWhiteSpace(entry.MatchMethod)) entry.MatchMethod = "Bibliotheek";
    }

    static void CaptureRankingSongLinkSnapshot(RankedListEntry entry, Song song)
    {
        entry.SongId = song.Id;
        entry.LinkedArtist = song.Artist ?? "";
        entry.LinkedTitle = song.Title ?? "";
        entry.LinkedFileName = song.FileName ?? "";
        entry.LinkedLocalFileName = song.LocalFileName ?? "";
        entry.LinkedIsrc = !string.IsNullOrWhiteSpace(song.Isrc) ? song.Isrc : song.SpotifyIsrc ?? "";
        entry.LinkedSpotifyId = song.SpotifyId ?? "";
        entry.LinkedFolderPath = song.AllFolders ?? "";
        entry.MatchedDisplay = song.Display;
    }

    void ClearRankingSongLink(RankedListEntry entry)
    {
        entry.SongId = null;
        entry.LinkedArtist = "";
        entry.LinkedTitle = "";
        entry.LinkedFileName = "";
        entry.LinkedLocalFileName = "";
        entry.LinkedIsrc = "";
        entry.LinkedSpotifyId = "";
        entry.LinkedFolderPath = "";
        entry.MatchedDisplay = "";
    }

    void MigrateLegacyRankingLinksFromCurrentLibrary()
    {
        foreach (var entry in _rankedLists.SelectMany(x => x.Entries).Where(x => x.SongId.HasValue && !x.HasStableSongLink))
        {
            var song = _songs.FirstOrDefault(x => x.Id == entry.SongId!.Value);
            if (song is not null) CaptureRankingSongLink(entry, song, preserveMatchMethod: true);
        }
    }

    (int Resolved, int Missing) RepairRankingLinksAfterLibraryChange(bool refreshUi)
    {
        var resolved = 0;
        var missing = 0;
        foreach (var entry in _rankedLists.SelectMany(x => x.Entries).Where(x => x.HasStableSongLink || x.SongId.HasValue))
        {
            var song = ResolveRankingEntrySong(entry, true);
            if (song is not null)
            {
                resolved++;
                entry.MatchStatus = "Gekoppeld";
                if (string.IsNullOrWhiteSpace(entry.MatchMethod)) entry.MatchMethod = "Hersteld";
            }
            else
            {
                entry.SongId = null;
                entry.MatchStatus = "Koppeling herstellen";
                missing++;
            }
        }
        if (refreshUi)
        {
            RefreshRankingView();
            RankingEntriesGrid?.Items.Refresh();
        }
        return (resolved, missing);
    }

    bool IsRankingEntryLinked(RankedListEntry entry) => ResolveRankingEntrySong(entry, true) is not null;
    int ResolvedRankingCount(RankedList list) => list.Entries.Count(IsRankingEntryLinked);

    string RankingStableSongIdentity(Song song)
    {
        var path = RankingPathKey(!string.IsNullOrWhiteSpace(song.LocalFileName) ? song.LocalFileName : song.FileName);
        if (!string.IsNullOrWhiteSpace(path)) return "path:" + path;
        var isrc = RankingIsrcKey(!string.IsNullOrWhiteSpace(song.Isrc) ? song.Isrc : song.SpotifyIsrc);
        if (!string.IsNullOrWhiteSpace(isrc)) return "isrc:" + isrc;
        if (!string.IsNullOrWhiteSpace(song.SpotifyId)) return "spotify:" + song.SpotifyId.Trim().ToLowerInvariant();
        return "title:" + NormalizeChartIdentity(song.Artist, song.Title);
    }

    void RefreshRankingFolderTree()
    {
        if (RankingFolderTree is null) return;
        var selectedPath = (RankingFolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString();
        _refreshingRankingFolderTree = true;
        RankingFolderTree.Items.Clear();
        RankingFolderTree.Items.Add(new TreeViewItem { Header = $"Alle songs ({_songs.Count})", Tag = "*", IsExpanded = true });

        var byId = _folders.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
        var children = _folders.Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(x => x.Key, x => x.OrderBy(y => y.Name, StringComparer.OrdinalIgnoreCase).ToList());
        var roots = _folders.Where(x => !x.ParentId.HasValue || !byId.ContainsKey(x.ParentId.Value))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();

        TreeViewItem Node(FolderInfo folder)
        {
            var path = string.IsNullOrWhiteSpace(folder.FullPath) ? folder.Name : folder.FullPath;
            var count = _databaseFolderIndex.TryGetValue(path, out var songs) ? songs.Count : folder.SongCount;
            var item = new TreeViewItem { Header = $"{folder.Name} ({count})", Tag = path };
            if (children.TryGetValue(folder.Id, out var childFolders))
                foreach (var child in childFolders) item.Items.Add(Node(child));
            return item;
        }

        foreach (var root in roots) RankingFolderTree.Items.Add(Node(root));
        if (roots.Count == 0)
            foreach (var folder in _folders.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                RankingFolderTree.Items.Add(new TreeViewItem { Header = folder.DisplayName, Tag = folder.FullPath });

        TreeViewItem? FindItem(ItemsControl parent, string path)
        {
            foreach (var raw in parent.Items)
            {
                if (raw is not TreeViewItem item) continue;
                if (string.Equals(item.Tag?.ToString(), path, StringComparison.OrdinalIgnoreCase)) return item;
                var nested = FindItem(item, path);
                if (nested is not null) return nested;
            }
            return null;
        }

        var wanted = string.IsNullOrWhiteSpace(selectedPath) ? "*" : selectedPath!;
        var selected = FindItem(RankingFolderTree, wanted);
        if (selected is not null) selected.IsSelected = true;
        _refreshingRankingFolderTree = false;
    }

    void RankingFolderTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_refreshingRankingFolderTree) return;
        _rankingLibrarySearchTimer.Stop();
        ApplyRankingFolderFilter();
    }

    void RankingFolderSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _rankingLibrarySearchTimer.Stop();
        _rankingLibrarySearchTimer.Start();
    }

    void ApplyRankingFolderFilter()
    {
        if (RankingFolderSongsList is null || RankingFolderTree is null || RankingFolderSearchBox is null) return;
        var folder = (RankingFolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "*";
        var query = RankingFolderSearchBox.Text.Trim();

        IEnumerable<Song> data;
        if (folder == "*") data = _songs;
        else if (_databaseFolderIndex.TryGetValue(folder.Trim(), out var indexed)) data = indexed;
        else data = Array.Empty<Song>();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var pool = GetIndexedRankingSearchPool(query).ToHashSet();
            data = data.Where(pool.Contains);
        }

        var rows = data.OrderBy(x => x.Artist, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase).ToList();
        RankingFolderSongsList.ItemsSource = rows;
        RankingFolderTitle.Text = folder == "*" ? $"Bibliotheek ({rows.Count})" : $"{folder} ({rows.Count})";
    }

    void LinkRankingFolderSong_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRankingEntry is not RankedListEntry entry || RankingFolderSongsList.SelectedItem is not Song song)
        {
            RankingStatusText.Text = "Selecteer eerst een lijstpositie en daarna een song uit de bibliotheekmap.";
            return;
        }
        LinkRankingEntry(entry, song, 100, "Bibliotheekmap");
    }

    void RankingFolderSongsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => LinkRankingFolderSong_Click(sender, e);

    void RankingFolderSongsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        => _rankingLibraryDragStartPoint = e.GetPosition(RankingFolderSongsList);

    void RankingFolderSongsList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || RankingFolderSongsList.SelectedItem is not Song song) return;
        var current = e.GetPosition(RankingFolderSongsList);
        if (Math.Abs(current.X - _rankingLibraryDragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(current.Y - _rankingLibraryDragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        DragDrop.DoDragDrop(RankingFolderSongsList, new DataObject("RotationOneRankingSong", song), DragDropEffects.Copy);
    }

    void RankingEntriesGrid_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent("RotationOneRankingSong") ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void RankingEntriesGrid_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("RotationOneRankingSong") || e.Data.GetData("RotationOneRankingSong") is not Song song) return;
        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        var entry = row?.Item as RankedListEntry ?? SelectedRankingEntry;
        if (entry is null) return;
        RankingEntriesGrid.SelectedItem = entry;
        LinkRankingEntry(entry, song, 100, "Slepen uit bibliotheekmap");
        e.Handled = true;
    }

    Song? ResolvePlaylistItemSongFromCurrentLibrary(PlaylistItem item)
    {
        // Voor een hitlijstpositie is de actuele weekeditie + stabiele hitlijstlink leidend.
        // Het technische PlaylistItem.SongId is alleen fallback voor gewone playlistitems.
        if (IsReloadableListPosition(item))
        {
            var edition = ResolveListEdition(item.ListName, item.Start.Date);
            var entry = edition?.Entries.FirstOrDefault(x => x.Key == item.ListKey);
            var linked = entry is null ? null : ResolveRankingEntrySong(entry, true);
            if (linked is not null) return linked;
        }
        return item.SongId.HasValue ? _songs.FirstOrDefault(x => x.Id == item.SongId.Value) : null;
    }

    void ReloadWeeklyListPositionsForWeek_Click(object sender, RoutedEventArgs e)
    {
        var context = ResolvePlaylistContextFromMenu(sender);
        var selectedHour = context.Hour;
        if (selectedHour is null)
        {
            WpfMessageBox.Show("Selecteer eerst een uur van de playlistweek.", "Lijsten opnieuw inladen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        ReloadWeeklyListPositionsForWeek(selectedHour.HourStart.Date, selectedHour.Station, true);
    }

    void RefreshActiveChartPlannedWeek_Click(object sender, RoutedEventArgs e)
    {
        if (_activeRankedList is null || !_activeRankedList.IsWeeklyChart)
        {
            RankingStatusText.Text = "Selecteer eerst een wekelijkse hitlijst.";
            return;
        }
        if (IsGlobalStationName(CurrentStation))
        {
            RankingStatusText.Text = "Kies eerst één concreet station. Zo wordt alleen de juiste geplande stationweek ververst.";
            return;
        }
        var fallbackMonday = ISOWeek.ToDateTime(_activeRankedList.ChartYear, Math.Clamp(_activeRankedList.ChartWeek, 1, ISOWeek.GetWeeksInYear(_activeRankedList.ChartYear)), DayOfWeek.Monday);
        var hasExplicitRange = _activeRankedList.BroadcastDate.HasValue && _activeRankedList.BroadcastEndDate.HasValue;
        var rangeStart = (hasExplicitRange ? _activeRankedList.BroadcastDate!.Value : fallbackMonday).Date;
        var rangeEnd = (hasExplicitRange ? _activeRankedList.BroadcastEndDate!.Value : fallbackMonday.AddDays(6)).Date;
        if (rangeEnd < rangeStart) (rangeStart, rangeEnd) = (rangeEnd, rangeStart);
        var count = ReloadListPositionsForDateRange(rangeStart, rangeEnd, CurrentStation, false, _activeRankedList.ChartName);
        RankingStatusText.Text = $"{count} geplande positie(s) van {_activeRankedList.ChartName} ververst voor {rangeStart:dd/MM/yyyy} t.e.m. {rangeEnd:dd/MM/yyyy}. Andere playlistitems zijn behouden.";
    }

    int ReloadWeeklyListPositionsForWeek(DateTime anyDateInWeek, string station, bool updateStatus, string? onlyListFamily = null)
    {
        var isoYear = ISOWeek.GetYear(anyDateInWeek);
        var isoWeek = ISOWeek.GetWeekOfYear(anyDateInWeek);
        var monday = ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Monday).Date;
        var sunday = monday.AddDays(6);
        var reloaded = ReloadListPositionsForDateRange(monday, sunday, station, false, onlyListFamily);
        if (updateStatus)
            StatusText.Text = $"{reloaded} lijstpositie(s) opnieuw ingeladen voor week {isoWeek:00}/{isoYear} ({station}). Andere playlistitems zijn niet opnieuw gepland.";
        return reloaded;
    }

    int ReloadListPositionsForDateRange(DateTime start, DateTime end, string station, bool updateStatus, string? onlyListFamily = null)
    {
        SaveActiveStationPlanningContext();
        start = start.Date;
        end = end.Date;
        if (end < start) (start, end) = (end, start);
        var reloaded = 0;

        bool InRange(DateTime date) => date.Date >= start && date.Date <= end;
        bool Wanted(PlaylistItem item) => IsReloadableListPosition(item)
            && (string.IsNullOrWhiteSpace(onlyListFamily) || item.ListName.Equals(onlyListFamily, StringComparison.OrdinalIgnoreCase));

        var visibleDayIsInScope = InRange(PlanningDate.Date) && _hours.Any(x => StationNamesEqual(x.Station, station));
        foreach (var pair in _periodPlans.Where(x => InRange(x.Key) && (!visibleDayIsInScope || x.Key.Date != PlanningDate.Date)).ToList())
        {
            foreach (var hour in pair.Value.Where(x => StationNamesEqual(x.Station, station)))
            {
                foreach (var item in hour.Items.Where(Wanted).OrderBy(x => x.Start).ToList())
                {
                    if (!hour.Items.Contains(item)) continue;
                    ReplaceListPositionInHour(hour, item, false);
                    reloaded++;
                }
            }
        }

        // Het zichtbare dagobject kan nog nieuwer zijn dan de opgeslagen periodecache.
        if (visibleDayIsInScope)
        {
            foreach (var hour in _hours.Where(x => StationNamesEqual(x.Station, station)))
            {
                foreach (var item in hour.Items.Where(Wanted).OrderBy(x => x.Start).ToList())
                {
                    if (!hour.Items.Contains(item)) continue;
                    ReplaceListPositionInHour(hour, item, false);
                    reloaded++;
                }
            }
            _periodPlans[PlanningDate.Date] = _hours.Where(x => StationNamesEqual(x.Station, station)).Select(CloneHour).ToList();
        }

        SaveActiveStationPlanningContext();
        PlaylistGrid.Items.Refresh();
        DjPlaylistGrid.Items.Refresh();
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
        if (updateStatus)
            StatusText.Text = $"{reloaded} lijstpositie(s) opnieuw ingeladen voor {start:dd/MM/yyyy} t.e.m. {end:dd/MM/yyyy} ({station}). Andere playlistitems zijn niet opnieuw gepland.";
        return reloaded;
    }

    sealed class RankingSearchSnapshotV1433
    {
        public required IReadOnlyList<Song> Songs { get; init; }
        public Dictionary<string, List<Song>> ArtistTitle { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<Song>> Title { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<Song>> Tokens { get; } = new(StringComparer.Ordinal);

        static void Add(Dictionary<string, List<Song>> index, string key, Song song)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            if (!index.TryGetValue(key, out var rows)) index[key] = rows = new List<Song>();
            if (!rows.Contains(song)) rows.Add(song);
        }

        public List<Song> GetPool(RankedListEntry entry)
        {
            var artist = NormalizeRankingText(entry.Artist);
            var title = NormalizeRankingText(entry.Title);
            if (ArtistTitle.TryGetValue($"{artist}|{title}", out var exact) && exact.Count > 0) return exact.ToList();

            var pool = new HashSet<Song>();
            if (Title.TryGetValue(title, out var titleExact)) foreach (var song in titleExact) pool.Add(song);
            foreach (var token in TokenSet(title).Where(x => x.Length >= 2))
                if (Tokens.TryGetValue(token, out var rows)) foreach (var song in rows) pool.Add(song);
            if (pool.Count < 3)
                foreach (var token in TokenSet(artist).Where(x => x.Length >= 2))
                    if (Tokens.TryGetValue(token, out var rows)) foreach (var song in rows) pool.Add(song);
            return pool.Count == 0 ? Songs.ToList() : pool.Take(5000).ToList();
        }

        public void AddSong(Song song)
        {
            var artist = NormalizeRankingText(song.Artist);
            var title = NormalizeRankingText(song.Title);
            Add(ArtistTitle, $"{artist}|{title}", song);
            Add(Title, title, song);
            foreach (var token in TokenSet(NormalizeRankingText($"{song.Artist} {song.Title}")).Where(x => x.Length >= 2))
                Add(Tokens, token, song);
        }
    }

    static RankingSearchSnapshotV1433 BuildRankingSearchSnapshotV1433(IReadOnlyList<Song> songs)
    {
        var index = new RankingSearchSnapshotV1433 { Songs = songs };
        foreach (var song in songs) index.AddSong(song);
        return index;
    }
}

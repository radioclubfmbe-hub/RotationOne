using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    bool _refreshingJingleFolderTree;

    void InitializeJingleFolderBrowserV1458()
    {
        RefreshJingleFolderTree();
        ApplyJingleFolderFilter();
    }

    void RefreshJingleFolderTree()
    {
        if (JingleFolderTree is null) return;

        var selectedPath = (JingleFolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString();
        _refreshingJingleFolderTree = true;
        JingleFolderTree.Items.Clear();

        var allCount = _songs.Count(x => x.Active && IsJinglePlannerItemType(x.ItemType));
        JingleFolderTree.Items.Add(new TreeViewItem
        {
            Header = $"Alle imaging ({allCount})",
            Tag = "*",
            IsExpanded = true
        });

        var byId = _folders.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
        var children = _folders.Where(x => x.ParentId.HasValue)
            .GroupBy(x => x.ParentId!.Value)
            .ToDictionary(x => x.Key, x => x.OrderBy(y => y.Name, StringComparer.OrdinalIgnoreCase).ToList());
        var roots = _folders.Where(x => !x.ParentId.HasValue || !byId.ContainsKey(x.ParentId.Value))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        TreeViewItem Node(FolderInfo folder)
        {
            var path = string.IsNullOrWhiteSpace(folder.FullPath) ? folder.Name : folder.FullPath;
            var count = _databaseFolderIndex.TryGetValue(path, out var indexed)
                ? indexed.Count(x => x.Active && IsJinglePlannerItemType(x.ItemType))
                : _songs.Count(x => x.Active && IsJinglePlannerItemType(x.ItemType) && SongIsInFolder(x, folder.Id));
            var item = new TreeViewItem { Header = $"{folder.Name} ({count})", Tag = path };
            if (children.TryGetValue(folder.Id, out var childFolders))
                foreach (var child in childFolders) item.Items.Add(Node(child));
            return item;
        }

        foreach (var root in roots) JingleFolderTree.Items.Add(Node(root));
        if (roots.Count == 0)
        {
            foreach (var folder in _folders.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                var count = _songs.Count(x => x.Active && IsJinglePlannerItemType(x.ItemType) && SongIsInFolder(x, folder.Id));
                JingleFolderTree.Items.Add(new TreeViewItem { Header = $"{folder.Name} ({count})", Tag = folder.FullPath });
            }
        }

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
        var selected = FindItem(JingleFolderTree, wanted) ?? FindItem(JingleFolderTree, "*");
        if (selected is not null) selected.IsSelected = true;
        _refreshingJingleFolderTree = false;
    }

    void JingleFolderTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_refreshingJingleFolderTree) return;
        ApplyJingleFolderFilter();
    }

    void JingleFolderSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        => ApplyJingleFolderFilter();

    void ApplyJingleFolderFilter()
    {
        if (JingleFolderSongsList is null || JingleFolderTree is null || JingleFolderSearchBox is null) return;

        var folderPath = (JingleFolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "*";
        var query = JingleFolderSearchBox.Text.Trim();

        IEnumerable<Song> rows;
        if (folderPath == "*")
            rows = _songs;
        else if (_databaseFolderIndex.TryGetValue(folderPath.Trim(), out var indexed))
            rows = indexed;
        else
        {
            var folder = _folders.FirstOrDefault(x => string.Equals(x.FullPath, folderPath, StringComparison.OrdinalIgnoreCase));
            rows = folder is null ? Array.Empty<Song>() : _songs.Where(x => SongIsInFolder(x, folder.Id));
        }

        rows = rows.Where(x => x.Active && IsJinglePlannerItemType(x.ItemType));
        if (!string.IsNullOrWhiteSpace(query))
        {
            rows = rows.Where(x =>
                x.Artist.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.ItemType.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.AllFolders.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var list = rows
            .OrderBy(x => x.ItemType, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Artist, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        JingleFolderSongsList.ItemsSource = list;
        JingleFolderTitle.Text = folderPath == "*"
            ? $"Imagingbibliotheek ({list.Count})"
            : $"{folderPath} ({list.Count})";
    }

    TemplateReferenceChoice JingleChoiceFromSong(Song song)
        => new()
        {
            Type = string.IsNullOrWhiteSpace(song.ItemType) ? "Jingle" : song.ItemType,
            Value = song.Id < 0 ? $"Local-ID {song.Id}" : $"Item-ID {song.Id}",
            Display = $"{song.ItemType} • {song.Artist} – {song.Title} • {song.AllFolders} [ID {song.Id}]",
            SearchText = $"{song.Artist} {song.Title} {song.AllFolders} {song.Id} {song.ItemType}"
        };

    int AddJingleSongsToSelection(IEnumerable<Song> songs)
    {
        var added = 0;
        foreach (var song in songs.Where(x => x.Active && IsJinglePlannerItemType(x.ItemType)))
        {
            var choice = JingleChoiceFromSong(song);
            if (_jingleSelectedChoices.Any(x => x.Value.Equals(choice.Value, StringComparison.OrdinalIgnoreCase))) continue;
            _jingleSelectedChoices.Add(choice);
            added++;
        }
        JingleSelectedReferencesList.ItemsSource = null;
        JingleSelectedReferencesList.ItemsSource = _jingleSelectedChoices;
        return added;
    }

    void AddJingleFolderSelection_Click(object sender, RoutedEventArgs e)
    {
        var songs = JingleFolderSongsList.SelectedItems.Cast<Song>().ToList();
        if (songs.Count == 0 && JingleFolderSongsList.SelectedItem is Song single) songs.Add(single);
        if (songs.Count == 0)
        {
            JingleHelpText.Text = "Selecteer eerst één of meerdere jingles in de gekozen bibliotheekmap.";
            return;
        }

        JingleModeBox.SelectedIndex = 1; // Specifieke jingle
        var added = AddJingleSongsToSelection(songs);
        JingleHelpText.Text = $"{added} imaging-item(s) toegevoegd uit de bibliotheek; totaal {_jingleSelectedChoices.Count} in dit daypart.";
    }

    void JingleFolderSongsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        => AddJingleFolderSelection_Click(sender, e);

    void AddWholeJingleFolder_Click(object sender, RoutedEventArgs e)
    {
        var folderPath = (JingleFolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "*";
        if (folderPath == "*")
        {
            JingleHelpText.Text = "Kies eerst een echte bibliotheekmap. 'Alle imaging' wordt bewust niet in één keer toegevoegd.";
            return;
        }

        var songs = (JingleFolderSongsList.ItemsSource as IEnumerable<Song>)?.ToList() ?? new List<Song>();
        if (songs.Count == 0)
        {
            JingleHelpText.Text = "Deze map bevat geen actieve Jingle/Sweeper/Promo/Imaging-items.";
            return;
        }

        JingleModeBox.SelectedIndex = 1; // vaste selectiepool
        var added = AddJingleSongsToSelection(songs);
        JingleHelpText.Text = $"Hele map toegevoegd: {folderPath} • {added} nieuw, totaal {_jingleSelectedChoices.Count} imaging-items.";
    }

    void UseJingleFolderRandom_Click(object sender, RoutedEventArgs e)
    {
        var folderPath = (JingleFolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "*";
        if (folderPath == "*")
        {
            JingleHelpText.Text = "Kies eerst één concrete bibliotheekmap voor Willekeurig uit map.";
            return;
        }

        var folder = _folders.FirstOrDefault(x => string.Equals(x.FullPath, folderPath, StringComparison.OrdinalIgnoreCase));
        if (folder is null)
        {
            JingleHelpText.Text = $"Map niet gevonden: {folderPath}";
            return;
        }

        var eligible = _songs.Count(x => x.Active && IsJinglePlannerItemType(x.ItemType) && SongIsInFolder(x, folder.Id));
        if (eligible == 0)
        {
            JingleHelpText.Text = "Deze map bevat geen actieve Jingle/Sweeper/Promo/Imaging-items.";
            return;
        }

        JingleModeBox.SelectedIndex = 2; // Willekeurig uit map
        _jingleSelectedChoices.Clear();
        JingleSelectedReferencesList.ItemsSource = null;
        JingleSelectedReferencesList.ItemsSource = _jingleSelectedChoices;
        JingleReferenceSearchBox.Text = $"Map-ID {folder.Id} • {folderPath}";
        JingleHelpText.Text = $"Willekeurige imagingmap gekozen: {folderPath} ({eligible} geldige items). Sla nu het daypartprofiel op.";
    }

    void SelectJingleFolderFromReference(string? reference)
    {
        if (JingleFolderTree is null || string.IsNullOrWhiteSpace(reference)) return;
        var id = ParseFolderId(reference);
        var folder = id.HasValue ? _folders.FirstOrDefault(x => x.Id == id.Value) : null;
        var path = folder?.FullPath;
        if (string.IsNullOrWhiteSpace(path)) return;

        TreeViewItem? Find(ItemsControl parent)
        {
            foreach (var raw in parent.Items)
            {
                if (raw is not TreeViewItem item) continue;
                if (string.Equals(item.Tag?.ToString(), path, StringComparison.OrdinalIgnoreCase)) return item;
                var nested = Find(item);
                if (nested is not null) return nested;
            }
            return null;
        }

        var node = Find(JingleFolderTree);
        if (node is null) return;
        node.IsSelected = true;
        node.BringIntoView();
    }
}

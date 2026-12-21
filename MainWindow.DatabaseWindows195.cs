using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly List<DatabaseFolderWindow195> _databaseFolderWindows195 = new();

    void OpenCurrentDatabaseFolderWindow195_Click(object sender, RoutedEventArgs e)
    {
        var folderTag = (FolderTree.SelectedItem as TreeViewItem)?.Tag?.ToString() ?? "*";
        var snapshot = ResolveDatabaseFolderSnapshot195(folderTag);
        if (snapshot.Songs.Count == 0 && IsDatabaseVirtualGroupOnly195(folderTag))
        {
            System.Windows.MessageBox.Show(
                "Kies eerst een concrete map of virtuele submap. Een groepskop bevat zelf geen songs.",
                "Mapvenster openen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DatabaseFolderWindow195? window = null;
        window = new DatabaseFolderWindow195(
            snapshot.Title,
            () => ResolveDatabaseFolderSnapshot195(folderTag).Songs,
            ResolveSongAudioPath)
        {
            Owner = this
        };
        window.PreviewStarting += source =>
        {
            StopDetachedDatabasePreviews195(source);
            _databaseAudioPlaying = false;
            StopDatabaseRealtimeCursor(false);
            try { _player.Pause(); } catch { }
        };
        window.OpenInMainDatabaseRequested += FocusSongInMainDatabase195;
        window.ExportRequested += ExportSongsFromDetachedWindow1543;
        window.Closed += (_, _) =>
        {
            if (window is not null) _databaseFolderWindows195.Remove(window);
        };
        _databaseFolderWindows195.Add(window);
        window.Show();
        window.Activate();
    }

    (List<Song> Songs, string Title) ResolveDatabaseFolderSnapshot195(string folder)
    {
        folder ??= "*";
        var virtualSelection = ResolveVirtualDatabaseSelection169(folder, updateUiRank: false);
        if (virtualSelection is not null)
            return (virtualSelection.Songs.ToList(), virtualSelection.Title);
        if (folder == "*") return (_songs.ToList(), "Alle songs");
        if (folder == "__HOOKS__") return (_songs.Where(x => x.HasHook).ToList(), "HOOKS");
        if (IsDatabaseVirtualGroupOnly195(folder)) return (new List<Song>(), "Virtuele mapgroep");
        if (_databaseFolderIndex.TryGetValue(folder.Trim(), out var indexed)) return (indexed.ToList(), folder.Trim());
        return (new List<Song>(), string.IsNullOrWhiteSpace(folder) ? "Database-map" : folder);
    }

    static bool IsDatabaseVirtualGroupOnly195(string folder) =>
        folder.StartsWith("@vgroup|", StringComparison.OrdinalIgnoreCase) ||
        folder.StartsWith("@virtual-root-", StringComparison.OrdinalIgnoreCase) ||
        folder.StartsWith("@chart-family|", StringComparison.OrdinalIgnoreCase);

    void StopDetachedDatabasePreviews195(DatabaseFolderWindow195? except = null)
    {
        foreach (var window in _databaseFolderWindows195.ToList())
        {
            if (ReferenceEquals(window, except)) continue;
            try { window.StopPreview(); } catch { }
        }
    }

    void DatabasePreviewToggle195_Click(object sender, RoutedEventArgs e)
    {
        if (_databaseAudioPlaying) PauseSelectedSong_Click(sender, e);
        else PlaySelectedSong_Click(sender, e);
    }

    void FocusSongInMainDatabase195(Song song)
    {
        if (song is null) return;
        try
        {
            DatabaseTab.IsSelected = true;
            if (NavDatabase184 is not null) NavDatabase184.IsChecked = true;
            DatabaseSearchBox.Text = "";
            if (FolderTree.Items.Count > 0 && FolderTree.Items[0] is TreeViewItem allSongs)
                allSongs.IsSelected = true;
            ApplyDatabaseFilter();
            DatabaseSongsGrid.SelectedItem = song;
            DatabaseSongsGrid.ScrollIntoView(song);
            DatabaseSongsGrid.Focus();
            StatusText.Text = $"Geopend vanuit mapvenster: {song.Display}.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Song kon niet in de hoofddatabase worden geopend: " + ex.Message;
        }
    }
}

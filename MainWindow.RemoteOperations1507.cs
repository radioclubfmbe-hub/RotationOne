using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Xml.Linq;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WpfMessageBox = System.Windows.MessageBox;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    string SafeRemoteLibrarySubfolder1507(string folderPath)
    {
        var raw = string.IsNullOrWhiteSpace(folderPath) ? "Library" : folderPath;
        raw = raw.Replace("Lokale bibliotheek", "Library", StringComparison.OrdinalIgnoreCase)
                 .Replace(" / ", "\\")
                 .Replace('/', '\\');
        var parts = raw.Split('\\', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x =>
            {
                var value = x;
                foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
                return value.Replace("..", "_");
            })
            .Where(x => !string.IsNullOrWhiteSpace(x));
        var result = string.Join("\\", parts);
        return string.IsNullOrWhiteSpace(result) ? "Library" : result;
    }

    async void UploadAdvertTpiToServer1507_Click(object sender, RoutedEventArgs e)
        => await UploadTrafficFilesToServer1507("Advert");

    async void UploadRegionalTpiToServer1507_Click(object sender, RoutedEventArgs e)
        => await UploadTrafficFilesToServer1507("Regional");

    async Task UploadTrafficFilesToServer1507(string kind)
    {
        if (!RemoteClientService1505.IsRemoteSession)
        {
            WpfMessageBox.Show("Deze knop is bedoeld voor een Rotation One Server-sessie. Lokaal kun je de bestaande mapknoppen blijven gebruiken.");
            return;
        }
        if (RemoteClientService1505.IsReadOnly)
        {
            WpfMessageBox.Show("Het centrale project is alleen-lezen. Meld aan als editor om traffic te uploaden.");
            return;
        }
        if (IsGlobalStationName(CurrentStation))
        {
            WpfMessageBox.Show("Kies eerst één concreet station.");
            return;
        }

        var dlg = new WpfOpenFileDialog
        {
            Filter = "mAirList TPI (*.tpi)|*.tpi|Alle bestanden|*.*",
            Multiselect = true,
            Title = kind == "Advert" ? "Advertentie-TPI's naar Rotation One Server uploaden" : "Regional TPI's naar Rotation One Server uploaden"
        };
        if (dlg.ShowDialog() != true) return;

        var ok = 0;
        var failed = new List<string>();
        foreach (var file in dlg.FileNames)
        {
            try
            {
                StatusText.Text = $"{kind} TPI uploaden: {ok + failed.Count + 1}/{dlg.FileNames.Length} • {Path.GetFileName(file)}";
                await Dispatcher.Yield(DispatcherPriority.Background);
                await RemoteClientService1505.UploadTrafficFileAsync(file, CurrentStation, kind);
                ok++;
            }
            catch (Exception ex) { failed.Add(Path.GetFileName(file) + ": " + ex.Message); }
        }

        if (kind == "Advert") AdvertFolderEdit.Text = $"SERVER: {RemoteClientService1505.ServerTrafficRoot}\\Advert\\{CurrentStation}";
        else RegionalFolderEdit.Text = $"SERVER: {RemoteClientService1505.ServerTrafficRoot}\\Regional\\{CurrentStation}";

        StatusText.Text = failed.Count == 0
            ? $"{ok} {kind}-TPI-bestand(en) centraal opgeslagen op Rotation One Server. Klik nu op inlezen + playlists bijwerken."
            : $"{ok} TPI-bestand(en) geüpload, {failed.Count} mislukt. Eerste fout: {failed[0]}";
    }

    async void RefreshServerUsers1507_Click(object sender, RoutedEventArgs e)
    {
        if (!RemoteClientService1505.IsRemoteSession)
        {
            LoadUsersAndPermissions();
            StatusText.Text = "Lokale gebruikers opnieuw geladen.";
            return;
        }
        try
        {
            var rows = await RemoteClientService1505.GetServerUsersAsync();
            _users.Clear();
            foreach (var row in rows) _users.Add(row);
            UsersGrid.Items.Refresh();
            StatusText.Text = $"{rows.Count} centrale servergebruiker(s) opnieuw geladen. Wijzigingen gelden meteen op alle clients bij hun volgende aanmelding.";
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show(ex.Message, "Servergebruikers", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    string EnsureRemoteServerAudioForExport1507(Song? song, List<string>? warnings = null)
    {
        if (song is null || !RemoteClientService1505.IsRemoteSession) return "";
        if (!string.IsNullOrWhiteSpace(song.ServerFileName)) return song.ServerFileName;
        var local = ResolveSongAudioPath(song);
        if (string.IsNullOrWhiteSpace(local) || !File.Exists(local))
        {
            warnings?.Add($"Geen serveraudio voor {song.Display}. Open Media Check of upload het audiobestand opnieuw.");
            return "";
        }
        try
        {
            var server = RemoteClientService1505.UploadAudioFileAsync(local, SafeRemoteLibrarySubfolder1507(song.Category)).GetAwaiter().GetResult();
            song.ServerFileName = server;
            song.ServerPathResolutionInfo = "Uploaded tijdens remote export 1.5.11";
            return server;
        }
        catch (Exception ex)
        {
            warnings?.Add($"Audio-upload tijdens export mislukt voor {song.Display}: {ex.Message}");
            return "";
        }
    }

    string ResolveExportAudioPath1507(Song? song, PlaylistItem item, List<string>? warnings = null)
    {
        if (RemoteClientService1505.IsRemoteSession)
        {
            var server = EnsureRemoteServerAudioForExport1507(song, warnings);
            if (!string.IsNullOrWhiteSpace(server)) return server;
            if (!string.IsNullOrWhiteSpace(item.FileName) && item.FileName.StartsWith("SERVER:", StringComparison.OrdinalIgnoreCase))
                return item.FileName[7..].Trim();
        }

        var local = ResolveSongAudioPath(song);
        if (string.IsNullOrWhiteSpace(local)) local = song?.FileName;
        if (string.IsNullOrWhiteSpace(local)) local = item.FileName;
        return local ?? "";
    }

    string MapExportPathForRemote1507(string path)
    {
        if (!RemoteClientService1505.IsRemoteSession) return path;
        var mapped = RemoteClientService1505.MapLocalExportPathToServer(path);
        return RemoteClientService1505.MapServerPathToPlayoutPath(mapped);
    }

    string ResolveRemoteServerMediaPath1507(string path, List<string>? warnings = null)
    {
        if (!RemoteClientService1505.IsRemoteSession || string.IsNullOrWhiteSpace(path)) return path;
        try
        {
            var check = RemoteClientService1505.CheckMediaPathsAsync(new[] { path }, false).GetAwaiter().GetResult();
            var row = check.Results.FirstOrDefault();
            if (row is not null && row.Found && !string.IsNullOrWhiteSpace(row.ResolvedPath)) return row.ResolvedPath;
            warnings?.Add($"Serveraudio niet gevonden: {path}" + (row is null ? "" : $" ({row.Status}: {row.Detail})"));
        }
        catch (Exception ex) { warnings?.Add($"Servercontrole voor audio mislukt: {path} • {ex.Message}"); }
        return path;
    }

    bool SyncRemoteMmdSidecar1507(Song song, string serverAudioPath, List<string> warnings)
    {
        if (!RemoteClientService1505.IsRemoteSession || string.IsNullOrWhiteSpace(serverAudioPath)) return false;
        try
        {
            var cacheAudio = ResolveAuditionAudioPath1505(song);
            if (string.IsNullOrWhiteSpace(cacheAudio) || !File.Exists(cacheAudio))
            {
                warnings.Add($"MMD-serverpublicatie overgeslagen voor {song.Display}: audio kon niet naar de clientcache worden gehaald.");
                return false;
            }
            var snapshot = SnapshotSongForMmd(song);
            var result = MairListMmdService.WriteOrUpdate(snapshot, cacheAudio);
            if (!result.Success || !File.Exists(result.MmdPath))
            {
                warnings.Add($"MMD kon niet worden opgebouwd voor {song.Display}: {result.Message}");
                return false;
            }

            // De MMD wordt lokaal opgebouwd, maar mAirList op de server moet het echte
            // serverpad zien in <Filename>. Pas dat veld aan vóór de sidecar-upload.
            try
            {
                var doc = XDocument.Load(result.MmdPath);
                var filename = doc.Descendants().FirstOrDefault(x => x.Name.LocalName.Equals("Filename", StringComparison.OrdinalIgnoreCase)
                                                                  || x.Name.LocalName.Equals("FileName", StringComparison.OrdinalIgnoreCase));
                if (filename is not null) filename.Value = serverAudioPath;
                doc.Save(result.MmdPath);
            }
            catch (Exception ex) { warnings.Add($"MMD Filename kon niet naar serverpad worden aangepast voor {song.Display}: {ex.Message}"); }

            RemoteClientService1505.UploadSidecarMmdAsync(serverAudioPath, result.MmdPath).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            warnings.Add($"MMD-serverpublicatie mislukt voor {song.Display}: {ex.Message}");
            return false;
        }
    }

    async Task<int> PublishRemoteExport1507Async()
    {
        if (!RemoteClientService1505.IsRemoteSession) return 0;
        StatusText.Text = $"Exportbestanden worden gepubliceerd naar Rotation One Server: {RemoteClientService1505.ServerExportRoot}";
        return await RemoteClientService1505.PublishExportTreeAsync(GetMairListExportRoot());
    }

    void AutoCommitRemotePlanning1507(string reason)
    {
        if (!RemoteClientService1505.IsRemoteSession || RemoteClientService1505.IsReadOnly || string.IsNullOrWhiteSpace(_currentProjectPath)) return;
        try
        {
            SaveProjectToPath(_currentProjectPath, false);
            StatusText.Text = string.IsNullOrWhiteSpace(reason) ? StatusText.Text : StatusText.Text + $" • achtergrondsync ingepland ({reason})";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Planning is gemaakt, maar lokale autosave/sync kon niet worden ingepland: {ex.Message}";
        }
    }
}

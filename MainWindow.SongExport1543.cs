using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WinForms = System.Windows.Forms;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

/// <summary>
/// 1.5.43 – exporteer één of meerdere database-songs naar een map op de pc waarop de client draait.
/// In een remote sessie wordt de audio rechtstreeks via RotationOne.Server gedownload; de client
/// hoeft dus geen toegang te hebben tot de fysieke muziekschijf van de server.
/// </summary>
public partial class MainWindow
{
    async void ExportSelectedSongsToFolder1543_Click(object sender, RoutedEventArgs e)
        => await ExportSongsToFolder1543Async(GetSelectedDatabaseSongs());

    void ExportSongsFromDetachedWindow1543(IReadOnlyList<Song> songs)
        => _ = ExportSongsToFolder1543Async(songs);

    async Task ExportSongsToFolder1543Async(IReadOnlyList<Song> songs)
    {
        var selected = songs?.Where(x => x is not null).Distinct().ToList() ?? new List<Song>();
        if (selected.Count == 0)
        {
            WpfMessageBox.Show("Selecteer eerst één of meerdere songs.", "Songs exporteren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var initial = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (string.IsNullOrWhiteSpace(initial) || !Directory.Exists(initial))
            initial = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        using var dlg = new WinForms.FolderBrowserDialog
        {
            Description = selected.Count == 1
                ? "Kies de map op DIT toestel waarnaar de geselecteerde song moet worden geëxporteerd."
                : $"Kies de map op DIT toestel waarnaar de {selected.Count} geselecteerde songs moeten worden geëxporteerd.",
            SelectedPath = Directory.Exists(initial) ? initial : "",
            ShowNewFolderButton = true,
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath)) return;

        Directory.CreateDirectory(dlg.SelectedPath);
        var ok = 0;
        var errors = new List<string>();

        for (var i = 0; i < selected.Count; i++)
        {
            var song = selected[i];
            try
            {
                StatusText.Text = $"Song exporteren {i + 1}/{selected.Count} • {song.Display}";
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);

                var targetName = SuggestedSongExportFileName1543(song);
                var targetPath = UniqueSongExportPath1543(dlg.SelectedPath, targetName);

                var local = ResolveSongAudioPath(song);
                var useLocal = !string.IsNullOrWhiteSpace(local) && File.Exists(local)
                    && (!RemoteClientService1505.IsRemoteSession || LocalProfileService1510.Current.PreferLocalAudioWhenAvailable);

                if (useLocal)
                {
                    await CopyFileAsync1543(local, targetPath);
                }
                else if (RemoteClientService1505.IsRemoteSession)
                {
                    var serverPath = RemoteServerSongPath1505(song);
                    if (string.IsNullOrWhiteSpace(serverPath))
                        throw new FileNotFoundException("Bij deze song is geen serverpad bekend.");
                    await RemoteClientService1505.DownloadAudioToFile1543Async(serverPath, targetPath);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(local) || !File.Exists(local))
                        throw new FileNotFoundException("Het audiobestand is op dit toestel niet bereikbaar.", local);
                    await CopyFileAsync1543(local, targetPath);
                }
                ok++;
            }
            catch (Exception ex)
            {
                errors.Add($"{song.Display}: {ex.Message}");
            }
        }

        StatusText.Text = errors.Count == 0
            ? $"{ok} song(s) geëxporteerd naar {dlg.SelectedPath}."
            : $"{ok} song(s) geëxporteerd, {errors.Count} mislukt. Eerste fout: {errors[0]}";

        if (errors.Count > 0)
        {
            var detail = string.Join("\n", errors.Take(8));
            if (errors.Count > 8) detail += $"\n… en nog {errors.Count - 8} fout(en).";
            WpfMessageBox.Show($"{ok} song(s) succesvol geëxporteerd.\n{errors.Count} song(s) konden niet worden geëxporteerd.\n\n{detail}",
                "Songs exporteren", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    static async Task CopyFileAsync1543(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        const int buffer = 1024 * 256;
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, buffer, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await input.CopyToAsync(output, buffer);
    }

    string SuggestedSongExportFileName1543(Song song)
    {
        var candidates = new[]
        {
            RemoteClientService1505.IsRemoteSession ? RemoteServerSongPath1505(song) : "",
            ResolveSongAudioPath(song),
            song.FileName,
            song.LocalFileName,
            song.ManualLocalFileName,
            song.ServerFileName
        };

        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var name = Path.GetFileName(candidate.Trim().Trim('"'));
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(Path.GetExtension(name)))
                return SafeSongExportFileName1543(name);
        }

        var fallback = string.Join(" - ", new[] { song.Artist, song.Title }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (string.IsNullOrWhiteSpace(fallback)) fallback = "Rotation One song";
        return SafeSongExportFileName1543(fallback + ".mp3");
    }

    static string SafeSongExportFileName1543(string name)
    {
        var safe = name;
        foreach (var c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
        safe = safe.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(safe) ? "Rotation One song.mp3" : safe;
    }

    static string UniqueSongExportPath1543(string folder, string fileName)
    {
        var candidate = Path.Combine(folder, fileName);
        if (!File.Exists(candidate)) return candidate;
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (var i = 2; i < 10000; i++)
        {
            candidate = Path.Combine(folder, $"{stem} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
        return Path.Combine(folder, $"{stem} ({Guid.NewGuid():N}){ext}");
    }
}

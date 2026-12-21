using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Data;
using Microsoft.Win32;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class ServerMediaStorageWindow1506 : Window
{
    readonly List<Song> _songs;
    readonly ObservableCollection<ServerAudioPathMapping1506> _mappings = new();
    readonly ObservableCollection<ServerMediaCheckRow1506> _rows = new();
    ICollectionView? _rowsView;
    bool _busy;

    public bool ChangesApplied { get; private set; }

    public ServerMediaStorageWindow1506(IEnumerable<Song> songs)
    {
        InitializeComponent();
        _songs = songs.ToList();
        MappingsGrid.ItemsSource = _mappings;
        ResultsGrid.ItemsSource = _rows;
        _rowsView = CollectionViewSource.GetDefaultView(_rows);
        Loaded += async (_, _) => await LoadConfigurationAsync();
    }

    async Task LoadConfigurationAsync()
    {
        if (!RemoteClientService1505.IsRemoteSession)
        {
            StatusText.Text = "Media Check voor serveropslag is beschikbaar wanneer Rotation One via RotationOne.Server is aangemeld.";
            RunCheckButton.IsEnabled = false;
            return;
        }

        try
        {
            SetBusy(true, "Server-media-instellingen laden…");
            var cfg = await RemoteClientService1505.GetMediaConfigurationAsync();
            AudioRootsBox.Text = string.Join(Environment.NewLine, cfg.AllowedAudioRoots ?? new List<string>());
            FileNameRecoveryCheck.IsChecked = cfg.FileNameRecoveryEnabled;
            _mappings.Clear();
            foreach (var mapping in cfg.PathMappings ?? new List<ServerAudioPathMapping1506>()) _mappings.Add(mapping);
            StatusText.Text = $"Instellingen geladen van {RemoteClientService1505.ServerAddress}.";
        }
        catch (Exception ex) { StatusText.Text = "Laden mislukt: " + ex.Message; }
        finally { SetBusy(false); }
    }

    async void ReloadConfig_Click(object sender, RoutedEventArgs e) => await LoadConfigurationAsync();

    async void SaveConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true, "Server-media-instellingen opslaan…");
            var cfg = BuildConfiguration();
            await RemoteClientService1505.SaveMediaConfigurationAsync(cfg);
            StatusText.Text = "Server-media-instellingen opgeslagen. Mappingbestemmingen zijn automatisch als toegestane audioroot opgenomen.";
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Server muziekopslag", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { SetBusy(false); }
    }

    ServerMediaConfiguration1506 BuildConfiguration()
    {
        var roots = AudioRootsBox.Text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ServerMediaConfiguration1506
        {
            AllowedAudioRoots = roots,
            PathMappings = _mappings.Where(x => !string.IsNullOrWhiteSpace(x.SourceRoot) && !string.IsNullOrWhiteSpace(x.ServerRoot)).ToList(),
            FileNameRecoveryEnabled = FileNameRecoveryCheck.IsChecked == true
        };
    }

    void AddAudioRoot_Click(object sender, RoutedEventArgs e)
    {
        var lines = AudioRootsBox.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var example = @"D:\Muziek";
        if (!lines.Contains(example, StringComparer.OrdinalIgnoreCase)) lines.Add(example);
        AudioRootsBox.Text = string.Join(Environment.NewLine, lines);
        AudioRootsBox.Focus();
        AudioRootsBox.CaretIndex = AudioRootsBox.Text.Length;
        StatusText.Text = "Vul hier het pad in zoals het op de SERVER bestaat. Een mapkiezer op een externe client zou anders per ongeluk een clientpad kiezen.";
    }

    void RemoveAudioRoot_Click(object sender, RoutedEventArgs e)
    {
        var lines = AudioRootsBox.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (lines.Count == 0) return;
        // Een TextBox kent geen regelselectie als lijst; verwijder daarom de regel waarin de cursor staat.
        var before = AudioRootsBox.Text[..Math.Clamp(AudioRootsBox.CaretIndex, 0, AudioRootsBox.Text.Length)];
        var lineIndex = before.Count(c => c == '\n');
        if (lineIndex >= 0 && lineIndex < lines.Count) lines.RemoveAt(lineIndex);
        AudioRootsBox.Text = string.Join(Environment.NewLine, lines);
    }

    void AddMapping_Click(object sender, RoutedEventArgs e)
        => _mappings.Add(new ServerAudioPathMapping1506 { Enabled = true, SourceRoot = @"G:\Muziek", ServerRoot = @"D:\Muziek", Description = "Oud pad naar server" });

    void RemoveMapping_Click(object sender, RoutedEventArgs e)
    {
        if (MappingsGrid.SelectedItem is ServerAudioPathMapping1506 row) _mappings.Remove(row);
    }

    async void RebuildIndex_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy(true, "Server scant alle ingestelde audiomappen…");
            var result = await RemoteClientService1505.RebuildMediaIndexAsync();
            StatusText.Text = "Media-index opnieuw opgebouwd: " + result;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Media-index", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { SetBusy(false); }
    }

    static string CandidatePath(Song song)
    {
        if (!string.IsNullOrWhiteSpace(song.ServerFileName)) return song.ServerFileName;
        if (!string.IsNullOrWhiteSpace(song.FileName)) return song.FileName;
        if (!string.IsNullOrWhiteSpace(song.ManualLocalFileName)) return song.ManualLocalFileName;
        return song.LocalFileName ?? "";
    }

    async void RunMediaCheck_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        try
        {
            SetBusy(true, "Volledige Media Check voorbereiden…");
            var candidates = _songs
                .Select(song => (Song: song, Path: CandidatePath(song)))
                .Where(x => !string.IsNullOrWhiteSpace(x.Path))
                .ToList();

            if (candidates.Count == 0)
            {
                SummaryText.Text = "Geen songs met een audiopad gevonden.";
                return;
            }

            StatusText.Text = $"{candidates.Count:N0} items worden op RotationOne.Server gecontroleerd. Bij de eerste indexbouw kan dit even zwaar op de server zijn.";
            var response = await RemoteClientService1505.CheckMediaPathsAsync(
                candidates.Select(x => x.Path),
                RebuildBeforeCheckCheck.IsChecked == true);

            _rows.Clear();
            var count = Math.Min(candidates.Count, response.Results.Count);
            for (var i = 0; i < count; i++)
            {
                var src = candidates[i];
                var result = response.Results[i];
                var row = new ServerMediaCheckRow1506
                {
                    Song = src.Song,
                    SourcePath = src.Path,
                    ResolvedPath = result.ResolvedPath ?? "",
                    Status = result.Status ?? "",
                    Detail = result.Detail ?? "",
                    Found = result.Found,
                    Matches = result.Matches
                };
                _rows.Add(row);

                if (ApplyFoundPathsCheck.IsChecked == true && row.Found && !string.IsNullOrWhiteSpace(row.ResolvedPath))
                {
                    src.Song.ServerFileName = row.ResolvedPath;
                    src.Song.ServerPathResolutionInfo = $"{row.Status}: {row.Detail}";
                    ChangesApplied = true;
                }
                else if (!row.Found)
                {
                    src.Song.ServerPathResolutionInfo = $"{row.Status}: {row.Detail}";
                    ChangesApplied = true;
                }
            }

            _rowsView?.Refresh();
            SummaryText.Text =
                $"{response.Found:N0}/{response.Total:N0} gevonden • exact {response.Exact:N0} • vertaald {response.Mapped:N0} • automatisch teruggevonden {response.Recovered:N0} • dubbelzinnig {response.Ambiguous:N0} • ontbreekt {response.Missing:N0}";
            StatusText.Text = ChangesApplied
                ? "Media Check klaar. Gevonden serverpaden zijn in het geopende project gekoppeld. Sluit dit venster; Rotation One slaat de wijzigingen daarna centraal op."
                : "Media Check klaar. Er zijn nog geen serverpaden aan songs gekoppeld.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Rotation One Media Check", MessageBoxButton.OK, MessageBoxImage.Warning);
            StatusText.Text = "Media Check mislukt: " + ex.Message;
        }
        finally { SetBusy(false); }
    }

    void ShowMissingOnly_Click(object sender, RoutedEventArgs e)
    {
        if (_rowsView is null) return;
        _rowsView.Filter = x => x is ServerMediaCheckRow1506 row && !row.Found;
        _rowsView.Refresh();
    }

    void ShowAll_Click(object sender, RoutedEventArgs e)
    {
        if (_rowsView is null) return;
        _rowsView.Filter = null;
        _rowsView.Refresh();
    }

    void ExportMissing_Click(object sender, RoutedEventArgs e)
    {
        var missing = _rows.Where(x => !x.Found).ToList();
        if (missing.Count == 0)
        {
            MessageBox.Show("Er zijn momenteel geen ontbrekende of dubbelzinnige resultaten om te exporteren.", "Media Check");
            return;
        }

        var dlg = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"RotationOne_MissingMedia_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };
        if (dlg.ShowDialog(this) != true) return;

        static string Csv(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        var sb = new StringBuilder();
        sb.AppendLine("Status;Artiest;Titel;OorspronkelijkPad;Serverpad;Matches;Uitleg");
        foreach (var row in missing)
            sb.AppendLine(string.Join(";", Csv(row.Status), Csv(row.Artist), Csv(row.Title), Csv(row.SourcePath), Csv(row.ResolvedPath), row.Matches, Csv(row.Detail)));
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
        StatusText.Text = "Ontbrekende medialijst geëxporteerd naar " + dlg.FileName;
    }

    void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        RunCheckButton.IsEnabled = !busy && RemoteClientService1505.IsRemoteSession;
        if (!string.IsNullOrWhiteSpace(status)) StatusText.Text = status;
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}

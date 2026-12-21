using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

/// <summary>
/// 1.4.95 – los database-mapvenster. Meerdere instanties mogen tegelijk openstaan.
/// Het venster is bewust read-only: metadata wijzigen blijft in de hoofddatabase gebeuren.
/// </summary>
public sealed class DatabaseFolderWindow195 : Window
{
    readonly Func<List<Song>> _sourceProvider;
    readonly Func<Song, string> _pathResolver;
    readonly MediaPlayer _player = new(); // veilige WPF fallback
    readonly BassAudioPlayer197 _bassPlayer = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly DataGrid _grid = new();
    readonly TextBox _search = new();
    readonly TextBlock _summary = new();
    readonly TextBlock _status = new();
    readonly Slider _position = new() { Minimum = 0, Maximum = 1, IsMoveToPointEnabled = true };
    readonly string _folderTitle;
    List<Song> _allSongs = new();
    string _openedPath = "";
    bool _playing;
    bool _usingBass;
    string _bassFallbackReason = "";
    bool _updatingPosition;

    public event Action<DatabaseFolderWindow195>? PreviewStarting;
    public event Action<Song>? OpenInMainDatabaseRequested;
    public event Action<IReadOnlyList<Song>>? ExportRequested;

    public DatabaseFolderWindow195(string folderTitle, Func<List<Song>> sourceProvider, Func<Song, string> pathResolver)
    {
        _folderTitle = string.IsNullOrWhiteSpace(folderTitle) ? "Database-map" : folderTitle;
        _sourceProvider = sourceProvider;
        _pathResolver = pathResolver;

        Title = $"Rotation One – {_folderTitle}";
        Width = 1180;
        Height = 760;
        MinWidth = 760;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush("#080E19");
        Foreground = Brushes.White;

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 8) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(MakeButton("▶ Beluister", (_, _) => TogglePreview(), "Spatie = afspelen/pauzeren"));
        actions.Children.Add(MakeButton("■ Stop", (_, _) => StopPreview(), "Stop voorbeluistering"));
        actions.Children.Add(MakeButton("Open in Database", (_, _) => OpenSelectedInMain(), "Open deze song in de hoofddatabase"));
        actions.Children.Add(MakeButton("Exporteer selectie", (_, _) => ExportSelection(), "Exporteer één of meerdere geselecteerde songs naar een map op dit toestel"));
        actions.Children.Add(MakeButton("Vernieuwen", (_, _) => RefreshSongs(), "Lees de actuele inhoud van deze map opnieuw"));
        actions.Children.Add(MakeButton("Maximaliseren", (_, _) => ToggleMaximize(), "Maximaliseer of herstel dit mapvenster"));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);

        var titlePanel = new StackPanel();
        titlePanel.Children.Add(new TextBlock { Text = _folderTitle, FontSize = 22, FontWeight = FontWeights.SemiBold });
        _summary.Foreground = Brush("#AFC0D8");
        _summary.Margin = new Thickness(0, 3, 0, 0);
        titlePanel.Children.Add(_summary);
        header.Children.Add(titlePanel);
        root.Children.Add(header);

        var searchRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition());
        var searchLabel = new TextBlock { Text = "Zoeken", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), FontWeight = FontWeights.SemiBold };
        searchRow.Children.Add(searchLabel);
        Grid.SetColumn(_search, 1);
        _search.Background = Brush("#0E192A");
        _search.Foreground = Brushes.White;
        _search.BorderBrush = Brush("#334765");
        _search.Padding = new Thickness(9, 6, 9, 6);
        _search.TextChanged += (_, _) => ApplySearch();
        searchRow.Children.Add(_search);
        Grid.SetRow(searchRow, 1);
        root.Children.Add(searchRow);

        _grid.AutoGenerateColumns = false;
        _grid.IsReadOnly = true;
        _grid.SelectionMode = DataGridSelectionMode.Extended;
        _grid.SelectionUnit = DataGridSelectionUnit.FullRow;
        _grid.CanUserAddRows = false;
        _grid.CanUserDeleteRows = false;
        _grid.EnableRowVirtualization = true;
        _grid.EnableColumnVirtualization = true;
        _grid.Background = Brush("#0B1423");
        _grid.Foreground = Brushes.White;
        _grid.BorderBrush = Brush("#2A3A53");
        _grid.HeadersVisibility = DataGridHeadersVisibility.Column;
        _grid.Columns.Add(new DataGridTextColumn { Header = "Type", Binding = new Binding(nameof(Song.ItemType)), Width = 90 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Artiest", Binding = new Binding(nameof(Song.Artist)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Titel", Binding = new Binding(nameof(Song.Title)), Width = new DataGridLength(1.4, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Categorie", Binding = new Binding(nameof(Song.Category)), Width = 160 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Duur", Binding = new Binding(nameof(Song.DurationText)), Width = 72 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "BPM", Binding = new Binding(nameof(Song.Bpm)), Width = 60 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Energie", Binding = new Binding(nameof(Song.Energy)), Width = 70 });
        _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Actief", Binding = new Binding(nameof(Song.Active)), Width = 58 });
        _grid.MouseDoubleClick += (_, _) => PlaySelected();
        _grid.SelectionChanged += (_, _) => UpdateSelectionStatus();
        _grid.PreviewKeyDown += GridPreviewKeyDown;

        var context = new ContextMenu();
        var play = new MenuItem { Header = "▶ Beluister (spatie)" };
        play.Click += (_, _) => TogglePreview();
        context.Items.Add(play);
        var open = new MenuItem { Header = "Open in hoofddatabase" };
        open.Click += (_, _) => OpenSelectedInMain();
        context.Items.Add(open);
        var export = new MenuItem { Header = "Exporteer geselecteerde song(s) naar map…" };
        export.Click += (_, _) => ExportSelection();
        context.Items.Add(new Separator());
        context.Items.Add(export);
        _grid.ContextMenu = context;

        Grid.SetRow(_grid, 2);
        root.Children.Add(_grid);

        var transport = new Grid { Margin = new Thickness(0, 9, 0, 0) };
        transport.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        transport.ColumnDefinitions.Add(new ColumnDefinition());
        transport.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        _status.Text = "Selecteer een song en druk op spatie om te luisteren.";
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.Foreground = Brush("#B9C7DA");
        _status.Margin = new Thickness(0, 0, 12, 0);
        transport.Children.Add(_status);
        Grid.SetColumn(_position, 1);
        _position.Margin = new Thickness(8, 0, 14, 0);
        _position.VerticalAlignment = VerticalAlignment.Center;
        _position.PreviewMouseLeftButtonUp += (_, _) => SeekFromSlider();
        transport.Children.Add(_position);
        var help = new TextBlock
        {
            Text = "Spatie: play/pauze  •  Dubbelklik: play",
            Foreground = Brush("#7FE8FF"),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetColumn(help, 2);
        transport.Children.Add(help);
        Grid.SetRow(transport, 3);
        root.Children.Add(transport);

        Content = root;

        PreviewKeyDown += WindowPreviewKeyDown;
        _timer.Tick += (_, _) => UpdatePosition();
        _bassPlayer.PlaybackEnded += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (!_usingBass) return;
            _playing = false;
            _position.Value = Math.Clamp(_bassPlayer.DurationSeconds, _position.Minimum, _position.Maximum);
            _status.Text = "Voorbeluistering klaar • BASS.";
        });
        _player.MediaOpened += (_, _) =>
        {
            if (_usingBass) return;
            if (_player.NaturalDuration.HasTimeSpan)
                _position.Maximum = Math.Max(0.1, _player.NaturalDuration.TimeSpan.TotalSeconds);
            UpdateSelectionStatus();
        };
        _player.MediaEnded += (_, _) =>
        {
            if (_usingBass) return;
            _playing = false;
            _position.Value = 0;
            _status.Text = "Voorbeluistering klaar.";
        };
        _player.MediaFailed += (_, e) =>
        {
            if (_usingBass) return;
            _playing = false;
            _status.Text = "Audio kon niet worden geopend: " + (e.ErrorException?.Message ?? "onbekende fout");
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            try { _bassPlayer.Dispose(); } catch { }
            try { _player.Stop(); _player.Close(); } catch { }
        };

        RefreshSongs();
        _timer.Start();
    }

    static SolidColorBrush Brush(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;

    static Button MakeButton(string text, RoutedEventHandler click, string tooltip)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(11, 7, 11, 7),
            ToolTip = tooltip,
            MinWidth = 86
        };
        button.Click += click;
        return button;
    }

    Song? SelectedSong => _grid.SelectedItem as Song;

    public void StopPreview()
    {
        _playing = false;
        try { _bassPlayer.Stop(); } catch { }
        try { _player.Stop(); } catch { }
        try { _player.Position = TimeSpan.Zero; } catch { }
        _position.Value = 0;
        UpdateSelectionStatus("Gestopt");
    }

    void TogglePreview()
    {
        if (_playing)
        {
            _playing = false;
            try
            {
                if (_usingBass) _bassPlayer.Pause();
                else _player.Pause();
            }
            catch { }
            UpdateSelectionStatus("Gepauzeerd");
        }
        else PlaySelected();
    }

    void PlaySelected()
    {
        var song = SelectedSong;
        if (song is null)
        {
            _status.Text = "Selecteer eerst één song.";
            return;
        }

        var path = _pathResolver(song);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            _status.Text = $"Audio niet gevonden voor {song.Display}.";
            return;
        }

        try
        {
            PreviewStarting?.Invoke(this);

            try
            {
                if (!string.Equals(_bassPlayer.SourcePath, path, StringComparison.OrdinalIgnoreCase) || !_bassPlayer.HasStream)
                    _bassPlayer.Open(path);
                try { _player.Stop(); _player.Close(); } catch { }
                _usingBass = true;
                _bassFallbackReason = "";
                _openedPath = path;
                _position.Maximum = Math.Max(0.1, _bassPlayer.DurationSeconds);
                _position.Value = Math.Clamp(_bassPlayer.PositionSeconds, _position.Minimum, _position.Maximum);
                _bassPlayer.Play();
                _playing = true;
                UpdateSelectionStatus($"Speelt • BASS • open {_bassPlayer.LastOpenMilliseconds:0} ms • start {_bassPlayer.LastPlayMilliseconds:0} ms");
                return;
            }
            catch (Exception bassEx)
            {
                _bassFallbackReason = bassEx.Message;
                _usingBass = false;
                try { _bassPlayer.Close(); } catch { }
            }

            if (!string.Equals(_openedPath, path, StringComparison.OrdinalIgnoreCase) || _player.Source is null)
            {
                _player.Stop();
                _player.Close();
                _player.Open(new Uri(path));
                _openedPath = path;
                _position.Value = 0;
            }
            _player.Play();
            _playing = true;
            UpdateSelectionStatus(string.IsNullOrWhiteSpace(_bassFallbackReason)
                ? "Speelt • WPF"
                : $"Speelt • WPF fallback • BASS niet actief: {_bassFallbackReason}");
        }
        catch (Exception ex)
        {
            _playing = false;
            _status.Text = ex.Message;
        }
    }

    void RefreshSongs()
    {
        var selectedId = SelectedSong?.Id;
        try { _allSongs = _sourceProvider() ?? new List<Song>(); }
        catch (Exception ex)
        {
            _allSongs = new List<Song>();
            _status.Text = "Map kon niet worden vernieuwd: " + ex.Message;
        }
        ApplySearch();
        if (selectedId.HasValue)
        {
            var selected = _allSongs.FirstOrDefault(x => x.Id == selectedId.Value);
            if (selected is not null) _grid.SelectedItem = selected;
        }
    }

    void ApplySearch()
    {
        var q = (_search.Text ?? "").Trim();
        IEnumerable<Song> rows = _allSongs;
        if (q.Length > 0)
            rows = rows.Where(song =>
                song.Artist.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                song.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                song.Category.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                song.AllFolders.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                song.ItemType.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                song.CombinedGenres.Contains(q, StringComparison.OrdinalIgnoreCase));
        var list = rows.ToList();
        _grid.ItemsSource = list;
        _summary.Text = q.Length == 0
            ? $"{list.Count} items • onafhankelijk mapvenster"
            : $"{list.Count} van {_allSongs.Count} items • filter: {q}";
    }

    void UpdateSelectionStatus(string? prefix = null)
    {
        var song = SelectedSong;
        if (song is null)
        {
            _status.Text = "Selecteer een song en druk op spatie om te luisteren.";
            return;
        }
        var path = _pathResolver(song);
        var local = !string.IsNullOrWhiteSpace(path) && File.Exists(path);
        var lead = string.IsNullOrWhiteSpace(prefix) ? "Geselecteerd" : prefix;
        _status.Text = $"{lead}: {song.Display}" + (local ? "" : " • audio niet gevonden");
    }

    void UpdatePosition()
    {
        if (!_playing) return;
        try
        {
            _updatingPosition = true;
            var seconds = _usingBass && _bassPlayer.HasStream
                ? _bassPlayer.PositionSeconds
                : _player.Position.TotalSeconds;
            _position.Value = Math.Clamp(seconds, _position.Minimum, _position.Maximum);
            _updatingPosition = false;
            var song = SelectedSong;
            if (song is not null)
                _status.Text = $"Speelt: {song.Display} • {TimeSpan.FromSeconds(seconds):mm\\:ss}"
                    + (_usingBass ? " • BASS" + (_bassPlayer.BufferUnderruns > 0 ? $" • bufferherstel {_bassPlayer.BufferUnderruns}×" : "") : "");
        }
        catch { _updatingPosition = false; }
    }

    void SeekFromSlider()
    {
        if (_updatingPosition) return;
        try
        {
            if (_usingBass && _bassPlayer.HasStream) _bassPlayer.Seek(Math.Max(0, _position.Value));
            else if (_player.Source is not null) _player.Position = TimeSpan.FromSeconds(Math.Max(0, _position.Value));
        }
        catch { }
    }

    void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    void ExportSelection()
    {
        var songs = _grid.SelectedItems.Cast<Song>().Distinct().ToList();
        if (songs.Count == 0 && _grid.SelectedItem is Song single) songs.Add(single);
        if (songs.Count == 0)
        {
            MessageBox.Show("Selecteer eerst één of meerdere songs.", "Songs exporteren", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        ExportRequested?.Invoke(songs);
    }

    void OpenSelectedInMain()
    {
        if (SelectedSong is Song song) OpenInMainDatabaseRequested?.Invoke(song);
    }

    void GridPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space) return;
        e.Handled = true;
        TogglePreview();
    }

    void WindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space) return;
        if (Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is ComboBox) return;
        e.Handled = true;
        TogglePreview();
    }
}

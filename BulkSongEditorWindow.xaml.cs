using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public sealed class BulkFolderNode : INotifyPropertyChanged
{
    bool _isChecked;
    public FolderInfo Folder { get; init; } = new();
    public string Display => $"{Folder.Name} ({Folder.SongCount})";
    public ObservableCollection<BulkFolderNode> Children { get; } = new();
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value) return;
            _isChecked = value;
            OnPropertyChanged();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public event EventHandler? CheckedChanged;
    public event PropertyChangedEventHandler? PropertyChanged;
    void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public enum BulkFolderAction { None, Move, Add, Remove }

public sealed class BulkSongEditRequest
{
    public BulkFolderAction FolderAction { get; init; }
    public IReadOnlyList<FolderInfo> Folders { get; init; } = Array.Empty<FolderInfo>();
    public string? ItemType { get; init; }
    public string? Genre { get; init; }
    public string? Language { get; init; }
    public int? Bpm { get; init; }
    public int? Energy { get; init; }
    public string? SoundCode { get; init; }
    public string? ArtistGroup { get; init; }
    public string? TitleGroup { get; init; }
    public int? Year { get; init; }
    public string? Mood { get; init; }
    public string? Era { get; init; }
    public string? Gender { get; init; }
    public double? GainDb { get; init; }
    public int? Priority { get; init; }
    public int? RotationMinutes { get; init; }
    public bool? Active { get; init; }
    public bool? AutoPlanningEnabled { get; init; }
    public string? PlanningStationsCsv { get; init; }
    public string? PlanningDaysCsv { get; init; }
    public string? PlanningTimeWindows { get; init; }
    public string? PlanningProgramsCsv { get; init; }
    public bool ApplyPlanningValidFrom { get; init; }
    public DateTime? PlanningValidFrom { get; init; }
    public bool ApplyPlanningValidTo { get; init; }
    public DateTime? PlanningValidTo { get; init; }
    public int? PlanningWeight { get; init; }
    public int? PlanningMinimumRestMinutes { get; init; }
    public int? PlanningMaxPerHour { get; init; }
    public bool HasMetadataChanges => ItemType is not null || Genre is not null || Language is not null || Bpm.HasValue || Energy.HasValue || SoundCode is not null || ArtistGroup is not null || TitleGroup is not null || Year.HasValue || Mood is not null || Era is not null || Gender is not null || GainDb.HasValue || Priority.HasValue || RotationMinutes.HasValue || Active.HasValue;
    public bool HasPlanningChanges => AutoPlanningEnabled.HasValue || PlanningStationsCsv is not null || PlanningDaysCsv is not null || PlanningTimeWindows is not null || PlanningProgramsCsv is not null || ApplyPlanningValidFrom || ApplyPlanningValidTo || PlanningWeight.HasValue || PlanningMinimumRestMinutes.HasValue || PlanningMaxPerHour.HasValue;
}

public sealed class BulkSongEditResult
{
    public int ChangedSongs { get; init; }
    public string Summary { get; init; } = "";
}

public partial class BulkSongEditorWindow : Window
{
    readonly int _songCount;
    readonly List<FolderInfo> _allFolders;
    readonly Dictionary<long, FolderInfo> _folderById;
    readonly HashSet<long> _checkedFolderIds = new();
    readonly DispatcherTimer _folderSearchTimer = new() { Interval = TimeSpan.FromMilliseconds(220) };
    ObservableCollection<BulkFolderNode> _roots = new();
    bool _folderTreeBuilt;
    public Func<BulkSongEditRequest, IProgress<int>, Task<BulkSongEditResult>>? ApplyHandler { get; set; }
    public Func<double, IProgress<int>, Task<BulkSongEditResult>>? HookExportHandler { get; set; }

    public BulkSongEditorWindow(int songCount, IEnumerable<FolderInfo> folders)
    {
        InitializeComponent();
        _songCount = songCount;
        _allFolders = folders.OrderBy(x => x.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
        _folderById = _allFolders.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
        _folderSearchTimer.Tick += (_, _) =>
        {
            _folderSearchTimer.Stop();
            if (ApplyFolderActionCheck.IsChecked == true) RebuildFolderTree(FolderSearchBox.Text.Trim());
        };
        SelectionTitle.Text = $"{songCount} item{(songCount == 1 ? "" : "s")} geselecteerd";
        ApplyButton.Content = $"{songCount} item{(songCount == 1 ? "" : "s")} toepassen";
        ItemTypeBox.ItemsSource = new[] { "Muziek", "Jingle", "Sweeper", "Promo", "Imaging", "Commercial", "Nieuws", "Voice track", "Bed", "Overig" };
        ItemTypeBox.SelectedIndex = 0;
        EnergyBox.ItemsSource = Enumerable.Range(1, 10);
        EnergyBox.SelectedIndex = 2;
        ActiveBox.SelectedIndex = 0;
        AutoPlanningBox.SelectedIndex = 0;
        PlanningStationsEdit.Text = "Alle";
        PlanningDaysEdit.Text = "Ma,Di,Wo,Do,Vr,Za,Zo";
        PlanningWindowsEdit.Text = "";
        PlanningProgramsEdit.Text = "Alle";
        SelectedFoldersText.Text = "Mapboom wordt pas geladen als je mapkoppelingen wilt wijzigen.";
        SetFolderControlsEnabled(false);
    }

    void RebuildFolderTree(string query)
    {
        foreach (var node in Flatten(_roots)) if (node.IsChecked) _checkedFolderIds.Add(node.Folder.Id);
        var filteredIds = string.IsNullOrWhiteSpace(query)
            ? _allFolders.Select(x => x.Id).ToHashSet()
            : _allFolders.Where(x => x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || x.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase)).SelectMany(WithAncestors).ToHashSet();

        var included = _allFolders.Where(x => filteredIds.Contains(x.Id)).ToList();
        var nodes = included.ToDictionary(x => x.Id, x => CreateNode(x));
        var roots = new ObservableCollection<BulkFolderNode>();
        foreach (var folder in included)
        {
            var node = nodes[folder.Id];
            if (folder.ParentId.HasValue && nodes.TryGetValue(folder.ParentId.Value, out var parent)) parent.Children.Add(node);
            else roots.Add(node);
        }
        _roots = roots;
        FolderTree.ItemsSource = _roots;
        _folderTreeBuilt = true;
        UpdateSelectedFoldersText();
    }

    IEnumerable<long> WithAncestors(FolderInfo folder)
    {
        yield return folder.Id;
        var current = folder;
        var guard = 0;
        while (current.ParentId.HasValue && guard++ < 100)
        {
            if (!_folderById.TryGetValue(current.ParentId.Value, out var parent)) yield break;
            yield return parent.Id;
            current = parent;
        }
    }

    BulkFolderNode CreateNode(FolderInfo folder)
    {
        var node = new BulkFolderNode { Folder = folder, IsChecked = _checkedFolderIds.Contains(folder.Id) };
        node.CheckedChanged += (_, _) =>
        {
            if (node.IsChecked) _checkedFolderIds.Add(node.Folder.Id); else _checkedFolderIds.Remove(node.Folder.Id);
            UpdateSelectedFoldersText();
        };
        return node;
    }

    static IEnumerable<BulkFolderNode> Flatten(IEnumerable<BulkFolderNode> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in Flatten(node.Children)) yield return child;
        }
    }

    void UpdateSelectedFoldersText() => SelectedFoldersText.Text = $"{_checkedFolderIds.Count} map{(_checkedFolderIds.Count == 1 ? "" : "pen")} aangevinkt";
    void FolderSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ApplyFolderActionCheck.IsChecked != true) return;
        _folderSearchTimer.Stop();
        _folderSearchTimer.Start();
    }
    void ClearFolderSelection_Click(object sender, RoutedEventArgs e)
    {
        _checkedFolderIds.Clear();
        foreach (var node in Flatten(_roots)) node.IsChecked = false;
        UpdateSelectedFoldersText();
    }
    void FolderActionToggle_Changed(object sender, RoutedEventArgs e)
    {
        var enabled = ApplyFolderActionCheck.IsChecked == true;
        SetFolderControlsEnabled(enabled);
        if (enabled && !_folderTreeBuilt)
        {
            RebuildFolderTree(FolderSearchBox.Text.Trim());
            _folderTreeBuilt = true;
        }
    }
    void SetFolderControlsEnabled(bool enabled)
    {
        FolderSearchBox.IsEnabled = enabled;
        FolderTree.IsEnabled = enabled;
        MoveRadio.IsEnabled = enabled;
        AddRadio.IsEnabled = enabled;
        RemoveRadio.IsEnabled = enabled;
    }

    BulkSongEditRequest? CreateRequest(out string error)
    {
        error = "";
        var selectedFolders = _allFolders.Where(x => _checkedFolderIds.Contains(x.Id)).OrderBy(x => x.FullPath).ToList();
        var folderAction = BulkFolderAction.None;
        if (ApplyFolderActionCheck.IsChecked == true)
        {
            if (selectedFolders.Count == 0) { error = "Vink minstens één map aan."; return null; }
            folderAction = MoveRadio.IsChecked == true ? BulkFolderAction.Move : AddRadio.IsChecked == true ? BulkFolderAction.Add : BulkFolderAction.Remove;
        }

        int? ParseInt(CheckBox apply, TextBox box, string name, int min, int max)
        {
            if (apply.IsChecked != true) return null;
            if (!int.TryParse(box.Text.Trim(), out var value) || value < min || value > max) throw new InvalidOperationException($"{name} moet tussen {min} en {max} liggen.");
            return value;
        }
        double? ParseDouble(CheckBox apply, TextBox box, string name)
        {
            if (apply.IsChecked != true) return null;
            if (!double.TryParse(box.Text.Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var value)) throw new InvalidOperationException($"{name} bevat geen geldig getal.");
            return value;
        }
        string? Text(CheckBox apply, TextBox box) => apply.IsChecked == true ? box.Text.Trim() : null;

        try
        {
            if (PlanningWindowsApply.IsChecked == true && !Song.ValidatePlanningTimeWindows(PlanningWindowsEdit.Text, out var windowError))
                throw new InvalidOperationException(windowError);
            var request = new BulkSongEditRequest
            {
                FolderAction = folderAction,
                Folders = selectedFolders,
                ItemType = ItemTypeApply.IsChecked == true ? ItemTypeBox.SelectedItem?.ToString() : null,
                Genre = Text(GenreApply, GenreEdit),
                Language = Text(LanguageApply, LanguageEdit),
                Bpm = ParseInt(BpmApply, BpmEdit, "BPM", 0, 400),
                Energy = EnergyApply.IsChecked == true ? (int?)EnergyBox.SelectedItem : null,
                SoundCode = Text(SoundApply, SoundEdit),
                ArtistGroup = Text(ArtistGroupApply, ArtistGroupEdit),
                TitleGroup = Text(TitleGroupApply, TitleGroupEdit),
                Year = ParseInt(YearApply, YearEdit, "Jaar", 0, 3000),
                Mood = Text(MoodApply, MoodEdit),
                Era = Text(EraApply, EraEdit),
                Gender = Text(GenderApply, GenderEdit),
                GainDb = ParseDouble(GainApply, GainEdit, "Gain"),
                Priority = ParseInt(PriorityApply, PriorityEdit, "Prioriteit", 0, 100),
                RotationMinutes = ParseInt(RotationApply, RotationEdit, "Rotatie", 0, 100000),
                Active = ActiveApply.IsChecked == true ? ActiveBox.SelectedIndex == 0 : null,
                AutoPlanningEnabled = AutoPlanningApply.IsChecked == true ? AutoPlanningBox.SelectedIndex == 0 : null,
                PlanningStationsCsv = PlanningStationsApply.IsChecked == true ? PlanningStationsEdit.Text.Trim() : null,
                PlanningDaysCsv = PlanningDaysApply.IsChecked == true ? PlanningDaysEdit.Text.Trim() : null,
                PlanningTimeWindows = PlanningWindowsApply.IsChecked == true ? PlanningWindowsEdit.Text.Trim() : null,
                PlanningProgramsCsv = PlanningProgramsApply.IsChecked == true ? PlanningProgramsEdit.Text.Trim() : null,
                ApplyPlanningValidFrom = PlanningFromApply.IsChecked == true,
                PlanningValidFrom = PlanningFromPicker.SelectedDate,
                ApplyPlanningValidTo = PlanningToApply.IsChecked == true,
                PlanningValidTo = PlanningToPicker.SelectedDate,
                PlanningWeight = ParseInt(PlanningWeightApply, PlanningWeightEdit, "Planninggewicht", 0, 1000),
                PlanningMinimumRestMinutes = ParseInt(PlanningRestApply, PlanningRestEdit, "Minimum rust", 0, 100000),
                PlanningMaxPerHour = ParseInt(PlanningMaxPerHourApply, PlanningMaxPerHourEdit, "Maximum per uur", 0, 1000)
            };
            if (request.FolderAction == BulkFolderAction.None && !request.HasMetadataChanges && !request.HasPlanningChanges) { error = "Vink minstens één mapactie, metadatawijziging of planningregel aan."; return null; }
            return request;
        }
        catch (Exception ex) { error = ex.Message; return null; }
    }


    async void ExportHooks_Click(object sender, RoutedEventArgs e)
    {
        if (HookExportHandler is null)
        {
            MessageBox.Show("Hookexport is in deze build niet gekoppeld.", "Bulk Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!double.TryParse(HookMaxSecondsEdit.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var maxSeconds) || maxSeconds < 1 || maxSeconds > 10)
        {
            MessageBox.Show("Hookduur moet tussen 1 en 10 seconden liggen.", "Bulk Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (MessageBox.Show($"Voor alle {_songCount} geselecteerde songs automatisch Hook In/Out/Fade bepalen en een MP3-hook van maximaal {maxSeconds:0.##} sec. exporteren?\n\nBestaande Hook In/Out/Fade worden opnieuw berekend.", "Hooks bulk exporteren", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        ApplyButton.IsEnabled = false;
        HookExportButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Progress.Value = 0;
        StatusText.Text = "Hooks analyseren en MP3's exporteren…";
        var progress = new Progress<int>(value => Progress.Value = value);
        try
        {
            var result = await HookExportHandler(maxSeconds, progress);
            StatusText.Text = result.Summary;
            MessageBox.Show(result.Summary + "\n\nHook In/Out/Fade worden ook naar MMD gesynchroniseerd; de losse MP3-hooks kunnen rechtstreeks als File-item naar mAirList worden geëxporteerd.", "Hooks klaar", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            MessageBox.Show(ex.Message, "Hookexport", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            ApplyButton.IsEnabled = true;
            HookExportButton.IsEnabled = true;
        }
    }

    async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var request = CreateRequest(out var error);
        if (request is null) { MessageBox.Show(error, "Bulk Editor", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        var mapText = request.FolderAction == BulkFolderAction.None ? "geen mapactie" : $"{request.FolderAction}: {request.Folders.Count} map(pen)";
        if (MessageBox.Show($"Deze actie toepassen op {_songCount} geselecteerde songs?\n\n{mapText}", "Bulk Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (ApplyHandler is null) return;

        ApplyButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        StatusText.Text = "Bulkactie wordt uitgevoerd…";
        var progress = new Progress<int>(value => Progress.Value = value);
        try
        {
            var result = await ApplyHandler(request, progress);
            StatusText.Text = result.Summary;
            MessageBox.Show(result.Summary + "\n\nProjectdatabase gewijzigd. Nog niet teruggeschreven naar mAirList.", "Bulk Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            MessageBox.Show(ex.Message, "Bulk Editor", MessageBoxButton.OK, MessageBoxImage.Error);
            ApplyButton.IsEnabled = true;
        }
    }

    void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}

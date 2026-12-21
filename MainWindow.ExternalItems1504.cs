using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using NAudio.Wave;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WinForms = System.Windows.Forms;
using WpfMessageBox = System.Windows.MessageBox;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using IOPath = System.IO.Path;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    sealed class ExternalResolution1504
    {
        public string Status { get; set; } = "MISSING";
        public string FileName { get; set; } = "";
        public string DjName { get; set; } = "";
        public TimeSpan Duration { get; set; }
        public string Message { get; set; } = "";
        public string SourceFolderUsed { get; set; } = "";
        public string FilePatternUsed { get; set; } = "";
        public bool UseNewestUsed { get; set; }
        public ShowDayRotation1504? ShowDay { get; set; }
    }

    static readonly string[] ExternalKinds1504 = { "Nieuws", "Opgenomen show", "Extern audio" };
    static readonly string[] ExternalFallbacks1504 = { "Normale muziek", "Reservebestand", "Overslaan", "Wacht op bron" };
    bool _loadingExternalEditor1504;

    void EnsureExternalSettings1504()
    {
        _settings.ExternalItemProfiles ??= new List<ExternalItemProfile1504>();
        _settings.ExternalDjs ??= new List<ExternalDjProfile1504>();
        foreach (var p in _settings.ExternalItemProfiles)
        {
            p.ShowDays ??= new List<ShowDayRotation1504>();
            if (p.Id == Guid.Empty) p.Id = Guid.NewGuid();
            if (string.IsNullOrWhiteSpace(p.Kind)) p.Kind = "Nieuws";
            if (string.IsNullOrWhiteSpace(p.StationName)) p.StationName = "Alle zenders";
            if (p.ExpectedDurationSeconds <= 0) p.ExpectedDurationSeconds = p.IsRecordedShow ? 3600 : 180;
            if (p.MaximumDurationSeconds <= 0) p.MaximumDurationSeconds = p.IsRecordedShow ? 7200 : 900;
            if (p.MinimumDurationSeconds < 0) p.MinimumDurationSeconds = 0;
            if (p.PollSeconds <= 0) p.PollSeconds = 60;
            if (p.PreloadMinutes < 0) p.PreloadMinutes = 0;
            if (p.IsRecordedShow) EnsureShowDays1504(p);
        }
        foreach (var dj in _settings.ExternalDjs)
        {
            if (dj.Id == Guid.Empty) dj.Id = Guid.NewGuid();
            if (string.IsNullOrWhiteSpace(dj.FilePattern)) dj.FilePattern = "*.mp3";
        }
    }

    void InitializeExternalItems1504()
    {
        EnsureExternalSettings1504();
        if (ExternalKind1504Box is null) return;
        ExternalKind1504Box.ItemsSource = ExternalKinds1504;
        ExternalFallback1504Box.ItemsSource = ExternalFallbacks1504;
        RefreshExternalItemsUi1504();
    }

    void RefreshExternalItemsUi1504()
    {
        if (ExternalProfiles1504List is null) return;
        EnsureExternalSettings1504();
        var selectedId = (ExternalProfiles1504List.SelectedItem as ExternalItemProfile1504)?.Id;
        ExternalProfiles1504List.ItemsSource = null;
        ExternalProfiles1504List.ItemsSource = _settings.ExternalItemProfiles.OrderBy(x => x.Kind).ThenBy(x => x.Name).ToList();
        ExternalDjs1504Grid.ItemsSource = null;
        var activeDjs1520 = _settings.ExternalDjs.Where(x => x.Active).OrderBy(x => x.Name).ToList();
        ExternalDjs1504Grid.ItemsSource = _settings.ExternalDjs.OrderBy(x => x.Name).ToList();
        if (ExternalShowDj1520Column is not null) ExternalShowDj1520Column.ItemsSource = activeDjs1520;
        ExternalStation1504Box.ItemsSource = new[] { "Alle zenders" }.Concat(_stations.Select(x => x.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        RefreshTemplateReferenceChoices();
        if (selectedId.HasValue)
            ExternalProfiles1504List.SelectedItem = ExternalProfiles1504List.Items.Cast<ExternalItemProfile1504>().FirstOrDefault(x => x.Id == selectedId.Value);
        if (ExternalProfiles1504List.SelectedItem is null && ExternalProfiles1504List.Items.Count > 0)
            ExternalProfiles1504List.SelectedIndex = 0;
        RefreshExternalReadiness1504();
    }

    static void EnsureShowDays1504(ExternalItemProfile1504 profile)
    {
        profile.ShowDays ??= new List<ShowDayRotation1504>();
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday })
        {
            if (profile.ShowDays.Any(x => x.Day == day)) continue;
            profile.ShowDays.Add(new ShowDayRotation1504 { Day = day, Enabled = true, StartHour = 20, StartMinute = 0, TargetDurationMinutes = 60 });
        }
        profile.ShowDays = profile.ShowDays.OrderBy(x => x.Day == DayOfWeek.Sunday ? 7 : (int)x.Day).ToList();
    }

    void ExternalProfiles1504List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ExternalProfiles1504List.SelectedItem is ExternalItemProfile1504 p) LoadExternalProfileEditor1504(p);
        else ClearExternalProfileEditor1504();
    }

    void LoadExternalProfileEditor1504(ExternalItemProfile1504 p)
    {
        _loadingExternalEditor1504 = true;
        try
        {
            if (p.IsRecordedShow) EnsureShowDays1504(p);
            ExternalName1504Edit.Text = p.Name;
            ExternalKind1504Box.SelectedItem = p.Kind;
            ExternalStation1504Box.SelectedItem = string.IsNullOrWhiteSpace(p.StationName) ? "Alle zenders" : p.StationName;
            ExternalEnabled1504Check.IsChecked = p.Enabled;
            ExternalSourceFolder1504Edit.Text = p.SourceFolder;
            ExternalFilePattern1504Edit.Text = p.FilePattern;
            ExternalNewest1504Check.IsChecked = p.UseNewestMatchingFile;
            ExternalExpectedDuration1504Edit.Text = p.ExpectedDurationSeconds.ToString(CultureInfo.InvariantCulture);
            ExternalMinDuration1504Edit.Text = p.MinimumDurationSeconds.ToString(CultureInfo.InvariantCulture);
            ExternalMaxDuration1504Edit.Text = p.MaximumDurationSeconds.ToString(CultureInfo.InvariantCulture);
            ExternalFreshness1504Check.IsChecked = p.ValidateFreshness;
            ExternalMaxAge1504Edit.Text = p.MaxAgeMinutes.ToString(CultureInfo.InvariantCulture);
            ExternalResolveAtPlayout1504Check.IsChecked = p.ResolveAtPlayout;
            ExternalAllowMissing1504Check.IsChecked = p.AllowPlanBeforeFileExists;
            ExternalPreload1504Edit.Text = p.PreloadMinutes.ToString(CultureInfo.InvariantCulture);
            ExternalPoll1504Edit.Text = p.PollSeconds.ToString(CultureInfo.InvariantCulture);
            ExternalFallback1504Box.SelectedItem = string.IsNullOrWhiteSpace(p.FallbackMode) ? "Normale muziek" : p.FallbackMode;
            ExternalFallbackFile1504Edit.Text = p.FallbackFileName;
            ExternalRds1504Edit.Text = p.RdsText;
            ExternalNotes1504Edit.Text = p.Notes;
            ExternalRotationAnchor1504Picker.SelectedDate = p.RotationAnchorDate == default ? new DateTime(2026, 1, 5) : p.RotationAnchorDate;
            ExternalShowDays1504Grid.ItemsSource = null;
            ExternalShowDays1504Grid.ItemsSource = p.ShowDays;
            ExternalShowPanel1504.Visibility = p.IsRecordedShow ? Visibility.Visible : Visibility.Collapsed;
            ExternalNewsHint1504.Visibility = p.IsNews ? Visibility.Visible : Visibility.Collapsed;
            ExternalProfileIdentity1504Text.Text = $"Profiel-ID: {p.Id:N} • templatekoppelingen blijven geldig als je de naam wijzigt.";
            UpdateExternalServerSourceUi1516(p.IsNews);
        }
        finally { _loadingExternalEditor1504 = false; }
        TestExternalSelectedProfile1504(false);
    }

    void ClearExternalProfileEditor1504()
    {
        _loadingExternalEditor1504 = true;
        try
        {
            ExternalName1504Edit.Text = "";
            ExternalSourceFolder1504Edit.Text = "";
            ExternalFilePattern1504Edit.Text = "";
            ExternalShowDays1504Grid.ItemsSource = null;
            ExternalProfileIdentity1504Text.Text = "Selecteer of maak eerst een externe bron.";
            ExternalSourceStatus1504Text.Text = "";
        }
        finally { _loadingExternalEditor1504 = false; }
    }

    void AddNewsProfile1504_Click(object sender, RoutedEventArgs e)
    {
        EnsureExternalSettings1504();
        var n = 1;
        var name = "Nieuws";
        while (_settings.ExternalItemProfiles.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) name = $"Nieuws {++n}";
        var p = new ExternalItemProfile1504
        {
            Name = name, Kind = "Nieuws", StationName = CurrentStation == "Alle zenders" ? "Alle zenders" : CurrentStation,
            FilePattern = "news.mp3", UseNewestMatchingFile = false, ExpectedDurationSeconds = 180,
            MinimumDurationSeconds = 20, MaximumDurationSeconds = 900, ValidateFreshness = true, MaxAgeMinutes = 30,
            ResolveAtPlayout = true, AllowPlanBeforeFileExists = true, PreloadMinutes = 5, PollSeconds = 30,
            FallbackMode = "Normale muziek", RdsText = "Nieuws"
        };
        _settings.ExternalItemProfiles.Add(p);
        RefreshExternalItemsUi1504();
        ExternalProfiles1504List.SelectedItem = ExternalProfiles1504List.Items.Cast<ExternalItemProfile1504>().FirstOrDefault(x => x.Id == p.Id);
    }

    void AddRecordedShowProfile1504_Click(object sender, RoutedEventArgs e)
    {
        EnsureExternalSettings1504();
        var n = 1;
        var name = "Dagelijkse DJ Show";
        while (_settings.ExternalItemProfiles.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) name = $"Dagelijkse DJ Show {++n}";
        var today = DateTime.Today;
        var mondayOffset = ((int)today.DayOfWeek + 6) % 7;
        var p = new ExternalItemProfile1504
        {
            Name = name, Kind = "Opgenomen show", StationName = CurrentStation == "Alle zenders" ? "Alle zenders" : CurrentStation,
            FilePattern = "{date}_{dj}.mp3", ExpectedDurationSeconds = 3600, MinimumDurationSeconds = 1800,
            MaximumDurationSeconds = 7200, ValidateFreshness = false, MaxAgeMinutes = 10080, ResolveAtPlayout = true,
            AllowPlanBeforeFileExists = true, PreloadMinutes = 15, PollSeconds = 60, FallbackMode = "Normale muziek",
            RdsText = "{show} - {dj}", RotationAnchorDate = today.AddDays(-mondayOffset)
        };
        EnsureShowDays1504(p);
        _settings.ExternalItemProfiles.Add(p);
        RefreshExternalItemsUi1504();
        ExternalProfiles1504List.SelectedItem = ExternalProfiles1504List.Items.Cast<ExternalItemProfile1504>().FirstOrDefault(x => x.Id == p.Id);
    }

    void DeleteExternalProfile1504_Click(object sender, RoutedEventArgs e)
    {
        if (ExternalProfiles1504List.SelectedItem is not ExternalItemProfile1504 p) return;
        var used = _hourTemplates.Sum(h => h.Elements.Count(el => string.Equals(el.ExternalProfileId, p.Id.ToString("N"), StringComparison.OrdinalIgnoreCase)
            || string.Equals(el.Reference, p.Name, StringComparison.OrdinalIgnoreCase)));
        var extra = used > 0 ? $"\n\nDit profiel wordt in {used} uurtemplatepositie(s) gebruikt. Die posities krijgen daarna een zichtbare fout tot je een nieuw profiel kiest." : "";
        if (WpfMessageBox.Show($"Externe bron '{p.Name}' verwijderen?{extra}", "Externe bron verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _settings.ExternalItemProfiles.Remove(p);
        RefreshExternalItemsUi1504();
    }

    void SaveExternalProfile1504_Click(object sender, RoutedEventArgs e)
    {
        if (ExternalProfiles1504List.SelectedItem is not ExternalItemProfile1504 p) return;
        CommitGridEditor(ExternalShowDays1504Grid);
        CommitGridEditor(ExternalDjs1504Grid);
        p.Name = string.IsNullOrWhiteSpace(ExternalName1504Edit.Text) ? p.Name : ExternalName1504Edit.Text.Trim();
        p.Kind = ExternalKind1504Box.SelectedItem?.ToString() ?? p.Kind;
        p.StationName = ExternalStation1504Box.SelectedItem?.ToString() ?? "Alle zenders";
        p.Enabled = ExternalEnabled1504Check.IsChecked == true;
        p.SourceFolder = ExternalSourceFolder1504Edit.Text.Trim();
        p.FilePattern = ExternalFilePattern1504Edit.Text.Trim();
        p.UseNewestMatchingFile = ExternalNewest1504Check.IsChecked == true;
        p.ExpectedDurationSeconds = ParseInt1504(ExternalExpectedDuration1504Edit.Text, p.IsRecordedShow ? 3600 : 180, 0, 24 * 3600);
        p.MinimumDurationSeconds = ParseInt1504(ExternalMinDuration1504Edit.Text, 0, 0, 24 * 3600);
        p.MaximumDurationSeconds = ParseInt1504(ExternalMaxDuration1504Edit.Text, Math.Max(p.ExpectedDurationSeconds, 900), 0, 24 * 3600);
        if (p.MaximumDurationSeconds > 0 && p.MinimumDurationSeconds > p.MaximumDurationSeconds)
            (p.MinimumDurationSeconds, p.MaximumDurationSeconds) = (p.MaximumDurationSeconds, p.MinimumDurationSeconds);
        p.ValidateFreshness = ExternalFreshness1504Check.IsChecked == true;
        p.MaxAgeMinutes = ParseInt1504(ExternalMaxAge1504Edit.Text, 30, 0, 365 * 24 * 60);
        p.ResolveAtPlayout = ExternalResolveAtPlayout1504Check.IsChecked == true;
        p.AllowPlanBeforeFileExists = ExternalAllowMissing1504Check.IsChecked == true;
        p.PreloadMinutes = ParseInt1504(ExternalPreload1504Edit.Text, 5, 0, 1440);
        p.PollSeconds = ParseInt1504(ExternalPoll1504Edit.Text, 60, 10, 3600);
        p.FallbackMode = ExternalFallback1504Box.SelectedItem?.ToString() ?? "Normale muziek";
        p.FallbackFileName = ExternalFallbackFile1504Edit.Text.Trim();
        p.RdsText = ExternalRds1504Edit.Text.Trim();
        p.Notes = ExternalNotes1504Edit.Text.Trim();
        p.RotationAnchorDate = ExternalRotationAnchor1504Picker.SelectedDate?.Date ?? p.RotationAnchorDate;
        if (p.IsRecordedShow) EnsureShowDays1504(p);
        // Templatekoppelingen gebruiken de stabiele ID. Werk de leesbare naam meteen mee bij
        // zodat een profiel hernoemen nergens een oude labeltekst achterlaat.
        var profileId = p.Id.ToString("N");
        foreach (var template in _hourTemplates)
            foreach (var element in template.Elements.Where(x => string.Equals(x.ExternalProfileId, profileId, StringComparison.OrdinalIgnoreCase)))
                element.Reference = p.Name;
        RefreshExternalItemsUi1504();
        ExternalProfiles1504List.SelectedItem = ExternalProfiles1504List.Items.Cast<ExternalItemProfile1504>().FirstOrDefault(x => x.Id == p.Id);
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
        ExternalSourceStatus1504Text.Text = $"✓ '{p.Name}' opgeslagen. Templates en Playout One-export gebruiken deze instellingen meteen.";
    }

    // Wordt ook door de algemene paarse project-save gebruikt. Zo zijn wijzigingen in
    // Shows & externe items niet afhankelijk van een extra klik op 'Profiel opslaan'.
    void CommitExternalEditorsForProjectSave1504()
    {
        EnsureExternalSettings1504();
        CommitGridEditor(ExternalShowDays1504Grid);
        CommitGridEditor(ExternalDjs1504Grid);
        if (ExternalProfiles1504List?.SelectedItem is not ExternalItemProfile1504 p) return;

        p.Name = string.IsNullOrWhiteSpace(ExternalName1504Edit?.Text) ? p.Name : ExternalName1504Edit.Text.Trim();
        p.Kind = ExternalKind1504Box?.SelectedItem?.ToString() ?? p.Kind;
        p.StationName = ExternalStation1504Box?.SelectedItem?.ToString() ?? p.StationName;
        p.Enabled = ExternalEnabled1504Check?.IsChecked == true;
        p.SourceFolder = ExternalSourceFolder1504Edit?.Text?.Trim() ?? p.SourceFolder;
        p.FilePattern = ExternalFilePattern1504Edit?.Text?.Trim() ?? p.FilePattern;
        p.UseNewestMatchingFile = ExternalNewest1504Check?.IsChecked == true;
        p.ExpectedDurationSeconds = ParseInt1504(ExternalExpectedDuration1504Edit?.Text, p.IsRecordedShow ? 3600 : 180, 0, 24 * 3600);
        p.MinimumDurationSeconds = ParseInt1504(ExternalMinDuration1504Edit?.Text, p.MinimumDurationSeconds, 0, 24 * 3600);
        p.MaximumDurationSeconds = ParseInt1504(ExternalMaxDuration1504Edit?.Text, Math.Max(p.ExpectedDurationSeconds, 900), 0, 24 * 3600);
        if (p.MaximumDurationSeconds > 0 && p.MinimumDurationSeconds > p.MaximumDurationSeconds)
            (p.MinimumDurationSeconds, p.MaximumDurationSeconds) = (p.MaximumDurationSeconds, p.MinimumDurationSeconds);
        p.ValidateFreshness = ExternalFreshness1504Check?.IsChecked == true;
        p.MaxAgeMinutes = ParseInt1504(ExternalMaxAge1504Edit?.Text, p.MaxAgeMinutes, 0, 365 * 24 * 60);
        p.ResolveAtPlayout = ExternalResolveAtPlayout1504Check?.IsChecked == true;
        p.AllowPlanBeforeFileExists = ExternalAllowMissing1504Check?.IsChecked == true;
        p.PreloadMinutes = ParseInt1504(ExternalPreload1504Edit?.Text, p.PreloadMinutes, 0, 1440);
        p.PollSeconds = ParseInt1504(ExternalPoll1504Edit?.Text, p.PollSeconds, 10, 3600);
        p.FallbackMode = ExternalFallback1504Box?.SelectedItem?.ToString() ?? p.FallbackMode;
        p.FallbackFileName = ExternalFallbackFile1504Edit?.Text?.Trim() ?? p.FallbackFileName;
        p.RdsText = ExternalRds1504Edit?.Text?.Trim() ?? p.RdsText;
        p.Notes = ExternalNotes1504Edit?.Text?.Trim() ?? p.Notes;
        p.RotationAnchorDate = ExternalRotationAnchor1504Picker?.SelectedDate?.Date ?? p.RotationAnchorDate;
        if (p.IsRecordedShow) EnsureShowDays1504(p);

        var profileId = p.Id.ToString("N");
        foreach (var template in _hourTemplates)
            foreach (var element in template.Elements.Where(x => string.Equals(x.ExternalProfileId, profileId, StringComparison.OrdinalIgnoreCase)))
                element.Reference = p.Name;
    }

    static int ParseInt1504(string? text, int fallback, int min, int max)
        => int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, min, max) : Math.Clamp(fallback, min, max);

    void ExternalKind1504Box_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingExternalEditor1504) return;
        var isShow = (ExternalKind1504Box.SelectedItem?.ToString() ?? "").Equals("Opgenomen show", StringComparison.OrdinalIgnoreCase);
        ExternalShowPanel1504.Visibility = isShow ? Visibility.Visible : Visibility.Collapsed;
        var isNews = (ExternalKind1504Box.SelectedItem?.ToString() ?? "").Equals("Nieuws", StringComparison.OrdinalIgnoreCase);
        ExternalNewsHint1504.Visibility = isNews ? Visibility.Visible : Visibility.Collapsed;
        UpdateExternalServerSourceUi1516(isNews);
    }

    void UpdateExternalServerSourceUi1516(bool isNews)
    {
        if (ExternalSourceChoose1504Button is null) return;
        var remoteLocked = RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker;
        ExternalSourceHeader1504.Text = remoteLocked ? "Bronbestand op server • alleen serverbeheer" : "Bronbestand op deze server-pc";
        ExternalSourceLabel1504.Text = isNews ? "Vast nieuwsbestand (één MP3 die extern wordt overschreven)" : "Bronmap op server";
        ExternalPatternLabel1504.Text = isNews ? "Bestandsnaam (vast)" : "Bestandsnaam of patroon";
        ExternalSourceChoose1504Button.Content = isNews ? "MP3 kiezen…" : "Map kiezen…";
        ExternalSourceChoose1504Button.IsEnabled = !remoteLocked;
        ExternalSourceFolder1504Edit.IsReadOnly = remoteLocked;
        ExternalFilePattern1504Edit.IsReadOnly = remoteLocked;
        if (ExternalFallbackFile1504Edit is not null) ExternalFallbackFile1504Edit.IsReadOnly = remoteLocked;
        if (ExternalFallbackChoose1504Button is not null) ExternalFallbackChoose1504Button.IsEnabled = !remoteLocked;
        ExternalNewest1504Check.IsEnabled = !remoteLocked && !isNews;
        if (ExternalDjs1504Grid is not null) ExternalDjs1504Grid.IsReadOnly = remoteLocked;
        if (remoteLocked)
            ExternalSourceFolder1504Edit.ToolTip = "Dit is een fysiek serverpad. Wijzig dit uitsluitend in RotationOne.ServerClient.exe op de Windows Server.";
    }

    void ChooseExternalSourceFolder1504_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            WpfMessageBox.Show("Serverpaden voor nieuws, shows en externe audio kun je alleen wijzigen in de volledige Rotation One Server Client op de Windows Server.", "Serverbron", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var isNews = (ExternalKind1504Box.SelectedItem?.ToString() ?? "").Equals("Nieuws", StringComparison.OrdinalIgnoreCase);
        if (isNews)
        {
            var dlg = new WpfOpenFileDialog { Filter = "Nieuws MP3 (*.mp3)|*.mp3|Audio|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.wma|Alle bestanden|*.*" };
            var current = ExternalSourceFolder1504Edit.Text.Trim();
            if (Directory.Exists(current)) dlg.InitialDirectory = current;
            if (dlg.ShowDialog() == true)
            {
                ExternalSourceFolder1504Edit.Text = IOPath.GetDirectoryName(dlg.FileName) ?? "";
                ExternalFilePattern1504Edit.Text = IOPath.GetFileName(dlg.FileName);
                ExternalNewest1504Check.IsChecked = false;
                ExternalResolveAtPlayout1504Check.IsChecked = true;
                ExternalAllowMissing1504Check.IsChecked = true;
            }
            return;
        }
        using var folderDlg = new WinForms.FolderBrowserDialog { Description = "Kies de fysieke servermap waarin shows/externe audio worden aangeleverd", SelectedPath = Directory.Exists(ExternalSourceFolder1504Edit.Text) ? ExternalSourceFolder1504Edit.Text : "" };
        if (folderDlg.ShowDialog() == WinForms.DialogResult.OK) ExternalSourceFolder1504Edit.Text = folderDlg.SelectedPath;
    }

    void ChooseExternalFallbackFile1504_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            WpfMessageBox.Show("Een reservebestand is een fysiek serverbestand en kan alleen in Rotation One Server Client worden gekozen.", "Serverbron", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dlg = new WpfOpenFileDialog { Filter = "Audio|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.wma|Alle bestanden|*.*" };
        if (dlg.ShowDialog() == true) ExternalFallbackFile1504Edit.Text = dlg.FileName;
    }

    void TestExternalSource1504_Click(object sender, RoutedEventArgs e) => TestExternalSelectedProfile1504(true);

    void TestExternalSelectedProfile1504(bool showDialog)
    {
        if (ExternalProfiles1504List?.SelectedItem is not ExternalItemProfile1504 p) return;
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            var msg = "Dit profiel gebruikt een fysiek serverpad. De bestandstest gebeurt op de Windows Server tijdens serverplanning; open Rotation One Server Client om de bron nu lokaal op de server te testen.";
            ExternalSourceStatus1504Text.Text = msg;
            if (showDialog) WpfMessageBox.Show(msg, "Serverbron", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        // De editor kan nog onopgeslagen wijzigingen bevatten. Voor een bron-test gebruiken we
        // bewust het opgeslagen profiel; de knop Opslaan maakt wijzigingen actief.
        var when = p.IsRecordedShow ? ResolveNextShowOccurrence1504(p, PlanningDate) : PlanningDate;
        var r = ResolveExternal1504(p, when);
        var file = string.IsNullOrWhiteSpace(r.FileName) ? "geen bestand" : r.FileName;
        var text = $"{r.Status} • {r.Message} • {file}";
        ExternalSourceStatus1504Text.Text = text;
        if (showDialog) WpfMessageBox.Show(text, $"Broncontrole – {p.Name}", MessageBoxButton.OK, r.Status.StartsWith("READY", StringComparison.OrdinalIgnoreCase) ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    DateTime ResolveNextShowOccurrence1504(ExternalItemProfile1504 p, DateTime from)
    {
        EnsureShowDays1504(p);
        for (var i = 0; i < 14; i++)
        {
            var date = from.Date.AddDays(i);
            var day = p.ShowDays.FirstOrDefault(x => x.Day == date.DayOfWeek && x.Enabled);
            if (day is not null) return date.AddHours(Math.Clamp(day.StartHour, 0, 23)).AddMinutes(Math.Clamp(day.StartMinute, 0, 59));
        }
        return from.Date;
    }

    void AddExternalDj1504_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            WpfMessageBox.Show("DJ-bronmappen zijn fysieke serverpaden en worden beheerd in Rotation One Server Client op de Windows Server.", "DJ-bronbeheer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        EnsureExternalSettings1504();
        var n = 1;
        var name = "Nieuwe DJ";
        while (_settings.ExternalDjs.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) name = $"Nieuwe DJ {++n}";
        _settings.ExternalDjs.Add(new ExternalDjProfile1504 { Name = name, RdsName = name, FolderName = SafeExternalToken1504(name) });
        RefreshExternalItemsUi1504();
    }

    void DeleteExternalDj1504_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            WpfMessageBox.Show("DJ-bronmappen zijn fysieke serverpaden en worden beheerd in Rotation One Server Client op de Windows Server.", "DJ-bronbeheer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (ExternalDjs1504Grid.SelectedItem is not ExternalDjProfile1504 dj) return;
        if (WpfMessageBox.Show($"DJ '{dj.Name}' verwijderen? Bestaande rotatietekst in shows wordt niet automatisch aangepast.", "DJ verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _settings.ExternalDjs.Remove(dj);
        RefreshExternalItemsUi1504();
    }

    void SaveExternalDjs1504_Click(object sender, RoutedEventArgs e)
    {
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            WpfMessageBox.Show("DJ-bronmappen zijn fysieke serverpaden en worden beheerd in Rotation One Server Client op de Windows Server.", "DJ-bronbeheer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        CommitGridEditor(ExternalDjs1504Grid);
        if (!string.IsNullOrWhiteSpace(_currentProjectPath)) { try { SaveProjectToPath(_currentProjectPath, false); } catch { } }
        ExternalSourceStatus1504Text.Text = "✓ DJ-bibliotheek opgeslagen. Een show kan nu rechtstreeks een DJ kiezen; Rotation One gebruikt automatisch diens nieuwste geldige opname.";
        RefreshExternalReadiness1504();
    }

    void RefreshExternalReadiness1504_Click(object sender, RoutedEventArgs e) => RefreshExternalReadiness1504();

    void RefreshExternalReadiness1504()
    {
        if (ExternalReadiness1504Grid is null) return;
        EnsureExternalSettings1504();
        var start = PlanningDate.Date;
        if (RemoteClientService1505.IsRemoteSession && !ServerClientMode1516.IsServerClient && !ServerClientMode1516.IsPlanningWorker)
        {
            var serverRows = _settings.ExternalItemProfiles
                .Where(x => x.Enabled && ExternalProfileMatchesStation1504(x, CurrentStation))
                .Select(x => new ExternalReadinessRow1504
                {
                    Date = start,
                    Time = "server",
                    Profile = x.Name,
                    Kind = x.Kind,
                    Status = "SERVERCONTROLE",
                    File = x.IsNews && !string.IsNullOrWhiteSpace(x.FilePattern) ? x.FilePattern : x.SourceFolder,
                    Duration = $"reserve {TimeSpan.FromSeconds(Math.Max(0, x.ExpectedDurationSeconds)).ToString(@"hh\:mm\:ss")}" 
                }).ToList();
            ExternalReadiness1504Grid.ItemsSource = serverRows;
            ExternalReadinessSummary1504Text.Text = "Bestandscontrole gebeurt op Rotation One Server. Remote clients gebruiken geen lokale map voor nieuws/shows; planjobs worden op de server gevalideerd.";
            return;
        }
        var rows = new List<ExternalReadinessRow1504>();
        foreach (var p in _settings.ExternalItemProfiles.Where(x => x.Enabled && ExternalProfileMatchesStation1504(x, CurrentStation)))
        {
            if (p.IsRecordedShow)
            {
                EnsureShowDays1504(p);
                for (var i = 0; i < 7; i++)
                {
                    var date = start.AddDays(i);
                    var day = p.ShowDays.FirstOrDefault(x => x.Day == date.DayOfWeek && x.Enabled);
                    if (day is null) continue;
                    var when = date.AddHours(Math.Clamp(day.StartHour, 0, 23)).AddMinutes(Math.Clamp(day.StartMinute, 0, 59));
                    var r = ResolveExternal1504(p, when);
                    rows.Add(new ExternalReadinessRow1504 { Date = date, Time = when.ToString("HH:mm"), Profile = p.Name, Kind = p.Kind, Dj = r.DjName, Status = r.Status, File = string.IsNullOrWhiteSpace(r.FileName) ? r.Message : IOPath.GetFileName(r.FileName), Duration = r.Duration > TimeSpan.Zero ? r.Duration.ToString(@"hh\:mm\:ss") : $"reserve {TimeSpan.FromSeconds(Math.Max(0, p.ExpectedDurationSeconds)).ToString(@"hh\:mm\:ss")}" });
                }
            }
            else
            {
                for (var i = 0; i < 7; i++)
                {
                    var date = start.AddDays(i);
                    var r = ResolveExternal1504(p, date);
                    rows.Add(new ExternalReadinessRow1504 { Date = date, Time = "via template", Profile = p.Name, Kind = p.Kind, Dj = "", Status = r.Status, File = string.IsNullOrWhiteSpace(r.FileName) ? r.Message : IOPath.GetFileName(r.FileName), Duration = r.Duration > TimeSpan.Zero ? r.Duration.ToString(@"mm\:ss") : $"reserve {TimeSpan.FromSeconds(Math.Max(0, p.ExpectedDurationSeconds)).ToString(@"mm\:ss")}" });
                }
            }
        }
        ExternalReadiness1504Grid.ItemsSource = rows;
        var ready = rows.Count(x => x.Status.StartsWith("READY", StringComparison.OrdinalIgnoreCase));
        var warn = rows.Count - ready;
        ExternalReadinessSummary1504Text.Text = rows.Count == 0 ? "Geen actieve externe bronnen voor deze zender." : $"Komende 7 dagen: {rows.Count} externe momenten • {ready} klaar • {warn} verwacht/waarschuwing. Ontbrekende toekomstige bestanden mogen al gepland worden als dat in het profiel aan staat.";
    }

    static bool ExternalProfileMatchesStation1504(ExternalItemProfile1504 p, string? station)
    {
        if (string.IsNullOrWhiteSpace(p.StationName) || p.StationName.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.IsNullOrWhiteSpace(station) || station.Equals("Alle zenders", StringComparison.OrdinalIgnoreCase)) return true;
        return p.StationName.Equals(station, StringComparison.OrdinalIgnoreCase);
    }

    bool IsExternalTemplateElementType1504(string? type)
    {
        var t = (type ?? "").Trim();
        return t.Equals("Nieuws extern", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Opgenomen show", StringComparison.OrdinalIgnoreCase)
            || t.Equals("Extern audio", StringComparison.OrdinalIgnoreCase);
    }

    string ExternalElementTypeForProfile1504(ExternalItemProfile1504 p)
        => p.IsNews ? "Nieuws extern" : p.IsRecordedShow ? "Opgenomen show" : "Extern audio";

    string FirstExternalProfileName1504(string elementType)
    {
        EnsureExternalSettings1504();
        return _settings.ExternalItemProfiles.FirstOrDefault(x => x.Enabled && ExternalElementTypeForProfile1504(x).Equals(elementType, StringComparison.OrdinalIgnoreCase) && ExternalProfileMatchesStation1504(x, CurrentStation))?.Name ?? "";
    }

    ExternalItemProfile1504? ResolveExternalProfile1504(HourTemplateElement element)
    {
        EnsureExternalSettings1504();
        if (Guid.TryParse(element.ExternalProfileId, out var id))
        {
            var byId = _settings.ExternalItemProfiles.FirstOrDefault(x => x.Id == id);
            if (byId is not null) return byId;
        }
        return _settings.ExternalItemProfiles.FirstOrDefault(x => x.Name.Equals(element.Reference ?? "", StringComparison.OrdinalIgnoreCase));
    }

    string ResolveShowDj1504(ExternalItemProfile1504 p, DateTime when, ShowDayRotation1504? day)
    {
        if (day is null) return "";
        if (day.SelectedDjId.HasValue)
        {
            var selected = _settings.ExternalDjs.FirstOrDefault(x => x.Id == day.SelectedDjId.Value && x.Active);
            if (selected is not null) return selected.Name;
        }
        var names = (day.DjRotationCsv ?? "").Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (names.Count == 0) return "";
        var anchor = p.RotationAnchorDate == default ? new DateTime(2026, 1, 5) : p.RotationAnchorDate.Date;
        var anchorMonday = anchor.AddDays(-(((int)anchor.DayOfWeek + 6) % 7));
        var date = when.Date;
        var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
        var weekOffset = (int)Math.Floor((monday - anchorMonday).TotalDays / 7.0);
        var index = ((weekOffset % names.Count) + names.Count) % names.Count;
        return names[index];
    }

    static string SafeExternalToken1504(string value)
    {
        var invalid = IOPath.GetInvalidFileNameChars();
        var chars = (value ?? "").Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars).Trim().Replace(' ', '_');
    }

    string ExpandExternalPattern1504(ExternalItemProfile1504 p, DateTime when, string djName)
    {
        var week = ISOWeek.GetWeekOfYear(when.Date);
        var dj = _settings.ExternalDjs.FirstOrDefault(x => x.Name.Equals(djName, StringComparison.OrdinalIgnoreCase));
        var djFolder = !string.IsNullOrWhiteSpace(dj?.FolderName) ? dj!.FolderName : SafeExternalToken1504(djName);
        var value = p.FilePattern ?? "";
        return value
            .Replace("{date}", when.ToString("yyyy-MM-dd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{yyyyMMdd}", when.ToString("yyyyMMdd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{yyyy}", when.ToString("yyyy"), StringComparison.OrdinalIgnoreCase)
            .Replace("{MM}", when.ToString("MM"), StringComparison.OrdinalIgnoreCase)
            .Replace("{dd}", when.ToString("dd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{week}", week.ToString("00"), StringComparison.OrdinalIgnoreCase)
            .Replace("{weekday}", when.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{dj}", SafeExternalToken1504(djName), StringComparison.OrdinalIgnoreCase)
            .Replace("{djfolder}", djFolder, StringComparison.OrdinalIgnoreCase)
            .Replace("{show}", SafeExternalToken1504(p.Name), StringComparison.OrdinalIgnoreCase);
    }

    ExternalResolution1504 ResolveExternal1504(ExternalItemProfile1504 p, DateTime when)
    {
        var result = new ExternalResolution1504();
        if (!p.Enabled) { result.Status = "DISABLED"; result.Message = "Profiel staat uit"; return result; }

        ShowDayRotation1504? showDay = null;
        if (p.IsRecordedShow)
        {
            EnsureShowDays1504(p);
            showDay = p.ShowDays.FirstOrDefault(x => x.Day == when.DayOfWeek);
            result.ShowDay = showDay;
            if (showDay is null || !showDay.Enabled) { result.Status = "NIET GEPLAND"; result.Message = "Deze weekdag staat uit"; return result; }
            result.DjName = ResolveShowDj1504(p, when, showDay);
        }

        var djProfile1520 = p.IsRecordedShow && !string.IsNullOrWhiteSpace(result.DjName)
            ? _settings.ExternalDjs.FirstOrDefault(x => x.Name.Equals(result.DjName, StringComparison.OrdinalIgnoreCase))
            : null;
        var effectiveFolder1520 = !string.IsNullOrWhiteSpace(djProfile1520?.SourceFolder)
            ? djProfile1520!.SourceFolder
            : (!string.IsNullOrWhiteSpace(djProfile1520?.FolderName) && !string.IsNullOrWhiteSpace(p.SourceFolder)
                ? IOPath.Combine(p.SourceFolder, djProfile1520!.FolderName)
                : p.SourceFolder);
        var effectivePattern1520 = p.IsRecordedShow && !string.IsNullOrWhiteSpace(djProfile1520?.FilePattern)
            ? djProfile1520!.FilePattern
            : p.FilePattern;
        var effectiveNewest1520 = p.IsRecordedShow && djProfile1520 is not null
            ? djProfile1520.UseNewestMatchingFile
            : p.UseNewestMatchingFile;
        result.SourceFolderUsed = effectiveFolder1520 ?? "";
        result.FilePatternUsed = effectivePattern1520 ?? "";
        result.UseNewestUsed = effectiveNewest1520;
        if (string.IsNullOrWhiteSpace(result.SourceFolderUsed))
        {
            result.Status = "MISSING";
            result.Message = p.IsRecordedShow ? "De gekozen DJ heeft nog geen bronmap" : "Bronmap nog niet gekozen";
            return ApplyExternalFallback1504(p, result);
        }

        // 1.5.22: nieuws is bewust één vaste server-MP3. Het externe nieuwssysteem mag
        // diezelfde file ieder uur overschrijven. Ook toekomstige playlists bewaren daarom
        // exact hetzelfde pad; er wordt niets gekopieerd of per uur een nieuwe file gezocht.
        if (p.IsNews && p.ResolveAtPlayout && !p.UseNewestMatchingFile && !string.IsNullOrWhiteSpace(p.FilePattern)
            && !p.FilePattern.Contains('*') && !p.FilePattern.Contains('?'))
        {
            var fixedNews = IOPath.IsPathRooted(p.FilePattern) ? p.FilePattern : IOPath.Combine(result.SourceFolderUsed, p.FilePattern);
            result.FileName = fixedNews;
            if (when > DateTime.Now.AddMinutes(5))
            {
                result.Status = "DYNAMISCH";
                result.Message = "Vast nieuwsbestand wordt extern bijgewerkt; Playout One gebruikt bij uitzending de dan actuele inhoud";
                result.Duration = TimeSpan.FromSeconds(Math.Max(0, p.ExpectedDurationSeconds));
                return result;
            }
        }

        try
        {
            string? candidate = null;
            if (result.UseNewestUsed)
            {
                if (Directory.Exists(result.SourceFolderUsed))
                {
                    var pattern = p.IsRecordedShow && djProfile1520 is not null
                        ? (string.IsNullOrWhiteSpace(result.FilePatternUsed) ? "*.mp3" : result.FilePatternUsed)
                        : ExpandExternalPattern1504(p, when, result.DjName);
                    if (string.IsNullOrWhiteSpace(pattern)) pattern = "*.mp3";
                    if (!pattern.Contains('*') && !pattern.Contains('?')) pattern = "*" + IOPath.GetExtension(pattern);
                    candidate = Directory.GetFiles(result.SourceFolderUsed, pattern, SearchOption.TopDirectoryOnly)
                        .Where(IsExternalAudioFile1504)
                        .OrderByDescending(File.GetLastWriteTimeUtc)
                        .FirstOrDefault();
                }
            }
            else
            {
                var relative = p.IsRecordedShow && djProfile1520 is not null
                    ? result.FilePatternUsed
                    : ExpandExternalPattern1504(p, when, result.DjName);
                if (!string.IsNullOrWhiteSpace(relative)) candidate = IOPath.IsPathRooted(relative) ? relative : IOPath.Combine(result.SourceFolderUsed, relative);
            }

            if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate))
            {
                result.Status = when.Date > DateTime.Today && p.AllowPlanBeforeFileExists ? "WORDT VERWACHT" : "MISSING";
                result.Message = string.IsNullOrWhiteSpace(candidate) ? "Geen passend bestand" : $"Nog niet gevonden: {IOPath.GetFileName(candidate)}";
                result.Duration = TimeSpan.FromSeconds(p.IsRecordedShow && showDay is not null ? Math.Max(1, showDay.TargetDurationMinutes) * 60 : Math.Max(0, p.ExpectedDurationSeconds));
                return ApplyExternalFallback1504(p, result);
            }

            result.FileName = candidate;
            var fileAge = DateTime.UtcNow - File.GetLastWriteTimeUtc(candidate);
            if (p.ValidateFreshness && p.MaxAgeMinutes > 0 && fileAge > TimeSpan.FromMinutes(p.MaxAgeMinutes))
            {
                result.Status = "STALE";
                result.Message = $"Bestand is {fileAge.TotalMinutes:0} min oud; maximum is {p.MaxAgeMinutes} min";
                result.Duration = TryReadExternalDuration1504(candidate) ?? TimeSpan.FromSeconds(Math.Max(0, p.ExpectedDurationSeconds));
                return ApplyExternalFallback1504(p, result);
            }

            var duration = TryReadExternalDuration1504(candidate);
            result.Duration = duration ?? TimeSpan.FromSeconds(Math.Max(0, p.ExpectedDurationSeconds));
            if (duration.HasValue && p.MinimumDurationSeconds > 0 && duration.Value.TotalSeconds < p.MinimumDurationSeconds)
            {
                result.Status = "DUUR TE KORT";
                result.Message = $"{duration.Value.ToString(@"hh\:mm\:ss")}; minimum {TimeSpan.FromSeconds(p.MinimumDurationSeconds).ToString(@"hh\:mm\:ss")}";
                return result;
            }
            if (duration.HasValue && p.MaximumDurationSeconds > 0 && duration.Value.TotalSeconds > p.MaximumDurationSeconds)
            {
                result.Status = "DUUR TE LANG";
                result.Message = $"{duration.Value.ToString(@"hh\:mm\:ss")}; maximum {TimeSpan.FromSeconds(p.MaximumDurationSeconds).ToString(@"hh\:mm\:ss")}";
                return result;
            }
            result.Status = "READY";
            result.Message = p.IsRecordedShow && !string.IsNullOrWhiteSpace(result.DjName) ? $"{result.DjName} • audio klaar" : "Audio klaar";
            return result;
        }
        catch (Exception ex)
        {
            result.Status = "FOUT";
            result.Message = ex.Message;
            result.Duration = TimeSpan.FromSeconds(Math.Max(0, p.ExpectedDurationSeconds));
            return ApplyExternalFallback1504(p, result);
        }
    }

    ExternalResolution1504 ApplyExternalFallback1504(ExternalItemProfile1504 p, ExternalResolution1504 result)
    {
        if (p.FallbackMode.Equals("Reservebestand", StringComparison.OrdinalIgnoreCase) && File.Exists(p.FallbackFileName))
        {
            result.FileName = p.FallbackFileName;
            result.Duration = TryReadExternalDuration1504(p.FallbackFileName) ?? result.Duration;
            result.Status = "READY FALLBACK";
            result.Message = "Hoofdbron ontbreekt; reservebestand staat klaar";
        }
        return result;
    }

    static bool IsExternalAudioFile1504(string path)
    {
        var ext = IOPath.GetExtension(path).ToLowerInvariant();
        return ext is ".mp3" or ".wav" or ".flac" or ".m4a" or ".aac" or ".ogg" or ".wma";
    }

    static TimeSpan? TryReadExternalDuration1504(string path)
    {
        try { using var reader = new AudioFileReader(path); return reader.TotalTime > TimeSpan.Zero ? reader.TotalTime : null; }
        catch { return null; }
    }

    void AddExternalTemplateItem1504(HourBlock h, HourTemplateElement element, ref DateTime cursor)
    {
        var p = ResolveExternalProfile1504(element);
        if (p is null)
        {
            if (element.Optional) return;
            h.Items.Add(new PlaylistItem
            {
                Start = cursor, Type = "FOUT", Title = $"Externe bron ontbreekt: {element.Reference}", Station = h.Station,
                Duration = TimeSpan.Zero, Locked = false, Source = "Shows & externe items", IsPlanningError = true,
                ErrorReason = "Het externe profiel werd verwijderd of kan niet meer worden gevonden.",
                ErrorLocation = $"Uurtemplate {h.TemplateName} • positie {element.Order}", PlanningContext = "ExternalMissingProfile"
            });
            return;
        }

        element.ExternalProfileId = p.Id.ToString("N");
        element.Reference = p.Name;
        if (!p.Enabled || !ExternalProfileMatchesStation1504(p, h.Station))
        {
            if (element.Optional) return;
            h.Items.Add(new PlaylistItem { Start = cursor, Type = "FOUT", Title = $"{p.Name}: niet actief voor {h.Station}", Station = h.Station, Duration = TimeSpan.Zero, Source = "Shows & externe items", IsPlanningError = true, ErrorReason = "Profiel is uitgeschakeld of aan een andere zender gekoppeld.", ErrorLocation = $"Uurtemplate {h.TemplateName} • positie {element.Order}", PlanningContext = "ExternalInactive" });
            return;
        }

        DateTime start;
        if (p.IsRecordedShow)
        {
            // 1.5.04: bij een opgenomen show is de dagplanning van het showprofiel
            // leidend. Daardoor kan hetzelfde template veilig op meerdere uren/dagen
            // gebruikt worden: de show verschijnt alleen in het ingestelde showuur.
            EnsureShowDays1504(p);
            var configuredDay = p.ShowDays.FirstOrDefault(x => x.Day == h.HourStart.DayOfWeek && x.Enabled);
            if (configuredDay is null) return; // bewust geen show op deze weekdag
            if (Math.Clamp(configuredDay.StartHour, 0, 23) != h.HourStart.Hour) return;
            start = h.HourStart.Date
                .AddHours(Math.Clamp(configuredDay.StartHour, 0, 23))
                .AddMinutes(Math.Clamp(configuredDay.StartMinute, 0, 59));
        }
        else
        {
            // Hard + minuut 0 betekent ook echt xx:00. Voorheen viel 0 impliciet terug
            // op de cursor, wat voor nieuws een ongewenste verschuiving kon geven.
            start = element.Timing.Equals("Hard", StringComparison.OrdinalIgnoreCase)
                ? h.HourStart.AddMinutes(Math.Clamp(element.TargetMinute, 0, 59))
                : cursor;
        }

        var resolution = ResolveExternal1504(p, start);

        if (!resolution.Status.StartsWith("READY", StringComparison.OrdinalIgnoreCase) && !resolution.Status.Equals("WORDT VERWACHT", StringComparison.OrdinalIgnoreCase) && !p.AllowPlanBeforeFileExists)
        {
            if (element.Optional) return;
            h.Items.Add(new PlaylistItem { Start = start, Type = "FOUT", Title = $"{p.Name}: {resolution.Status}", Station = h.Station, Duration = TimeSpan.Zero, Source = "Externe bron niet klaar", IsPlanningError = true, ErrorReason = resolution.Message, ErrorLocation = $"Uurtemplate {h.TemplateName} • positie {element.Order}", PlanningContext = "ExternalNotReady" });
            return;
        }

        var expected = p.ExpectedDurationSeconds;
        if (p.IsRecordedShow && resolution.ShowDay is not null) expected = Math.Max(1, resolution.ShowDay.TargetDurationMinutes) * 60;
        var duration = resolution.Duration > TimeSpan.Zero ? resolution.Duration : TimeSpan.FromSeconds(Math.Max(0, expected));
        // Voor toekomstige dynamische bronnen is de reserve/slotduur bewust leidend.
        if (resolution.Status.Equals("WORDT VERWACHT", StringComparison.OrdinalIgnoreCase)) duration = TimeSpan.FromSeconds(Math.Max(0, expected));
        var rds = (p.RdsText ?? "").Replace("{show}", p.Name, StringComparison.OrdinalIgnoreCase).Replace("{dj}", resolution.DjName, StringComparison.OrdinalIgnoreCase);
        var type = p.IsNews ? "Nieuws extern" : p.IsRecordedShow ? "Opgenomen show" : "Extern audio";
        var title = p.IsRecordedShow && !string.IsNullOrWhiteSpace(resolution.DjName) ? $"{p.Name} — {resolution.DjName}" : p.Name;
        var item = new PlaylistItem
        {
            Start = start, Type = type, Artist = resolution.DjName, Title = title, Category = p.Kind, Station = h.Station,
            Duration = duration, Locked = true, Source = $"Extern profiel • {resolution.Status}", FileName = resolution.FileName,
            Notes = $"{resolution.Message} • ExternalProfile={p.Id:N}", PlanningContext = "ExternalItem1504",
            ExternalProfileId = p.Id.ToString("N"), ExternalKind = p.Kind, ExternalStatus = resolution.Status,
            ExternalSourceFolder = resolution.SourceFolderUsed, ExternalFilePattern = resolution.FilePatternUsed, ExternalUseNewestFile = resolution.UseNewestUsed,
            ExternalResolveAtPlayout = p.ResolveAtPlayout, ExternalMaxAgeMinutes = p.MaxAgeMinutes, ExternalPreloadMinutes = p.PreloadMinutes,
            ExternalPollSeconds = p.PollSeconds, ExternalFallbackMode = p.FallbackMode, ExternalFallbackFileName = p.FallbackFileName,
            ExternalDjName = resolution.DjName, ExternalRdsText = rds, ExternalTargetDate = start.Date, ExternalExpectedDurationSeconds = expected,
            PresenterText = p.IsRecordedShow ? resolution.DjName : "", DjNotes = p.Notes
        };
        h.Items.Add(item);
        cursor = start + duration;
        AppendPlanningLog($"Extern item: {start:dd/MM HH:mm:ss} • {p.Name} • {resolution.Status} • {(string.IsNullOrWhiteSpace(resolution.FileName) ? "dynamisch/verwacht" : resolution.FileName)}\n");
    }

    string ExternalContractComment1504(PlaylistItem item)
    {
        var payload = JsonSerializer.Serialize(new
        {
            version = 1,
            profileId = item.ExternalProfileId,
            kind = item.ExternalKind,
            targetDate = item.ExternalTargetDate?.ToString("yyyy-MM-dd"),
            sourceFolder = item.ExternalSourceFolder,
            filePattern = item.ExternalFilePattern,
            newest = item.ExternalUseNewestFile,
            resolveAtPlayout = item.ExternalResolveAtPlayout,
            maxAgeMinutes = item.ExternalMaxAgeMinutes,
            preloadMinutes = item.ExternalPreloadMinutes,
            pollSeconds = item.ExternalPollSeconds,
            fallbackMode = item.ExternalFallbackMode,
            fallbackFile = item.ExternalFallbackFileName,
            dj = item.ExternalDjName,
            rds = item.ExternalRdsText,
            expectedDurationSeconds = item.ExternalExpectedDurationSeconds
        });
        var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return "ROEXTERNAL1:" + b64;
    }

    void WriteExternalManifest1504(string tpiPath, IReadOnlyList<PlaylistItem> ordered, string station, DateTime exportDate)
    {
        var rows = ordered.Where(x => !string.IsNullOrWhiteSpace(x.ExternalProfileId)).Select(x => new
        {
            start = x.Start.ToString("yyyy-MM-ddTHH:mm:ss"),
            x.Type, x.Title, x.Artist,
            profileId = x.ExternalProfileId, kind = x.ExternalKind, status = x.ExternalStatus,
            resolvedFile = x.FileName, sourceFolder = x.ExternalSourceFolder, filePattern = x.ExternalFilePattern,
            useNewestFile = x.ExternalUseNewestFile, resolveAtPlayout = x.ExternalResolveAtPlayout,
            maxAgeMinutes = x.ExternalMaxAgeMinutes, preloadMinutes = x.ExternalPreloadMinutes, pollSeconds = x.ExternalPollSeconds,
            fallbackMode = x.ExternalFallbackMode, fallbackFile = x.ExternalFallbackFileName, dj = x.ExternalDjName,
            rds = x.ExternalRdsText, expectedDurationSeconds = x.ExternalExpectedDurationSeconds,
            plannedDurationSeconds = x.Duration.TotalSeconds
        }).ToList();
        var manifestPath = IOPath.ChangeExtension(tpiPath, ".roexternal.json");
        if (rows.Count == 0)
        {
            try { if (File.Exists(manifestPath)) File.Delete(manifestPath); } catch { }
            return;
        }
        var manifest = new { schema = "RotationOne.ExternalItems/1", generatedUtc = DateTime.UtcNow, station, exportDate = exportDate.ToString("yyyy-MM-dd"), tpiFile = IOPath.GetFileName(tpiPath), items = rows };
        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
        WriteTextAtomic(manifestPath, json + Environment.NewLine);
    }
}

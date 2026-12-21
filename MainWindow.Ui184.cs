using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly ObservableCollection<UserIssueReport> _issueReports = new();
    UserIssueReport? _selectedIssue184;
    bool _loadingIssue184;

    void InitializeUi184()
    {
        InitializeMainNavigation184();
        InitializeIssueCenter184();
        SyncMainNavigation184();
    }

    void InitializeMainNavigation184()
    {
        // Keep the new grouped navigation in sync even when another action changes MainTabs directly.
        MainTabs.SelectionChanged += (_, _) => SyncMainNavigation184();
    }

    void MainNavigation184_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb) return;
        var key = rb.Tag?.ToString() ?? "";
        TabItem? target = key switch
        {
            "Database" => DatabaseTab,
            "Templates" => TemplatesTab,
            "Rules" => RulesTab,
            "Playlists" => PlaylistsTab,
            "Lists" => ListsTab,
            "Season" => SeasonPlanningTab,
            "Mix" => MixEditorTab,
            "Dj" => DjStudioTab,
            "Analysis" => AdvancedPlanningTab,
            "Reports" => ReportsTab,
            "Advertising" => AdvertisingTab,
            "Toth" => TothTab,
            "Jingles" => JinglePlanningTab,
            "Tune" => TuneOfWeekTab,
            "Stations" => StationsTab,
            "Settings" => SettingsTab,
            "Users" => UsersTab,
            "Issues" => IssuesTab,
            "Server" => ServerTab,
            _ => null
        };
        if (target is null || target.Visibility != Visibility.Visible) return;
        MainTabs.SelectedItem = target;
    }

    void SyncMainNavigation184()
    {
        if (NavDatabase184 is null) return;
        var selected = MainTabs.SelectedItem as TabItem;
        NavDatabase184.IsChecked = ReferenceEquals(selected, DatabaseTab);
        NavTemplates184.IsChecked = ReferenceEquals(selected, TemplatesTab);
        NavRules184.IsChecked = ReferenceEquals(selected, RulesTab);
        NavPlaylists184.IsChecked = ReferenceEquals(selected, PlaylistsTab);
        NavLists184.IsChecked = ReferenceEquals(selected, ListsTab);
        NavSeason184.IsChecked = ReferenceEquals(selected, SeasonPlanningTab);
        NavMix184.IsChecked = ReferenceEquals(selected, MixEditorTab);
        NavDj184.IsChecked = ReferenceEquals(selected, DjStudioTab);
        NavAnalysis184.IsChecked = ReferenceEquals(selected, AdvancedPlanningTab);
        NavReports184.IsChecked = ReferenceEquals(selected, ReportsTab);
        NavAdvertising184.IsChecked = ReferenceEquals(selected, AdvertisingTab);
        NavToth184.IsChecked = ReferenceEquals(selected, TothTab);
        NavJingles184.IsChecked = ReferenceEquals(selected, JinglePlanningTab);
        NavTune184.IsChecked = ReferenceEquals(selected, TuneOfWeekTab);
        NavStations184.IsChecked = ReferenceEquals(selected, StationsTab);
        NavSettings184.IsChecked = ReferenceEquals(selected, SettingsTab);
        NavUsers184.IsChecked = ReferenceEquals(selected, UsersTab);
        NavIssues184.IsChecked = ReferenceEquals(selected, IssuesTab);
        NavServerIntegrated.IsChecked = ReferenceEquals(selected, ServerTab);
    }

    void ApplyMainNavigationPermissions184()
    {
        if (NavDatabase184 is null) return;
        NavDatabase184.Visibility = DatabaseTab.Visibility;
        NavTemplates184.Visibility = TemplatesTab.Visibility;
        NavRules184.Visibility = RulesTab.Visibility;
        NavPlaylists184.Visibility = PlaylistsTab.Visibility;
        NavLists184.Visibility = ListsTab.Visibility;
        NavSeason184.Visibility = SeasonPlanningTab.Visibility;
        NavMix184.Visibility = MixEditorTab.Visibility;
        NavDj184.Visibility = DjStudioTab.Visibility;
        NavAnalysis184.Visibility = AdvancedPlanningTab.Visibility;
        NavReports184.Visibility = ReportsTab.Visibility;
        NavAdvertising184.Visibility = AdvertisingTab.Visibility;
        NavToth184.Visibility = TothTab.Visibility;
        NavJingles184.Visibility = JinglePlanningTab.Visibility;
        NavTune184.Visibility = TuneOfWeekTab.Visibility;
        NavStations184.Visibility = StationsTab.Visibility;
        NavSettings184.Visibility = SettingsTab.Visibility;
        NavUsers184.Visibility = UsersTab.Visibility;
        // Reporting problems is deliberately available to every logged-in user.
        IssuesTab.Visibility = Visibility.Visible;
        NavIssues184.Visibility = Visibility.Visible;
    }

    void InitializeIssueCenter184()
    {
        IssueReportsGrid184.ItemsSource = _issueReports;
        IssueStatusFilter184.SelectedIndex = 0;
        IssueSeverity184.SelectedIndex = 1;
        IssueStatus184.SelectedIndex = 0;
        IssueModule184.SelectedIndex = 0;
        IssueReporter184.Text = CurrentIssueReporter184();
        IssueTechnicalInfo184.Text = $"{AppVersion1544.ProductLabel} • pc {Environment.MachineName}";
        RefreshIssueStationChoices184();
        UpdateIssueCount184();
    }

    string CurrentIssueReporter184()
        => !string.IsNullOrWhiteSpace(_currentUser.DisplayName) ? _currentUser.DisplayName : _currentUser.UserName;

    void RefreshIssueStationChoices184()
    {
        if (IssueStation184 is null) return;
        var current = IssueStation184.Text;
        IssueStation184.ItemsSource = _stations.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        IssueStation184.Text = !string.IsNullOrWhiteSpace(current) ? current : CurrentStation;
    }

    void NewIssueReport184_Click(object sender, RoutedEventArgs e)
    {
        _selectedIssue184 = null;
        IssueReportsGrid184.SelectedItem = null;
        ClearIssueEditor184();
        IssueReporter184.Text = CurrentIssueReporter184();
        IssueStation184.Text = CurrentStation;
        IssueModule184.SelectedIndex = 0;
        IssueSeverity184.SelectedIndex = 1;
        IssueStatus184.SelectedIndex = 0;
        IssueTechnicalInfo184.Text = $"{AppVersion1544.ProductLabel} • pc {Environment.MachineName}";
        IssueEditorHint184.Text = "Nieuwe melding • vul minstens een korte titel en een duidelijke beschrijving in.";
        IssueTitle184.Focus();
    }

    static string ComboValue184(ComboBox combo)
    {
        if (combo.SelectedItem is ComboBoxItem item) return item.Content?.ToString() ?? "";
        if (combo.SelectedItem is string text) return text;
        return combo.Text ?? "";
    }

    static void SetComboValue184(ComboBox combo, string value, int fallbackIndex = 0)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            var text = combo.Items[i] is ComboBoxItem item ? item.Content?.ToString() : combo.Items[i]?.ToString();
            if (string.Equals(text, value, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.IsEditable) combo.Text = value;
        else if (combo.Items.Count > 0) combo.SelectedIndex = Math.Clamp(fallbackIndex, 0, combo.Items.Count - 1);
    }

    void ClearIssueEditor184()
    {
        _loadingIssue184 = true;
        try
        {
            IssueReporter184.Text = "";
            IssueStation184.Text = "";
            SetComboValue184(IssueModule184, "Algemeen");
            SetComboValue184(IssueSeverity184, "Normaal", 1);
            IssueTitle184.Text = "";
            IssueDescription184.Text = "";
            IssueSteps184.Text = "";
            IssueExpected184.Text = "";
            IssueActual184.Text = "";
            IssueAttachment184.Text = "";
            SetComboValue184(IssueStatus184, "Nieuw");
            IssueAdminNote184.Text = "";
            IssueStatusText184.Text = "";
            IssueTechnicalInfo184.Text = $"{AppVersion1544.ProductLabel} • pc {Environment.MachineName}";
        }
        finally { _loadingIssue184 = false; }
    }

    void IssueReportsGrid184_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingIssue184) return;
        if (IssueReportsGrid184.SelectedItem is not UserIssueReport issue) return;
        _selectedIssue184 = issue;
        _loadingIssue184 = true;
        try
        {
            IssueReporter184.Text = issue.ReportedBy;
            IssueStation184.Text = issue.Station;
            SetComboValue184(IssueModule184, issue.Module);
            SetComboValue184(IssueSeverity184, issue.Severity, 1);
            IssueTitle184.Text = issue.Title;
            IssueDescription184.Text = issue.Description;
            IssueSteps184.Text = issue.StepsToReproduce;
            IssueExpected184.Text = issue.ExpectedResult;
            IssueActual184.Text = issue.ActualResult;
            IssueAttachment184.Text = issue.AttachmentPath;
            SetComboValue184(IssueStatus184, issue.Status);
            IssueAdminNote184.Text = issue.FollowUpNote;
            IssueTechnicalInfo184.Text = $"Rotation One {issue.AppVersion} • pc {issue.MachineName}";
            IssueEditorHint184.Text = $"Melding van {issue.ReportedBy} • {issue.CreatedLocalText}";
        }
        finally { _loadingIssue184 = false; }
    }

    void SaveIssueReport184_Click(object sender, RoutedEventArgs e)
    {
        if (!CommitIssueEditor184(true)) return;
        TrySaveProjectAfterIssueChange184();
    }

    bool CommitIssueEditor184(bool showValidation)
    {
        if (_loadingIssue184 || IssueTitle184 is null) return true;
        var title = IssueTitle184.Text.Trim();
        var description = IssueDescription184.Text.Trim();
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(description)) return true;
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description))
        {
            if (showValidation) MessageBox.Show("Vul minstens een korte titel én een beschrijving in.", "Fouten & feedback");
            return !showValidation;
        }

        var issue = _selectedIssue184;
        if (issue is null)
        {
            issue = new UserIssueReport { CreatedUtc = DateTime.UtcNow, ReportedBy = CurrentIssueReporter184() };
            _issueReports.Insert(0, issue);
            _selectedIssue184 = issue;
            IssueReportsGrid184.SelectedItem = issue;
        }
        issue.UpdatedUtc = DateTime.UtcNow;
        issue.ReportedBy = string.IsNullOrWhiteSpace(IssueReporter184.Text) ? CurrentIssueReporter184() : IssueReporter184.Text.Trim();
        issue.AppVersion = AppVersion1544.Current;
        if (string.IsNullOrWhiteSpace(issue.MachineName)) issue.MachineName = Environment.MachineName;
        issue.Station = IssueStation184.Text.Trim();
        var module = ComboValue184(IssueModule184);
        issue.Module = string.IsNullOrWhiteSpace(module) ? "Algemeen" : module.Trim();
        var severity = ComboValue184(IssueSeverity184);
        issue.Severity = string.IsNullOrWhiteSpace(severity) ? "Normaal" : severity.Trim();
        issue.Title = title;
        issue.Description = description;
        issue.StepsToReproduce = IssueSteps184.Text.Trim();
        issue.ExpectedResult = IssueExpected184.Text.Trim();
        issue.ActualResult = IssueActual184.Text.Trim();
        issue.AttachmentPath = IssueAttachment184.Text.Trim();
        var statusValue = ComboValue184(IssueStatus184);
        issue.Status = string.IsNullOrWhiteSpace(statusValue) ? "Nieuw" : statusValue.Trim();
        issue.FollowUpNote = IssueAdminNote184.Text.Trim();
        IssueReportsGrid184.Items.Refresh();
        CollectionViewSource.GetDefaultView(IssueReportsGrid184.ItemsSource)?.Refresh();
        UpdateIssueCount184();
        IssueStatusText184.Text = $"Opgeslagen • {issue.Title} • status {issue.Status}";
        StatusText.Text = "Fout/feedbackmelding bijgewerkt: " + issue.Title;
        return true;
    }

    void TrySaveProjectAfterIssueChange184()
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            IssueStatusText184.Text += " • Sla het Rotation One-project op om de melding permanent te bewaren.";
            return;
        }
        try { SaveProjectToPath(_currentProjectPath, false); }
        catch (Exception ex) { IssueStatusText184.Text = "Melding staat in het geheugen, maar het project kon niet worden opgeslagen: " + ex.Message; }
    }

    void DeleteIssueReport184_Click(object sender, RoutedEventArgs e)
    {
        if (IssueReportsGrid184.SelectedItem is not UserIssueReport issue) return;
        if (MessageBox.Show($"Melding '{issue.Title}' verwijderen?", "Fouten & feedback", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _issueReports.Remove(issue);
        _selectedIssue184 = null;
        ClearIssueEditor184();
        UpdateIssueCount184();
        TrySaveProjectAfterIssueChange184();
    }

    void ChooseIssueAttachment184_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Kies screenshot, logbestand of ander bewijs",
            Filter = "Afbeeldingen en logs|*.png;*.jpg;*.jpeg;*.webp;*.txt;*.log;*.json;*.xml|Alle bestanden|*.*"
        };
        if (dlg.ShowDialog() == true) IssueAttachment184.Text = dlg.FileName;
    }

    void IssueMarkSeen184_Click(object sender, RoutedEventArgs e) => SetIssueStatus184("Bekeken");
    void IssueMarkWorking184_Click(object sender, RoutedEventArgs e) => SetIssueStatus184("In behandeling");
    void IssueMarkSolved184_Click(object sender, RoutedEventArgs e) => SetIssueStatus184("Opgelost");

    void SetIssueStatus184(string status)
    {
        if (_selectedIssue184 is null) return;
        SetComboValue184(IssueStatus184, status);
        CommitIssueEditor184(false);
        TrySaveProjectAfterIssueChange184();
    }

    void CopyIssueDetails184_Click(object sender, RoutedEventArgs e)
    {
        var issue = _selectedIssue184;
        if (issue is null)
        {
            if (!CommitIssueEditor184(true)) return;
            issue = _selectedIssue184;
        }
        if (issue is null) return;
        var b = new StringBuilder();
        b.AppendLine($"Rotation One foutmelding: {issue.Title}");
        b.AppendLine($"Moment: {issue.CreatedLocalText}");
        b.AppendLine($"Door: {issue.ReportedBy}");
        b.AppendLine($"Rotation One: {issue.AppVersion}");
        b.AppendLine($"Pc: {issue.MachineName}");
        b.AppendLine($"Station: {issue.Station}");
        b.AppendLine($"Onderdeel: {issue.Module}");
        b.AppendLine($"Ernst: {issue.Severity}");
        b.AppendLine($"Status: {issue.Status}");
        b.AppendLine();
        b.AppendLine("Beschrijving:"); b.AppendLine(issue.Description);
        if (!string.IsNullOrWhiteSpace(issue.StepsToReproduce)) { b.AppendLine(); b.AppendLine("Stappen:"); b.AppendLine(issue.StepsToReproduce); }
        if (!string.IsNullOrWhiteSpace(issue.ExpectedResult)) { b.AppendLine(); b.AppendLine("Verwacht:"); b.AppendLine(issue.ExpectedResult); }
        if (!string.IsNullOrWhiteSpace(issue.ActualResult)) { b.AppendLine(); b.AppendLine("Werkelijk:"); b.AppendLine(issue.ActualResult); }
        if (!string.IsNullOrWhiteSpace(issue.AttachmentPath)) { b.AppendLine(); b.AppendLine("Bijlage: " + issue.AttachmentPath); }
        if (!string.IsNullOrWhiteSpace(issue.FollowUpNote)) { b.AppendLine(); b.AppendLine("Opvolging:"); b.AppendLine(issue.FollowUpNote); }
        Clipboard.SetText(b.ToString());
        IssueStatusText184.Text = "Melding naar het klembord gekopieerd.";
    }

    void IssueFilter184_Changed(object sender, SelectionChangedEventArgs e) => RefreshIssueFilter184();
    void IssueSearch184_TextChanged(object sender, TextChangedEventArgs e) => RefreshIssueFilter184();

    void RefreshIssueFilter184()
    {
        if (IssueReportsGrid184?.ItemsSource is null) return;
        var view = CollectionViewSource.GetDefaultView(IssueReportsGrid184.ItemsSource);
        if (view is null) return;
        if (IssueStatusFilter184 is null || IssueSearch184 is null) return;
        var status = (IssueStatusFilter184.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Alle statussen";
        var search = IssueSearch184.Text.Trim();
        view.Filter = obj =>
        {
            if (obj is not UserIssueReport issue) return false;
            if (!status.Equals("Alle statussen", StringComparison.OrdinalIgnoreCase) && !issue.Status.Equals(status, StringComparison.OrdinalIgnoreCase)) return false;
            if (string.IsNullOrWhiteSpace(search)) return true;
            return new[] { issue.Title, issue.Description, issue.ReportedBy, issue.Station, issue.Module, issue.Severity, issue.Status }
                .Any(x => (x ?? "").Contains(search, StringComparison.OrdinalIgnoreCase));
        };
        view.Refresh();
        UpdateIssueCount184();
    }

    void UpdateIssueCount184()
    {
        if (IssueCountText184 is null) return;
        var open = _issueReports.Count(x => !x.Status.Equals("Opgelost", StringComparison.OrdinalIgnoreCase) && !x.Status.Equals("Afgewezen", StringComparison.OrdinalIgnoreCase));
        IssueCountText184.Text = $"{_issueReports.Count} meldingen • {open} open";
    }

    void LoadIssueReports184(System.Collections.Generic.IEnumerable<UserIssueReport>? reports)
    {
        _issueReports.Clear();
        if (reports is not null)
            foreach (var issue in reports.OrderByDescending(x => x.CreatedUtc)) _issueReports.Add(issue);
        _selectedIssue184 = null;
        IssueReportsGrid184.Items.Refresh();
        ClearIssueEditor184();
        IssueReporter184.Text = CurrentIssueReporter184();
        IssueStation184.Text = CurrentStation;
        UpdateIssueCount184();
    }
}

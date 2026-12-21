using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using WinForms = System.Windows.Forms;
using WpfMessageBox = System.Windows.MessageBox;
using IOPath = System.IO.Path;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    string DefaultAutomaticBackupFolder1503 => IOPath.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "VersuzMusicPlanner", "Backups");

    string DefaultHookRecoveryFolder1503 => IOPath.Combine(AppStateFolder, "HookJobs");

    string CurrentProjectFolder1503
        => !string.IsNullOrWhiteSpace(_currentProjectPath)
            ? (IOPath.GetDirectoryName(_currentProjectPath) ?? "")
            : "";

    string ResolveRollingBackupFolder1503(string projectPath)
    {
        if (!_settings.RollingBackupFollowsProject && !string.IsNullOrWhiteSpace(_settings.RollingProjectBackupFolder))
            return Environment.ExpandEnvironmentVariables(_settings.RollingProjectBackupFolder.Trim());

        var projectFolder = IOPath.GetDirectoryName(projectPath);
        if (string.IsNullOrWhiteSpace(projectFolder)) projectFolder = AppStateFolder;
        return IOPath.Combine(projectFolder, "Backups");
    }

    string ResolveHookRecoveryFolder1503()
        => !string.IsNullOrWhiteSpace(_settings.HookRecoveryFolder)
            ? Environment.ExpandEnvironmentVariables(_settings.HookRecoveryFolder.Trim())
            : DefaultHookRecoveryFolder1503;

    void InitializeStorageSettings1503()
    {
        RefreshStorageSettings1503();
    }

    void RefreshStorageSettings1503()
    {
        if (CurrentProjectPath1503Edit is null) return;

        CurrentProjectPath1503Edit.Text = string.IsNullOrWhiteSpace(_currentProjectPath)
            ? "Nog geen .vmp-project opgeslagen/geopend"
            : _currentProjectPath;

        var preferred = !string.IsNullOrWhiteSpace(_settings.PreferredProjectFolder)
            ? _settings.PreferredProjectFolder
            : CurrentProjectFolder1503;
        ProjectFolder1503Edit.Text = preferred;

        RollingBackupFollowProject1503Check.IsChecked = _settings.RollingBackupFollowsProject;
        RollingBackupFolder1503Edit.Text = _settings.RollingBackupFollowsProject
            ? (!string.IsNullOrWhiteSpace(_currentProjectPath) ? ResolveRollingBackupFolder1503(_currentProjectPath) : "<projectmap>\\Backups")
            : _settings.RollingProjectBackupFolder;
        RollingBackupFolder1503Edit.IsEnabled = !_settings.RollingBackupFollowsProject;
        RollingBackupChoose1503Button.IsEnabled = !_settings.RollingBackupFollowsProject;

        var automatic = !string.IsNullOrWhiteSpace(_settings.AutomaticBackupFolder)
            ? _settings.AutomaticBackupFolder
            : (BackupFolderEdit?.Text?.Trim() ?? "");
        if (string.IsNullOrWhiteSpace(automatic)) automatic = DefaultAutomaticBackupFolder1503;
        AutomaticBackupFolder1503Edit.Text = automatic;

        HookRecoveryFolder1503Edit.Text = !string.IsNullOrWhiteSpace(_settings.HookRecoveryFolder)
            ? _settings.HookRecoveryFolder
            : DefaultHookRecoveryFolder1503;

        ProjectIdentity1503Text.Text = $"Project-ID: {_settings.ProjectId} • deze identiteit blijft behouden bij verplaatsen";
    }

    void SaveStorageSettingsFromUi1503()
    {
        if (ProjectFolder1503Edit is null) return;

        _settings.PreferredProjectFolder = ProjectFolder1503Edit.Text.Trim();
        _settings.RollingBackupFollowsProject = RollingBackupFollowProject1503Check.IsChecked == true;
        _settings.RollingProjectBackupFolder = _settings.RollingBackupFollowsProject
            ? ""
            : RollingBackupFolder1503Edit.Text.Trim();
        _settings.AutomaticBackupFolder = AutomaticBackupFolder1503Edit.Text.Trim();
        _settings.HookRecoveryFolder = HookRecoveryFolder1503Edit.Text.Trim();

        if (string.IsNullOrWhiteSpace(_settings.ProjectId))
            _settings.ProjectId = Guid.NewGuid().ToString("N");

        if (BackupFolderEdit is not null)
            BackupFolderEdit.Text = _settings.AutomaticBackupFolder;
    }

    string? PickFolder1503(string current, string description)
    {
        using var dlg = new WinForms.FolderBrowserDialog
        {
            Description = description,
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };
        try
        {
            if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current))
                dlg.SelectedPath = current;
        }
        catch { }
        return dlg.ShowDialog() == WinForms.DialogResult.OK ? dlg.SelectedPath : null;
    }

    void ChooseProjectFolder1503_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder1503(ProjectFolder1503Edit.Text, "Kies de map waarin Rotation One-projecten (.vmp) worden bewaard");
        if (folder is not null) ProjectFolder1503Edit.Text = folder;
    }

    void RollingBackupFollowProject1503_Changed(object sender, RoutedEventArgs e)
    {
        if (RollingBackupFolder1503Edit is null) return;
        var follows = RollingBackupFollowProject1503Check.IsChecked == true;
        RollingBackupFolder1503Edit.IsEnabled = !follows;
        RollingBackupChoose1503Button.IsEnabled = !follows;
        if (follows)
            RollingBackupFolder1503Edit.Text = !string.IsNullOrWhiteSpace(_currentProjectPath)
                ? IOPath.Combine(CurrentProjectFolder1503, "Backups")
                : "<projectmap>\\Backups";
        else if (string.IsNullOrWhiteSpace(RollingBackupFolder1503Edit.Text) || RollingBackupFolder1503Edit.Text.StartsWith("<", StringComparison.Ordinal))
            RollingBackupFolder1503Edit.Text = !string.IsNullOrWhiteSpace(_currentProjectPath)
                ? IOPath.Combine(CurrentProjectFolder1503, "Backups")
                : DefaultAutomaticBackupFolder1503;
    }

    void ChooseRollingBackupFolder1503_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder1503(RollingBackupFolder1503Edit.Text, "Kies de map voor volledige roterende .vmp-backups");
        if (folder is not null) RollingBackupFolder1503Edit.Text = folder;
    }

    void BackupFolderEdit_TextChanged1503(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (AutomaticBackupFolder1503Edit is null || BackupFolderEdit is null) return;
        if (!string.Equals(AutomaticBackupFolder1503Edit.Text, BackupFolderEdit.Text, StringComparison.Ordinal))
            AutomaticBackupFolder1503Edit.Text = BackupFolderEdit.Text;
    }

    void AutomaticBackupFolder1503Edit_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (AutomaticBackupFolder1503Edit is null || BackupFolderEdit is null) return;
        if (!string.Equals(BackupFolderEdit.Text, AutomaticBackupFolder1503Edit.Text, StringComparison.Ordinal))
            BackupFolderEdit.Text = AutomaticBackupFolder1503Edit.Text;
    }

    void ChooseAutomaticBackupFolder1503_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder1503(AutomaticBackupFolder1503Edit.Text, "Kies de map voor automatische veiligheidsbackups");
        if (folder is not null) AutomaticBackupFolder1503Edit.Text = folder;
    }

    void ChooseHookRecoveryFolder1503_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder1503(HookRecoveryFolder1503Edit.Text, "Kies de map voor hookjob-checkpoints en herstelstatus");
        if (folder is not null) HookRecoveryFolder1503Edit.Text = folder;
    }

    void ResetHookRecoveryFolder1503_Click(object sender, RoutedEventArgs e)
    {
        HookRecoveryFolder1503Edit.Text = DefaultHookRecoveryFolder1503;
    }

    void ApplyStorageSettings1503_Click(object sender, RoutedEventArgs e)
    {
        if (IsHookWorkActive1501)
        {
            WpfMessageBox.Show("Wacht tot de actieve hookjob klaar of gestopt is voordat je opslagpaden wijzigt. Zo kan geen checkpoint tijdens het verplaatsen naar twee mappen tegelijk worden geschreven.", "Project & opslag", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var oldAutomatic = !string.IsNullOrWhiteSpace(_settings.AutomaticBackupFolder)
                ? _settings.AutomaticBackupFolder
                : (BackupFolderEdit?.Text?.Trim() ?? DefaultAutomaticBackupFolder1503);
            var oldHook = ResolveHookRecoveryFolder1503();
            var oldRolling = !string.IsNullOrWhiteSpace(_currentProjectPath)
                ? ResolveRollingBackupFolder1503(_currentProjectPath)
                : "";

            SaveStorageSettingsFromUi1503();

            var newAutomatic = _settings.AutomaticBackupFolder;
            var newHook = ResolveHookRecoveryFolder1503();
            var newRolling = !string.IsNullOrWhiteSpace(_currentProjectPath)
                ? ResolveRollingBackupFolder1503(_currentProjectPath)
                : "";

            if (!string.IsNullOrWhiteSpace(newAutomatic)) Directory.CreateDirectory(newAutomatic);
            if (!string.IsNullOrWhiteSpace(newRolling)) Directory.CreateDirectory(newRolling);
            if (!string.IsNullOrWhiteSpace(newHook)) Directory.CreateDirectory(newHook);

            // Als de gebruiker een map wijzigt, nemen we de bestaande relevante
            // veiligheidsbestanden mee. Zo betekent 'map wijzigen' ook echt verplaatsen.
            MigrateStorageFiles1503(oldAutomatic, newAutomatic, "VersuzPlanner_AutoBackup_*.json");
            MigrateStorageFiles1503(oldHook, newHook, "active-hook-job.json*");
            if (!string.IsNullOrWhiteSpace(_currentProjectPath))
            {
                var baseName = IOPath.GetFileNameWithoutExtension(_currentProjectPath);
                MigrateStorageFiles1503(oldRolling, newRolling, $"{baseName}*.vmp");
            }

            if (!string.IsNullOrWhiteSpace(_currentProjectPath))
                SaveProjectToPath(_currentProjectPath, false);

            RefreshStorageSettings1503();
            StorageStatus1503Text.Text = "Project- en opslaginstellingen opgeslagen. Bestaande backups/checkpoints zijn waar nodig mee verplaatst.";
        }
        catch (Exception ex)
        {
            StorageStatus1503Text.Text = "Opslaginstellingen konden niet worden opgeslagen: " + ex.Message;
        }
    }

    static void MigrateStorageFiles1503(string? sourceFolder, string? destinationFolder, string pattern)
    {
        if (string.IsNullOrWhiteSpace(sourceFolder) || string.IsNullOrWhiteSpace(destinationFolder)) return;
        try
        {
            sourceFolder = IOPath.GetFullPath(Environment.ExpandEnvironmentVariables(sourceFolder));
            destinationFolder = IOPath.GetFullPath(Environment.ExpandEnvironmentVariables(destinationFolder));
            if (sourceFolder.Equals(destinationFolder, StringComparison.OrdinalIgnoreCase)) return;
            if (!Directory.Exists(sourceFolder)) return;
            Directory.CreateDirectory(destinationFolder);
            foreach (var file in Directory.GetFiles(sourceFolder, pattern))
            {
                try
                {
                    var target = IOPath.Combine(destinationFolder, IOPath.GetFileName(file));
                    File.Copy(file, target, true);
                    File.Delete(file);
                }
                catch { /* Eén vergrendeld oud backupbestand mag de nieuwe instelling niet blokkeren. */ }
            }
        }
        catch { }
    }

    void MoveCurrentProject1503_Click(object sender, RoutedEventArgs e)
    {
        if (IsHookWorkActive1501)
        {
            WpfMessageBox.Show("Stop of voltooi eerst de actieve hookjob. Daarna kan Rotation One het project en de herstelstatus veilig samen verplaatsen.", "Project verplaatsen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (string.IsNullOrWhiteSpace(_currentProjectPath) || !File.Exists(_currentProjectPath))
        {
            WpfMessageBox.Show("Sla het project eerst één keer op als .vmp. Daarna kan Rotation One het vanuit Settings veilig verplaatsen.", "Project verplaatsen", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var destinationFolder = ProjectFolder1503Edit.Text.Trim();
        if (string.IsNullOrWhiteSpace(destinationFolder))
        {
            destinationFolder = PickFolder1503(CurrentProjectFolder1503, "Kies de nieuwe projectmap") ?? "";
            if (destinationFolder.Length == 0) return;
            ProjectFolder1503Edit.Text = destinationFolder;
        }

        try
        {
            destinationFolder = IOPath.GetFullPath(Environment.ExpandEnvironmentVariables(destinationFolder));
            Directory.CreateDirectory(destinationFolder);
            var oldPath = IOPath.GetFullPath(_currentProjectPath);
            var newPath = IOPath.Combine(destinationFolder, IOPath.GetFileName(oldPath));
            if (oldPath.Equals(newPath, StringComparison.OrdinalIgnoreCase))
            {
                StorageStatus1503Text.Text = "Het project staat al in deze map.";
                return;
            }

            if (File.Exists(newPath))
            {
                var overwrite = WpfMessageBox.Show(
                    $"Er bestaat al een project met deze naam in:\n{destinationFolder}\n\nOverschrijven?",
                    "Project verplaatsen", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (overwrite != MessageBoxResult.Yes) return;
            }

            SaveStorageSettingsFromUi1503();
            _settings.PreferredProjectFolder = destinationFolder;
            var oldRollingFolder = _settings.RollingBackupFollowsProject
                ? IOPath.Combine(IOPath.GetDirectoryName(oldPath) ?? AppStateFolder, "Backups")
                : ResolveRollingBackupFolder1503(oldPath);

            // Eerst volledig en geverifieerd op de nieuwe locatie opslaan. Pas daarna
            // wordt het oude .vmp verwijderd. Bij een fout blijft het origineel bestaan.
            SaveProjectToPath(newPath, false);
            UpdateHookJobProjectIdentity1503(oldPath, newPath);
            var newRollingFolder = ResolveRollingBackupFolder1503(newPath);
            if (_settings.RollingBackupFollowsProject)
            {
                var baseName = IOPath.GetFileNameWithoutExtension(oldPath);
                MigrateStorageFiles1503(oldRollingFolder, newRollingFolder, $"{baseName}*.vmp");
            }
            CreateRollingProjectBackup(newPath);

            try
            {
                if (File.Exists(oldPath)) File.Delete(oldPath);
            }
            catch (Exception deleteEx)
            {
                StorageStatus1503Text.Text = $"Project staat nu op de nieuwe locatie. Het oude .vmp kon niet automatisch worden verwijderd: {deleteEx.Message}";
                RefreshStorageSettings1503();
                return;
            }

            RefreshStorageSettings1503();
            StorageStatus1503Text.Text = $"Project veilig verplaatst naar {newPath}";
        }
        catch (Exception ex)
        {
            WpfMessageBox.Show("Project verplaatsen is mislukt. Het bestaande project is niet bewust verwijderd.\n\n" + ex.Message, "Project verplaatsen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    void OpenStorageFolder1503(string? folder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder)) return;
            folder = Environment.ExpandEnvironmentVariables(folder);
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex) { StorageStatus1503Text.Text = "Map openen mislukt: " + ex.Message; }
    }

    void OpenProjectFolder1503_Click(object sender, RoutedEventArgs e)
        => OpenStorageFolder1503(!string.IsNullOrWhiteSpace(_currentProjectPath) ? CurrentProjectFolder1503 : ProjectFolder1503Edit.Text);

    void OpenRollingBackupFolder1503_Click(object sender, RoutedEventArgs e)
    {
        SaveStorageSettingsFromUi1503();
        if (!string.IsNullOrWhiteSpace(_currentProjectPath)) OpenStorageFolder1503(ResolveRollingBackupFolder1503(_currentProjectPath));
        else OpenStorageFolder1503(RollingBackupFolder1503Edit.Text.Replace("<projectmap>\\Backups", DefaultAutomaticBackupFolder1503));
    }

    void OpenAutomaticBackupFolder1503_Click(object sender, RoutedEventArgs e)
        => OpenStorageFolder1503(AutomaticBackupFolder1503Edit.Text);

    void OpenHookRecoveryFolder1503_Click(object sender, RoutedEventArgs e)
        => OpenStorageFolder1503(HookRecoveryFolder1503Edit.Text);
}

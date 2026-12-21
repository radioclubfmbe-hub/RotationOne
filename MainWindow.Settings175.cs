using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    void LoadMetadataSyncSettings175()
    {
        if (AutoMmdMetadataSyncCheck is null) return;
        AutoMmdMetadataSyncCheck.IsChecked = _settings.AutoSyncMmdOnMetadataChange;
        AutoId3MetadataSyncCheck.IsChecked = _settings.AutoSyncId3OnMetadataChange;
        SyncOriginalMairListFilesCheck.IsChecked = _settings.SyncOriginalMairListSourceFiles;
        ForceMmdMasterDbExportCheck.IsChecked = _settings.ForceMmdMasterExportForMairListDbSongs;
        RetryLockedId3Check.IsChecked = _settings.RetryLockedFileTags;
        if (MetadataSyncStatusText is not null)
            MetadataSyncStatusText.Text = _settings.SyncOriginalMairListSourceFiles
                ? "Automatische writeback actief voor bereikbare originele mAirList-bronbestanden én Rotation One-bestanden. De .mldb blijft alleen-lezen."
                : "Automatische writeback is beperkt tot lokale/Rotation One-bestanden. De .mldb blijft alleen-lezen.";
    }

    void SaveMetadataSyncSettings175(bool persistProject = false)
    {
        if (AutoMmdMetadataSyncCheck is not null) _settings.AutoSyncMmdOnMetadataChange = AutoMmdMetadataSyncCheck.IsChecked == true;
        if (AutoId3MetadataSyncCheck is not null) _settings.AutoSyncId3OnMetadataChange = AutoId3MetadataSyncCheck.IsChecked == true;
        if (SyncOriginalMairListFilesCheck is not null) _settings.SyncOriginalMairListSourceFiles = SyncOriginalMairListFilesCheck.IsChecked == true;
        if (ForceMmdMasterDbExportCheck is not null) _settings.ForceMmdMasterExportForMairListDbSongs = ForceMmdMasterDbExportCheck.IsChecked == true;
        if (RetryLockedId3Check is not null) _settings.RetryLockedFileTags = RetryLockedId3Check.IsChecked == true;

        if (!_settings.RetryLockedFileTags)
        {
            _fileTagRetryTimer.Stop();
            _fileTagRetrySongIds.Clear();
            _fileTagRetryCounts.Clear();
        }

        if (persistProject && !string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
    }

    void SaveMetadataSyncSettings175_Click(object sender, RoutedEventArgs e)
    {
        SaveMetadataSyncSettings175(true);
        if (MetadataSyncStatusText is not null)
            MetadataSyncStatusText.Text = $"Opgeslagen • MMD automatisch: {(_settings.AutoSyncMmdOnMetadataChange ? "ja" : "nee")} • ID3 automatisch: {(_settings.AutoSyncId3OnMetadataChange ? "ja" : "nee")} • originele mAirList-audio: {(_settings.SyncOriginalMairListSourceFiles ? "ja" : "nee")} • DB-songs via F+MMD: {(_settings.ForceMmdMasterExportForMairListDbSongs ? "ja" : "nee")}.";
        StatusText.Text = "Automatische MMD/ID3-writeback instellingen opgeslagen.";
    }

    void DatabaseSongsGrid_CellEditEnding175(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Row?.Item is not VersuzMusicPlanner.Models.Song song) return;
        MarkProjectDirty1515();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _databaseFolderIndexDirty = true;
            QueueMmdSync(song);
            try { DatabaseSongsGrid.Items.Refresh(); } catch { }
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    void LoadWorkspaceSettings175()
    {
        if (UniversalPanelPopoutCheck is null) return;
        UniversalPanelPopoutCheck.IsChecked = VersuzMusicPlanner.Services.LocalProfileService1510.Current.UniversalPanelPopoutEnabled;
        DetachedPanelsMaximizedCheck.IsChecked = VersuzMusicPlanner.Services.LocalProfileService1510.Current.DetachedPanelsOpenMaximized;
    }

    void SaveWorkspaceSettings175(bool persistProject = false)
    {
        var localProfile = VersuzMusicPlanner.Services.LocalProfileService1510.Current;
        if (UniversalPanelPopoutCheck is not null) localProfile.UniversalPanelPopoutEnabled = UniversalPanelPopoutCheck.IsChecked == true;
        if (DetachedPanelsMaximizedCheck is not null) localProfile.DetachedPanelsOpenMaximized = DetachedPanelsMaximizedCheck.IsChecked == true;
        VersuzMusicPlanner.Services.LocalProfileService1510.Save();
        // Runtime spiegelen voor oudere code, maar in servermodus NIET meer als centrale projectvoorkeur opslaan.
        _settings.UniversalPanelPopoutEnabled = localProfile.UniversalPanelPopoutEnabled;
        _settings.DetachedPanelsOpenMaximized = localProfile.DetachedPanelsOpenMaximized;
        if (localProfile.UniversalPanelPopoutEnabled) InitializeUniversalPanelWorkspaces175();

        if (persistProject && !RemoteClientService1505.IsRemoteSession && !string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
    }

    void SaveWorkspaceSettings175_Click(object sender, RoutedEventArgs e)
    {
        SaveWorkspaceSettings175(true);
        StatusText.Text = VersuzMusicPlanner.Services.LocalProfileService1510.Current.UniversalPanelPopoutEnabled
            ? "Universele paneel-popout is actief. Gebruik ⛶ op kaarten of rechtermuisknop op tabellen/lijsten/tijdlijnen."
            : "Universele paneel-popout uitgeschakeld voor nieuwe acties; reeds losgemaakte vensters blijven actief tot je ze sluit.";
    }
}

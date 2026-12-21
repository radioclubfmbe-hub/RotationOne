using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using VersuzMusicPlanner.Services;
using VersuzMusicPlanner.Models;
using System.Linq;

namespace VersuzMusicPlanner;

public partial class LocalProfileWindow1510 : Window
{
    public LocalProfileWindow1510()
    {
        InitializeComponent();
        var p = LocalProfileService1510.Current;
        ProfileInfoText.Text = $"Gebruiker: {p.UserName}  •  Computer: {Environment.MachineName}  •  Server: {(string.IsNullOrWhiteSpace(p.ServerAddress) ? "lokaal" : p.ServerAddress)}";
        LocalDatabaseEdit.Text = p.LocalDatabasePath;
        UseServerDatabaseCheck.IsChecked = p.UseServerMairListDatabaseWhenRemote;
        ReadOnlyDatabaseCheck.IsChecked = p.LocalMairListReadOnly;
        LocalMappingsEdit.Text = string.Join(Environment.NewLine, p.LocalAudioPathMappings.Where(x => x.Enabled).Select(x => $"{x.SourceRoot} => {x.LocalRoot}"));
        CacheRootEdit.Text = p.CacheRoot;
        RememberWindowCheck.IsChecked = p.RememberWindowPlacement;
        StartMaximizedCheck.IsChecked = p.StartMaximized;
        PreferLocalAudioCheck.IsChecked = p.PreferLocalAudioWhenAvailable;
        UniversalPopoutCheck.IsChecked = p.UniversalPanelPopoutEnabled;
        DetachedMaxCheck.IsChecked = p.DetachedPanelsOpenMaximized;
        FastRemoteOpenCheck.IsChecked = p.FastRemoteOpen;
        SaveOnlyChangedCheck.IsChecked = p.SaveOnlyWhenProjectChanged;
    }


    void ChooseDatabase_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "mAirList database (*.mldb)|*.mldb|Alle bestanden|*.*", FileName = LocalDatabaseEdit.Text };
        if (d.ShowDialog(this) == true) LocalDatabaseEdit.Text = d.FileName;
    }

    void ChooseCache_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Kies lokale Rotation One-cachemap" };
        if (!string.IsNullOrWhiteSpace(CacheRootEdit.Text) && Directory.Exists(CacheRootEdit.Text)) d.InitialDirectory = CacheRootEdit.Text;
        if (d.ShowDialog(this) == true) CacheRootEdit.Text = d.FolderName;
    }

    void OpenProfileFolder_Click(object sender, RoutedEventArgs e)
    {
        var path = LocalProfileService1510.CurrentProfilePath;
        if (string.IsNullOrWhiteSpace(path)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Process.Start(new ProcessStartInfo("explorer.exe", Path.GetDirectoryName(path)!) { UseShellExecute = true });
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var p = LocalProfileService1510.Current;
        p.LocalDatabasePath = LocalDatabaseEdit.Text.Trim();
        p.UseServerMairListDatabaseWhenRemote = UseServerDatabaseCheck.IsChecked == true;
        p.LocalMairListReadOnly = ReadOnlyDatabaseCheck.IsChecked == true;
        p.LocalAudioPathMappings = ParseMappings(LocalMappingsEdit.Text);
        p.CacheRoot = CacheRootEdit.Text.Trim();
        p.RememberWindowPlacement = RememberWindowCheck.IsChecked == true;
        p.StartMaximized = StartMaximizedCheck.IsChecked == true;
        p.PreferLocalAudioWhenAvailable = PreferLocalAudioCheck.IsChecked == true;
        p.UniversalPanelPopoutEnabled = UniversalPopoutCheck.IsChecked == true;
        p.DetachedPanelsOpenMaximized = DetachedMaxCheck.IsChecked == true;
        p.FastRemoteOpen = FastRemoteOpenCheck.IsChecked == true;
        p.SaveOnlyWhenProjectChanged = SaveOnlyChangedCheck.IsChecked == true;
        LocalProfileService1510.Save();
        DialogResult = true;
        Close();
    }
    static System.Collections.Generic.List<PathMapping> ParseMappings(string text)
    {
        var result = new System.Collections.Generic.List<PathMapping>();
        foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split(new[] { "=>" }, 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1])) continue;
            result.Add(new PathMapping { Enabled = true, SourceRoot = parts[0], LocalRoot = parts[1], Description = "Lokaal profiel 1.5.23" });
        }
        return result;
    }

    void Cancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
}

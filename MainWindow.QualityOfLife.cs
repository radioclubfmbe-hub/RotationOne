using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    private DispatcherTimer? _autoSaveTimer;

    private void InitializeQualityOfLife()
    {
        PreviewKeyDown += MainWindow_QualityOfLifePreviewKeyDown;
        InitializeIntegratedServer();

        _autoSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(3)
        };
        _autoSaveTimer.Tick += (_, _) => RunSafeAutoSave();
        _autoSaveTimer.Start();
    }

    private void MainWindow_QualityOfLifePreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            if (e.Key == Key.S)
            {
                e.Handled = true;
                SaveProject_Click(this, new RoutedEventArgs());
                return;
            }
            if (e.Key == Key.O)
            {
                e.Handled = true;
                LoadProject_Click(this, new RoutedEventArgs());
                return;
            }
        }
    }

    private void RunSafeAutoSave()
    {
        if (string.IsNullOrWhiteSpace(_currentProjectPath)) return;
        try
        {
            SaveProjectToPath(_currentProjectPath, false);
            StatusText.Text = $"●  Auto-save voltooid ({DateTime.Now:HH:mm:ss})";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Auto-save overgeslagen: {ex.Message}");
        }
    }
}

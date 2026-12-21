using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    // 1.4.67 – Caliope-achtige Hook-bibliotheek/preview binnen de Rotation One-database.
    readonly MediaPlayer _hookPreviewPlayer = new();
    double _hookPreviewCursorSeconds;
    double _hookPreviewWindowStart;
    double _hookPreviewWindowEnd = 1;

    void RefreshHooksDatabaseNodeHeader()
    {
        if (FolderTree is null) return;
        TreeViewItem? Find(ItemsControl parent)
        {
            foreach (var raw in parent.Items)
            {
                if (raw is not TreeViewItem item) continue;
                if (string.Equals(item.Tag?.ToString(), "__HOOKS__", StringComparison.OrdinalIgnoreCase)) return item;
                var nested = Find(item);
                if (nested is not null) return nested;
            }
            return null;
        }

        var node = Find(FolderTree);
        if (node is not null) node.Header = $"HOOKS ({_songs.Count(x => x.HasHook)})";
    }

    void ShowHooksDatabase_Click(object sender, RoutedEventArgs e)
    {
        if (FolderTree is null) return;
        TreeViewItem? Find(ItemsControl parent)
        {
            foreach (var raw in parent.Items)
            {
                if (raw is not TreeViewItem item) continue;
                if (string.Equals(item.Tag?.ToString(), "__HOOKS__", StringComparison.OrdinalIgnoreCase)) return item;
                var nested = Find(item);
                if (nested is not null) return nested;
            }
            return null;
        }

        var node = Find(FolderTree);
        if (node is null)
        {
            RefreshFolderTree();
            node = Find(FolderTree);
        }
        if (node is not null)
        {
            node.IsSelected = true;
            node.BringIntoView();
            ApplyDatabaseFilter();
        }
    }

    void RefreshHookInspector(Song? song)
    {
        if (HookEditorSongText is null) return;
        if (song is null)
        {
            HookEditorSongText.Text = "Selecteer één song";
            HookEditorStatusText.Text = "Hooks worden als aparte bibliotheekweergave zichtbaar zodra Hook In en Hook Out bestaan.";
            HookInValueText.Text = "—";
            HookFadeValueText.Text = "—";
            HookOutValueText.Text = "—";
            HookDurationValueText.Text = "—";
            HookAnalysisValueText.Text = "—";
            HookMp3ValueText.Text = "—";
            HookMmdValueText.Text = "—";
            HookPreviewStatusText.Text = "Geen hook geselecteerd.";
            HookPreviewCanvas?.Children.Clear();
            return;
        }

        HookEditorSongText.Text = song.Display;
        HookInValueText.Text = song.HookInText;
        HookFadeValueText.Text = song.HookFadeText;
        HookOutValueText.Text = song.HookOutText;
        HookDurationValueText.Text = song.HookDurationText;
        HookAnalysisValueText.Text = string.IsNullOrWhiteSpace(song.HookAnalysisMethod)
            ? "Nog niet automatisch geanalyseerd"
            : $"{song.HookAnalysisMethod} • score {song.HookAnalysisScore:0.000}" + (song.HookAnalyzedUtc.HasValue ? $" • {song.HookAnalyzedUtc.Value.ToLocalTime():dd/MM/yyyy HH:mm}" : "");
        HookMp3ValueText.Text = string.IsNullOrWhiteSpace(song.HookExportFileName) ? "Nog geen hook-MP3" : song.HookExportFileName;
        HookMmdValueText.Text = string.IsNullOrWhiteSpace(song.HookExportFileName)
            ? "Wordt samen met de hook-MP3 gemaakt"
            : File.Exists(song.HookExportFileName + ".mmd") ? song.HookExportFileName + ".mmd" : "MMD ontbreekt – klik MP3 + MMD maken";
        HookEditorStatusText.Text = song.HasHook
            ? $"HOOK aanwezig • {song.HookExportStatus} • {song.HookMmdStatus}"
            : "Nog geen geldige Hook In/Out. Klik ‘Auto analyseren’ of zet de markers handmatig.";

        var range = HookAudioService.ReadHookRange(song, 10);
        if (range is not null && (_hookPreviewCursorSeconds < range.Value.In - 20 || _hookPreviewCursorSeconds > range.Value.Out + 20))
            _hookPreviewCursorSeconds = range.Value.In;
        DrawHookPreview();
    }

    (double Start, double End) GetHookPreviewWindow(Song song, WaveformData waveform)
    {
        var total = Math.Max(0.01, waveform.DurationSeconds > 0 ? waveform.DurationSeconds : song.Duration.TotalSeconds);
        var range = HookAudioService.ReadHookRange(song, 10);
        if (range is null)
        {
            var center = Math.Clamp(_hookPreviewCursorSeconds > 0 ? _hookPreviewCursorSeconds : total * 0.5, 0, total);
            return (Math.Max(0, center - 12), Math.Min(total, center + 12));
        }

        var padding = Math.Max(3.0, Math.Min(8.0, (range.Value.Out - range.Value.In) * 0.7));
        var start = Math.Max(0, range.Value.In - padding);
        var end = Math.Min(total, range.Value.Out + padding);
        if (end - start < 12)
        {
            var extra = (12 - (end - start)) / 2.0;
            start = Math.Max(0, start - extra);
            end = Math.Min(total, end + extra);
        }
        return (start, Math.Max(start + 0.1, end));
    }

    void DrawHookPreview()
    {
        if (HookPreviewCanvas is null) return;
        HookPreviewCanvas.Children.Clear();
        var song = _selectedSong;
        if (song is null)
        {
            HookPreviewStatusText.Text = "Selecteer een song.";
            return;
        }
        if (!_waveformCache.TryGetValue(song.Id, out var waveform) || waveform.Length == 0)
        {
            HookPreviewStatusText.Text = "Waveform wordt geladen…";
            return;
        }

        var width = Math.Max(520, HookPreviewCanvas.ActualWidth > 20 ? HookPreviewCanvas.ActualWidth : 720);
        var height = Math.Max(130, HookPreviewCanvas.ActualHeight > 20 ? HookPreviewCanvas.ActualHeight : 190);
        var (start, end) = GetHookPreviewWindow(song, waveform);
        _hookPreviewWindowStart = start;
        _hookPreviewWindowEnd = end;
        var span = Math.Max(0.01, end - start);
        var mid = height / 2.0;
        var amp = Math.Max(20, height * 0.40);

        double XFor(double seconds) => Math.Clamp((seconds - start) / span, 0, 1) * width;

        // Hookgebied visueel markeren zoals in gespecialiseerde radio-editors.
        var hookRange = HookAudioService.ReadHookRange(song, 10);
        if (hookRange is not null)
        {
            var x1 = XFor(hookRange.Value.In);
            var x2 = XFor(hookRange.Value.Out);
            var zone = new System.Windows.Shapes.Rectangle
            {
                Width = Math.Max(1, x2 - x1),
                Height = height,
                Fill = new SolidColorBrush(Color.FromArgb(45, 99, 102, 241)),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(zone, x1);
            Canvas.SetTop(zone, 0);
            HookPreviewCanvas.Children.Add(zone);
        }

        var total = Math.Max(0.01, waveform.DurationSeconds);
        var steps = Math.Max(160, Math.Min(700, (int)Math.Round(width / 2.0)));
        for (var px = 0; px < steps; px++)
        {
            var seconds = start + (px / (double)Math.Max(1, steps - 1)) * span;
            var index = Math.Clamp((int)Math.Round(seconds / total * Math.Max(0, waveform.Length - 1)), 0, Math.Max(0, waveform.Length - 1));
            var peak = Math.Max(Math.Abs(waveform.LeftMin[index]), Math.Abs(waveform.LeftMax[index]));
            if (waveform.Channels > 1 && waveform.RightMin.Length > index && waveform.RightMax.Length > index)
                peak = Math.Max(peak, Math.Max(Math.Abs(waveform.RightMin[index]), Math.Abs(waveform.RightMax[index])));
            var x = px / (double)Math.Max(1, steps - 1) * width;
            HookPreviewCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x,
                X2 = x,
                Y1 = mid - peak * amp,
                Y2 = mid + peak * amp,
                Stroke = new SolidColorBrush(Color.FromRgb(72, 162, 220)),
                StrokeThickness = 1,
                IsHitTestVisible = false
            });
        }

        void Marker(string name, Color color)
        {
            var marker = FindHookMarker(song, name);
            if (marker is null || marker.Seconds < start || marker.Seconds > end) return;
            var x = XFor(marker.Seconds);
            HookPreviewCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x,
                X2 = x,
                Y1 = 0,
                Y2 = height,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = 2,
                IsHitTestVisible = false
            });
            var label = new TextBlock
            {
                Text = name,
                Foreground = new SolidColorBrush(color),
                Background = new SolidColorBrush(Color.FromArgb(210, 9, 16, 30)),
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(3, 1, 3, 1),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(label, Math.Min(Math.Max(0, x + 3), Math.Max(0, width - 75)));
            Canvas.SetTop(label, name.Equals("Hook Out", StringComparison.OrdinalIgnoreCase) ? 24 : name.Equals("Hook Fade", StringComparison.OrdinalIgnoreCase) ? 46 : 2);
            HookPreviewCanvas.Children.Add(label);
        }

        Marker("Hook In", Color.FromRgb(74, 222, 128));
        Marker("Hook Fade", Color.FromRgb(250, 204, 21));
        Marker("Hook Out", Color.FromRgb(248, 113, 113));

        if (_hookPreviewCursorSeconds >= start && _hookPreviewCursorSeconds <= end)
        {
            var x = XFor(_hookPreviewCursorSeconds);
            HookPreviewCanvas.Children.Add(new System.Windows.Shapes.Line
            {
                X1 = x,
                X2 = x,
                Y1 = 0,
                Y2 = height,
                Stroke = Brushes.White,
                StrokeThickness = 1.2,
                IsHitTestVisible = false
            });
        }

        HookPreviewStatusText.Text = $"Preview {TimeSpan.FromSeconds(start):mm\\:ss\\.fff} – {TimeSpan.FromSeconds(end):mm\\:ss\\.fff} • klik = cursor • dubbelklik = bron vanaf cursor afspelen";
        HookCursorText.Text = $"Cursor {TimeSpan.FromSeconds(Math.Max(0, _hookPreviewCursorSeconds)):mm\\:ss\\.fff}";
    }

    void HookPreviewCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawHookPreview();

    void HookPreviewCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_selectedSong is null || HookPreviewCanvas is null) return;
        var width = Math.Max(1, HookPreviewCanvas.ActualWidth);
        var x = Math.Clamp(e.GetPosition(HookPreviewCanvas).X, 0, width);
        _hookPreviewCursorSeconds = _hookPreviewWindowStart + x / width * Math.Max(0.01, _hookPreviewWindowEnd - _hookPreviewWindowStart);
        _playheadSeconds = _hookPreviewCursorSeconds;
        DrawHookPreview();
        UpdateDatabasePlayheadOverlay(false);
        if (e.ClickCount >= 2) SetDatabasePlayhead(_hookPreviewCursorSeconds, true);
    }

    void HookSetMarkerAtCursor_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSong is null || sender is not Button button || button.Tag?.ToString() is not string name) return;
        var duration = Math.Max(0.1, GetDatabaseWaveformDuration());
        var seconds = Math.Clamp(_hookPreviewCursorSeconds, 0, duration);
        var marker = FindHookMarker(_selectedSong, name);
        if (marker is null)
        {
            marker = new CueMarker { Name = name, Source = "Rotation One Hook Editor" };
            _selectedSong.CueMarkers.Add(marker);
        }
        marker.Seconds = seconds;
        marker.Source = "Rotation One Hook Editor";

        var hookIn = FindHookMarker(_selectedSong, "Hook In");
        var hookOut = FindHookMarker(_selectedSong, "Hook Out");
        var hookFade = FindHookMarker(_selectedSong, "Hook Fade");
        if (hookIn is not null && hookOut is not null)
        {
            if (hookOut.Seconds <= hookIn.Seconds)
            {
                if (name.Equals("Hook In", StringComparison.OrdinalIgnoreCase)) hookOut.Seconds = Math.Min(duration, hookIn.Seconds + 10);
                else hookIn.Seconds = Math.Max(0, hookOut.Seconds - 10);
            }
            if (hookFade is null)
            {
                hookFade = new CueMarker { Name = "Hook Fade", Source = "Rotation One Hook Editor", Seconds = DefaultHookFadeStart(hookIn.Seconds, hookOut.Seconds) };
                _selectedSong.CueMarkers.Add(hookFade);
            }
            else if (hookFade.Seconds <= hookIn.Seconds || hookFade.Seconds >= hookOut.Seconds)
                hookFade.Seconds = DefaultHookFadeStart(hookIn.Seconds, hookOut.Seconds);
        }

        _selectedSong.HookAnalysisMethod = "Handmatig";
        _selectedSong.HookAnalysisScore = 0;
        _selectedSong.HookAnalyzedUtc = DateTime.UtcNow;
        InvalidateGeneratedHook(_selectedSong);
        QueueMmdSync(_selectedSong);
        CueMarkersGrid.Items.Refresh();
        DatabaseSongsGrid.Items.Refresh();
        RefreshHooksDatabaseNodeHeader();
        DrawWaveformMarkers();
        RefreshHookInspector(_selectedSong);
    }

    async void HookAnalyzeSelectedLibrary_Click(object sender, RoutedEventArgs e)
    {
        var song = _selectedSong;
        if (song is null) { WpfMessageBox.Show("Selecteer eerst één song.", "Hooks"); return; }
        try
        {
            HookEditorStatusText.Text = "Hook wordt geanalyseerd…";
            await EnsureAutoHookMarkersAsync(song, 10);
            await EnsureHookMp3Async(song, 10, false, forceRender: true);
            CueMarkersGrid.Items.Refresh();
            DatabaseSongsGrid.Items.Refresh();
            RefreshHooksDatabaseNodeHeader();
            DrawWaveformMarkers();
            RefreshHookInspector(song);
            StatusText.Text = $"Hookanalyse klaar voor {song.Display}: MP3 + MMD aangemaakt.";
        }
        catch (Exception ex)
        {
            HookEditorStatusText.Text = "Hookanalyse mislukt: " + ex.Message;
            WpfMessageBox.Show(ex.Message, "Hookanalyse", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    async void HookRenderSelectedLibrary_Click(object sender, RoutedEventArgs e)
    {
        var song = _selectedSong;
        if (song is null) { WpfMessageBox.Show("Selecteer eerst één song.", "Hooks"); return; }
        try
        {
            HookEditorStatusText.Text = "Hook-MP3 + MMD worden gemaakt…";
            await EnsureHookMp3Async(song, 10, true, forceRender: true);
            DatabaseSongsGrid.Items.Refresh();
            RefreshHooksDatabaseNodeHeader();
            RefreshHookInspector(song);
            StatusText.Text = $"Hook-MP3 en companion MMD klaar voor {song.Display}.";
        }
        catch (Exception ex)
        {
            HookEditorStatusText.Text = "Hookexport mislukt: " + ex.Message;
            WpfMessageBox.Show(ex.Message, "Hook MP3 + MMD", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    async void HookPlayRendered_Click(object sender, RoutedEventArgs e)
    {
        var song = _selectedSong;
        if (song is null) return;
        try
        {
            var file = await EnsureHookMp3Async(song, 10, true);
            _hookPreviewPlayer.Stop();
            _hookPreviewPlayer.Close();
            _hookPreviewPlayer.Open(new Uri(file, UriKind.Absolute));
            _hookPreviewPlayer.Play();
            HookEditorStatusText.Text = $"Speelt hook • {song.Display}";
            RefreshHookInspector(song);
        }
        catch (Exception ex) { HookEditorStatusText.Text = "Hook kon niet worden afgespeeld: " + ex.Message; }
    }

    void HookStopRendered_Click(object sender, RoutedEventArgs e)
    {
        try { _hookPreviewPlayer.Stop(); } catch { }
        if (HookEditorStatusText is not null) HookEditorStatusText.Text = "Hookpreview gestopt.";
    }

    void HookOpenCueEditor_Click(object sender, RoutedEventArgs e)
    {
        if (DatabaseDetailTabs is not null && DatabaseCueTab is not null)
        {
            DatabaseDetailTabs.SelectedItem = DatabaseCueTab;
            DatabaseCueTab.BringIntoView();
            if (_selectedSong is not null) CenterDatabaseWaveformOnSeconds(FindHookMarker(_selectedSong, "Hook In")?.Seconds ?? 0);
        }
    }

    void HookOpenExportFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = GetHookExportFolder();
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{folder}\"", UseShellExecute = true });
        }
        catch (Exception ex) { WpfMessageBox.Show(ex.Message, "Hookmap"); }
    }

    async void BackfillHookMmdLibrary_Click(object sender, RoutedEventArgs e)
    {
        var hooks = _songs.Where(x => x.HasHook).ToList();
        if (hooks.Count == 0) { WpfMessageBox.Show("Er zijn nog geen songs met Hook In/Out.", "Hook-MMD"); return; }
        var ok = 0;
        var failed = new List<string>();
        for (var i = 0; i < hooks.Count; i++)
        {
            var song = hooks[i];
            try
            {
                StatusText.Text = $"Hook-MMD bibliotheek {i + 1}/{hooks.Count} • {song.Display}";
                await EnsureHookMp3Async(song, 10, false);
                ok++;
            }
            catch (Exception ex) { failed.Add($"{song.Display}: {ex.Message}"); }
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        }
        DatabaseSongsGrid.Items.Refresh();
        RefreshHookInspector(_selectedSong);
        StatusText.Text = $"Hook-MMD bibliotheek klaar: {ok}/{hooks.Count}." + (failed.Count > 0 ? $" Eerste fout: {failed[0]}" : "");
        if (failed.Count > 0) WpfMessageBox.Show(StatusText.Text, "Hook-MMD", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}

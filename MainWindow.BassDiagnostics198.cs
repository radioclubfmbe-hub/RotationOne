using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    string _lastBassBackendArea198 = "Nog geen audio gestart";
    string _lastBassBackend198 = "onbekend";
    string _lastBassBackendReason198 = "";

    void RefreshBassRuntimeStatus198(bool showDetails)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Rotation One audio-engine diagnose");
        sb.AppendLine($"Proces: {(Environment.Is64BitProcess ? "x64" : "NIET x64")}");
        sb.AppendLine("Programmamap: " + AppContext.BaseDirectory);
        foreach (var name in new[] { "bass.dll", "bassmix.dll", "bass_fx.dll" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, name);
            sb.AppendLine($"{name}: {(File.Exists(path) ? "aanwezig" : "ONTBREEKT")}" + (File.Exists(path) ? $" ({new FileInfo(path).Length:N0} bytes)" : ""));
        }

        try
        {
            BassAudioRuntime197.EnsureInitialized();
            var bass = BassAudioRuntime197.VersionText();
            var mix = BassAudioRuntime197.MixerVersionText();
            var fx = BassAudioRuntime197.FxVersionText();
            BassStatusButton198.Content = $"Audio: BASS {bass} ✓";
            BassStatusButton198.Foreground = Brushes.LightGreen;
            BassStatusButton198.ToolTip = $"BASS runtime actief • bass {bass} • bassmix {mix} • bass_fx {fx}. Klik voor details.";
            sb.AppendLine("BASS init: OK");
            sb.AppendLine("bass.dll versie: " + bass);
            sb.AppendLine("bassmix.dll versie: " + mix);
            sb.AppendLine("bass_fx.dll versie: " + fx);
            sb.AppendLine($"Realtime buffer: {BassAudioRuntime197.ConfiguredBufferMs} ms");
            sb.AppendLine($"Updateperiode: {BassAudioRuntime197.ConfiguredUpdatePeriodMs} ms");
            sb.AppendLine($"Update-threads: {BassAudioRuntime197.ConfiguredUpdateThreads}");
            sb.AppendLine("Asynchroon bestandslezen: AAN");
            sb.AppendLine("Interactieve PRESCAN: UIT (fast path blijft actief)");
        }
        catch (Exception ex)
        {
            BassStatusButton198.Content = "Audio: BASS NIET ACTIEF ⚠";
            BassStatusButton198.Foreground = Brushes.OrangeRed;
            BassStatusButton198.ToolTip = "BASS initialisatie mislukt: " + ex.Message + " • Klik voor details.";
            sb.AppendLine("BASS init: MISLUKT");
            sb.AppendLine("Fout: " + ex.Message);
        }

        sb.AppendLine();
        sb.AppendLine("Laatste audio-actie:");
        sb.AppendLine("Onderdeel: " + _lastBassBackendArea198);
        sb.AppendLine("Werkelijke backend: " + _lastBassBackend198);
        if (!string.IsNullOrWhiteSpace(_lastBassBackendReason198)) sb.AppendLine("Fallbackreden: " + _lastBassBackendReason198);
        sb.AppendLine("Mix Editor backend: " + _multitrackPreview.BackendName);
        if (_bassDatabasePlayer.LastOpenMilliseconds > 0)
        {
            sb.AppendLine($"Laatste database-open/start: {_bassDatabasePlayer.LastOpenMilliseconds:0.0} ms / {_bassDatabasePlayer.LastPlayMilliseconds:0.0} ms");
            sb.AppendLine($"Database bufferherstel/stalls: {_bassDatabasePlayer.BufferUnderruns}");
        }
        if (_multitrackPreview.LastStartMilliseconds > 0)
            sb.AppendLine($"Laatste Mix Editor-start: {_multitrackPreview.LastStartMilliseconds:0.0} ms ({_multitrackPreview.LastSourceCount} bronnen)");
        if (!string.IsNullOrWhiteSpace(_multitrackPreview.LastBassFallbackReason)) sb.AppendLine("Mix BASS-fallbackreden: " + _multitrackPreview.LastBassFallbackReason);

        if (showDetails)
            MessageBox.Show(sb.ToString(), "BASS audio-engine diagnose", MessageBoxButton.OK,
                BassAudioRuntime197.IsInitialized ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    void SetBassBackendStatus198(string area, string backend, string reason)
    {
        _lastBassBackendArea198 = area;
        _lastBassBackend198 = backend;
        _lastBassBackendReason198 = reason ?? "";
        if (backend.Contains("BASS", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(reason))
        {
            BassStatusButton198.Content = $"Audio: {backend} ✓";
            BassStatusButton198.Foreground = Brushes.LightGreen;
            BassStatusButton198.ToolTip = $"{area} gebruikt werkelijk {backend}. Klik voor volledige diagnose.";
        }
        else
        {
            BassStatusButton198.Content = $"Audio: {backend} ⚠";
            BassStatusButton198.Foreground = Brushes.OrangeRed;
            BassStatusButton198.ToolTip = $"{area} gebruikt {backend}. BASS-fout: {reason}. Klik voor volledige diagnose.";
        }
    }

    void BassStatusButton198_Click(object sender, RoutedEventArgs e)
        => RefreshBassRuntimeStatus198(true);
}

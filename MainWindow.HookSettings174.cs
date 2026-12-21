using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using VersuzMusicPlanner.Services;
using NAudio.Wave;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    void LoadGlobalHookSettings174()
    {
        HookAudioService.Configure(_settings);
        if (HookGlobalFadeOutEdit is null) return;
        HookGlobalFadeOutEdit.Text = _settings.HookGlobalFadeOutSeconds.ToString("0.00", CultureInfo.InvariantCulture);
        HookGlobalStartNextLeadEdit.Text = _settings.HookGlobalStartNextLeadSeconds.ToString("0.00", CultureInfo.InvariantCulture);
        HookGlobalStartNextMmdCheck.IsChecked = _settings.HookGlobalWriteStartNextToMmd;
        HookGlobalFadeOutFallbackCheck.IsChecked = _settings.HookGlobalWriteFadeOutFallbackToMmd;
        HookGlobalInheritGainCheck.IsChecked = _settings.HookGlobalInheritSourceGain;
        HookGlobalRefreshMmdExportCheck.IsChecked = _settings.HookGlobalRefreshMmdBeforeExport;
        UpdateGlobalHookSettingsPreview174();
    }

    bool SaveGlobalHookSettings174(bool invalidateAudioWhenFadeChanged)
    {
        var oldFade = _settings.HookGlobalFadeOutSeconds;
        var oldLead = _settings.HookGlobalStartNextLeadSeconds;
        _settings.HookGlobalFadeOutSeconds = ParseHookSetting174(HookGlobalFadeOutEdit?.Text, 0.35, 0.05, 2.0);
        _settings.HookGlobalStartNextLeadSeconds = ParseHookSetting174(HookGlobalStartNextLeadEdit?.Text, 0.75, 0.0, 3.0);
        _settings.HookGlobalWriteStartNextToMmd = HookGlobalStartNextMmdCheck?.IsChecked == true;
        _settings.HookGlobalWriteFadeOutFallbackToMmd = HookGlobalFadeOutFallbackCheck?.IsChecked == true;
        _settings.HookGlobalInheritSourceGain = HookGlobalInheritGainCheck?.IsChecked == true;
        _settings.HookGlobalRefreshMmdBeforeExport = HookGlobalRefreshMmdExportCheck?.IsChecked == true;
        HookAudioService.Configure(_settings);
        UpdateGlobalHookSettingsPreview174();

        var fadeChanged = Math.Abs(oldFade - _settings.HookGlobalFadeOutSeconds) > 0.0001;
        if (invalidateAudioWhenFadeChanged && fadeChanged)
        {
            // De fysieke fade zit in de MP3 zelf. Alleen bij een gewijzigde fade-lengte
            // moeten hook-MP3's opnieuw gerenderd worden; Start Next vereist enkel MMD-refresh.
            foreach (var song in _songs.Where(x => !string.IsNullOrWhiteSpace(x.HookExportFileName)))
                song.HookCacheKey = "";
        }
        return fadeChanged || Math.Abs(oldLead - _settings.HookGlobalStartNextLeadSeconds) > 0.0001;
    }

    static double ParseHookSetting174(string? text, double fallback, double min, double max)
        => double.TryParse((text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? Math.Clamp(value, min, max)
            : fallback;

    void UpdateGlobalHookSettingsPreview174()
    {
        if (HookGlobalOverlapPreviewText is null) return;
        var fade = ParseHookSetting174(HookGlobalFadeOutEdit?.Text, _settings.HookGlobalFadeOutSeconds, 0.05, 2.0);
        var lead = ParseHookSetting174(HookGlobalStartNextLeadEdit?.Text, _settings.HookGlobalStartNextLeadSeconds, 0.0, 3.0);
        HookGlobalOverlapPreviewText.Text = $"± {fade + lead:0.00} s";
        if (HookGlobalSettingsStatusText is not null)
            HookGlobalSettingsStatusText.Text = $"Start Next {lead:0.00}s vóór Hook Fade • fysieke fade {fade:0.00}s • verwachte overlap tot Cue Out ± {fade + lead:0.00}s.";
    }

    void ApplyGlobalHookSettings174_Click(object sender, RoutedEventArgs e)
    {
        var fadeChanged = SaveGlobalHookSettings174(true);
        var refreshed = RewriteExistingHookMmd174(out var failures);
        if (!string.IsNullOrWhiteSpace(_currentProjectPath))
        {
            try { SaveProjectToPath(_currentProjectPath, false); } catch { }
        }
        StatusText.Text = $"Algemene hookinstellingen toegepast • {refreshed} MMD(s) vernieuwd" +
                          (fadeChanged ? " • hook-MP3 cache wordt bij volgend gebruik opnieuw opgebouwd voor de nieuwe fysieke fade." : ".");
        if (failures.Count > 0)
            MessageBox.Show($"Instellingen zijn opgeslagen, maar {failures.Count} hook-MMD(s) konden niet worden vernieuwd. Eerste fout: {failures[0]}", "Hookinstellingen", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    void RefreshAllHookMmd174_Click(object sender, RoutedEventArgs e)
    {
        SaveGlobalHookSettings174(false);
        var refreshed = RewriteExistingHookMmd174(out var failures);
        StatusText.Text = $"Hook-MMD refresh klaar: {refreshed} bestand(en).";
        if (failures.Count > 0)
            MessageBox.Show($"{refreshed} MMD(s) vernieuwd; {failures.Count} mislukt. Eerste fout: {failures[0]}", "Hook-MMD refresh", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    int RewriteExistingHookMmd174(out List<string> failures)
    {
        failures = new List<string>();
        var ok = 0;
        foreach (var song in _songs.Where(x => !string.IsNullOrWhiteSpace(x.HookExportFileName) && File.Exists(x.HookExportFileName)))
        {
            try
            {
                double max;
                using (var reader = new AudioFileReader(song.HookExportFileName))
                    max = Math.Clamp(reader.TotalTime.TotalSeconds, 1, 10);
                var result = MairListMmdService.WriteHookCompanion(song, song.HookExportFileName, max);
                if (result.Success) ok++;
                else failures.Add($"{song.Display}: {result.Message}");
            }
            catch (Exception ex) { failures.Add($"{song.Display}: {ex.Message}"); }
        }
        return ok;
    }
}

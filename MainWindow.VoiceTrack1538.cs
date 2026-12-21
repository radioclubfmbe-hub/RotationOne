using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using VersuzMusicPlanner.VoiceTrack;

namespace VersuzMusicPlanner;

/// <summary>
/// 1.5.44 – VoiceTrack Studio is volledig ingebouwd in Rotation One.
/// Werkt vanuit PLAYLISTS én DJ STUDIO, gebruikt lokale/server-audio voor outro/intro-preview,
/// uploadt remote takes centraal en opent na opslaan optioneel meteen prev + VT + next in de Mix Editor.
/// </summary>
public partial class MainWindow
{
    async void PlaylistRecordVoiceTrack1538_Click(object sender, RoutedEventArgs e)
    {
        var sourceGrid = VoiceTrackSourceGrid1544(sender);
        var inDjStudio = ReferenceEquals(sourceGrid, DjPlaylistGrid) || ReferenceEquals(MainTabs.SelectedItem, DjStudioTab);
        var hour = inDjStudio ? DjHourBox.SelectedItem as HourBlock : HoursGrid.SelectedItem as HourBlock;
        var anchor = sourceGrid?.SelectedItem as PlaylistItem
            ?? (inDjStudio ? DjPlaylistGrid.SelectedItem as PlaylistItem : PlaylistGrid.SelectedItem as PlaylistItem);

        if (hour is null)
        {
            MessageBox.Show("Selecteer eerst het uur waarin je een voice track wilt opnemen.", "VoiceTrack Studio", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (anchor is null)
        {
            MessageBox.Show("Selecteer het playlistitem waarachter de voice track moet komen.", "VoiceTrack Studio", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (RemoteClientService1505.IsRemoteSession && RemoteClientService1505.IsReadOnly)
        {
            MessageBox.Show(
                $"Het centrale project is momenteel alleen-lezen.\n\nActieve editor: {RemoteClientService1505.LockOwner} op {RemoteClientService1505.LockClientName}.",
                "VoiceTrack Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var ordered = hour.Items.OrderBy(x => x.Start).ToList();
        var anchorIndex = ordered.IndexOf(anchor);
        if (anchorIndex < 0) return;
        var next = anchorIndex + 1 < ordered.Count ? ordered[anchorIndex + 1] : null;

        static string DisplayItem1538(PlaylistItem? item)
            => item is null ? "Einde van het uur" : $"{item.StartText} • {item.Type} • {item.Artist} – {item.Title}".Replace(" •  – ", " • ");

        var tempFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VersuzMusicPlanner", "VoiceTrackTemp");

        string previousAudio = "";
        string nextAudio = "";
        try
        {
            StatusText.Text = "VoiceTrack Studio voorbereiden • vorige/volgende audio ophalen…";
            previousAudio = await ResolveVoiceTrackItemAudio1544Async(anchor);
            if (next is not null) nextAudio = await ResolveVoiceTrackItemAudio1544Async(next);
        }
        catch (Exception ex)
        {
            // Opnemen zelf moet blijven werken als één auditionbestand niet bereikbaar is.
            StatusText.Text = "VoiceTrack Studio geopend; contextaudio kon niet volledig worden geladen: " + ex.Message;
        }

        var previousStart = VoiceTrackPreviewStart1544(anchor, previousAudio, outgoing: true);
        var nextStart = next is null ? 0 : VoiceTrackPreviewStart1544(next, nextAudio, outgoing: false);

        var window = new VoiceTrackRecorderWindow1538(
            hour.Station,
            hour.HourStart,
            DisplayItem1538(anchor),
            DisplayItem1538(next),
            tempFolder,
            previousAudio,
            nextAudio,
            previousStart,
            nextStart)
        {
            Owner = this
        };

        if (window.ShowDialog() != true || !File.Exists(window.RecordingPath)) return;

        try
        {
            StatusText.Text = "Voice track verwerken…";
            var finalPath = await StoreVoiceTrack1538Async(window.RecordingPath, hour);
            if (string.IsNullOrWhiteSpace(finalPath)) return;

            var voiceTrack = new PlaylistItem
            {
                SongId = null,
                Type = "Voice track",
                Artist = "",
                Title = window.VoiceTrackTitle,
                Category = "VoiceTracks",
                Station = hour.Station,
                Source = "Rotation One VoiceTrack Studio",
                FileName = finalPath,
                Duration = window.RecordingDuration,
                Locked = false,
                Notes = $"Opgenomen in {AppVersion1544.ProductLabel}"
            };

            ordered.Insert(anchorIndex + 1, voiceTrack);
            ReflowManualHour(hour, ordered);
            PlaylistGrid.ItemsSource = hour.Items;
            PlaylistGrid.Items.Refresh();
            DjPlaylistGrid.ItemsSource = hour.Items;
            DjPlaylistGrid.Items.Refresh();
            if (inDjStudio) DjPlaylistGrid.SelectedItem = voiceTrack;
            else PlaylistGrid.SelectedItem = voiceTrack;
            MarkProjectDirty1515();

            StatusText.Text = $"Voice track toegevoegd na {anchor.StartText} • {window.RecordingDuration.ToString(@"mm\:ss\.f")}.";
            if (window.OpenMixAfterSave)
                Dispatcher.BeginInvoke(new Action(() => OpenVoiceTrackMix1544(hour, anchor, voiceTrack, next)), DispatcherPriority.Background);
        }
        catch (Exception ex)
        {
            MessageBox.Show("De opname is gemaakt, maar kon niet in de playlist worden geplaatst.\n\n" + ex.Message,
                "VoiceTrack Studio", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    DataGrid? VoiceTrackSourceGrid1544(object sender)
    {
        if (sender is MenuItem menu)
        {
            var context = ItemsControl.ItemsControlFromItemContainer(menu) as ContextMenu;
            if (context?.PlacementTarget is DataGrid grid) return grid;
        }
        if (ReferenceEquals(MainTabs.SelectedItem, DjStudioTab)) return DjPlaylistGrid;
        return PlaylistGrid;
    }

    async Task<string> ResolveVoiceTrackItemAudio1544Async(PlaylistItem item)
    {
        if (item.SongId.HasValue)
        {
            var song = _songs.FirstOrDefault(x => x.Id == item.SongId.Value);
            if (song is not null)
            {
                var resolved = await ResolveAuditionAudioPathAsync1505(song);
                if (!string.IsNullOrWhiteSpace(resolved) && File.Exists(resolved)) return resolved;
            }
        }

        var raw = item.FileName?.Trim() ?? "";
        if (raw.StartsWith("SERVER:", StringComparison.OrdinalIgnoreCase))
        {
            var serverPath = raw["SERVER:".Length..].Trim();
            if (!string.IsNullOrWhiteSpace(serverPath))
            {
                if (File.Exists(serverPath)) return serverPath;
                if (RemoteClientService1505.IsRemoteSession)
                {
                    var cached = await RemoteClientService1505.GetAuditionAudioPathAsync(serverPath);
                    if (File.Exists(cached)) return cached;
                }
            }
        }
        if (!string.IsNullOrWhiteSpace(raw) && File.Exists(raw)) return raw;
        return "";
    }

    double VoiceTrackPreviewStart1544(PlaylistItem item, string resolvedPath, bool outgoing)
    {
        Song? song = item.SongId.HasValue ? _songs.FirstOrDefault(x => x.Id == item.SongId.Value) : null;
        var duration = song?.Duration.TotalSeconds ?? item.Duration.TotalSeconds;
        if (duration <= 0 && File.Exists(resolvedPath))
        {
            try
            {
                using var reader = new NAudio.Wave.AudioFileReader(resolvedPath);
                duration = reader.TotalTime.TotalSeconds;
            }
            catch { }
        }

        if (!outgoing)
        {
            var cueIn = song?.CueMarkers.FirstOrDefault(x => x.Name.Equals("Cue In", StringComparison.OrdinalIgnoreCase))?.Seconds ?? 0;
            return Math.Clamp(cueIn, 0, Math.Max(0, duration - 0.1));
        }

        var startNext = song?.CueMarkers.FirstOrDefault(x => x.Name.Equals("Start Next", StringComparison.OrdinalIgnoreCase))?.Seconds;
        var fadeOut = song?.CueMarkers.FirstOrDefault(x => x.Name.Equals("Fade Out", StringComparison.OrdinalIgnoreCase))?.Seconds;
        var cueOut = song?.CueMarkers.FirstOrDefault(x => x.Name.Equals("Cue Out", StringComparison.OrdinalIgnoreCase))?.Seconds;
        var anchor = startNext.GetValueOrDefault() > 0 ? startNext!.Value
            : fadeOut.GetValueOrDefault() > 0 ? fadeOut!.Value
            : cueOut.GetValueOrDefault() > 0 ? cueOut!.Value
            : duration;
        return Math.Clamp(anchor - 9.0, 0, Math.Max(0, duration - 0.1));
    }

    void OpenVoiceTrackMix1544(HourBlock hour, PlaylistItem previous, PlaylistItem voiceTrack, PlaylistItem? next)
    {
        _openingMixSelection = true;
        MixHourBox.SelectedItem = hour;
        _openingMixSelection = false;
        _mixScopeItems.Clear();
        var scope = new List<PlaylistItem> { previous, voiceTrack };
        if (next is not null) scope.Add(next);
        foreach (var item in scope)
        {
            ApplyImportedMixMetadata(item);
            _mixScopeItems.Add(item);
        }
        _mixSelectionScope = true;
        MixPlaylistGrid.ItemsSource = _mixScopeItems;
        MainTabs.SelectedItem = MixEditorTab;
        MixTimelineSummary.Text = $"{hour.HourText} • VoiceTrack Studio • {_mixScopeItems.Count} items";
        MixPlaylistGrid.SelectedItems.Clear();
        foreach (var item in _mixScopeItems) MixPlaylistGrid.SelectedItems.Add(item);
        DrawMixTimeline();
        _ = EnsureHourWaveformsAsync(hour);
        StatusText.Text = "Voice track staat in de playlist • overgang geopend in Mix Editor voor overlap/ducking/fijnregeling.";
    }

    async Task<string> StoreVoiceTrack1538Async(string temporaryRecording, HourBlock hour)
    {
        var safeStation = SafeVoiceTrackPathSegment1538(hour.Station);
        var dateFolder = hour.HourStart.ToString("yyyy-MM-dd");
        var fileName = $"VT_{hour.HourStart:yyyyMMdd_HH}_{DateTime.Now:HHmmss}.wav";

        if (RemoteClientService1505.IsRemoteSession)
        {
            StatusText.Text = "Voice track naar Rotation One Server uploaden…";
            var serverPath = await RemoteClientService1505.UploadAudioFileAsync(
                temporaryRecording,
                $"VoiceTracks\\{safeStation}\\{dateFolder}");
            try { File.Delete(temporaryRecording); } catch { }
            return "SERVER: " + serverPath;
        }

        var projectFolder = !string.IsNullOrWhiteSpace(_currentProjectPath)
            ? Path.GetDirectoryName(_currentProjectPath)
            : null;
        if (string.IsNullOrWhiteSpace(projectFolder))
            projectFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rotation One");

        var targetFolder = Path.Combine(projectFolder, "VoiceTracks", safeStation, dateFolder);
        Directory.CreateDirectory(targetFolder);
        var target = UniqueVoiceTrackPath1538(Path.Combine(targetFolder, fileName));
        File.Move(temporaryRecording, target);
        return target;
    }

    static string SafeVoiceTrackPathSegment1538(string value)
    {
        var result = string.IsNullOrWhiteSpace(value) ? "Station" : value.Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) result = result.Replace(c, '_');
        result = result.Replace("..", "_");
        return string.IsNullOrWhiteSpace(result) ? "Station" : result;
    }

    static string UniqueVoiceTrackPath1538(string desired)
    {
        if (!File.Exists(desired)) return desired;
        var folder = Path.GetDirectoryName(desired) ?? "";
        var stem = Path.GetFileNameWithoutExtension(desired);
        var ext = Path.GetExtension(desired);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(folder, $"{stem}_{i}{ext}");
            if (!File.Exists(candidate)) return candidate;
        }
        return Path.Combine(folder, $"{stem}_{Guid.NewGuid():N}{ext}");
    }
}

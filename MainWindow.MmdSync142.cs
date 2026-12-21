using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    readonly HashSet<long> _mmdDirtySongIds = new();
    readonly HashSet<long> _fileTagDirtySongIds = new();
    readonly HashSet<long> _fileTagRetrySongIds = new();
    readonly Dictionary<long, int> _fileTagRetryCounts = new();
    readonly DispatcherTimer _mmdSyncTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    readonly DispatcherTimer _fileTagRetryTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    bool _mmdSyncBusy;

    void InitializeMmdSync142()
    {
        _mmdSyncTimer.Tick += (_, _) =>
        {
            _mmdSyncTimer.Stop();
            FlushQueuedMmdSyncBackground();
        };
        _fileTagRetryTimer.Tick += (_, _) =>
        {
            _fileTagRetryTimer.Stop();
            if (!_settings.RetryLockedFileTags || _fileTagRetrySongIds.Count == 0) return;
            foreach (var id in _fileTagRetrySongIds) _fileTagDirtySongIds.Add(id);
            _fileTagRetrySongIds.Clear();
            _mmdSyncTimer.Stop();
            _mmdSyncTimer.Start();
        };
    }

    // 1.4.75: één wijzigingsqueue houdt zowel mAirList-MMD als standaard MP3-ID3
    // synchroon. Cue-only wijzigingen veroorzaken voor ID3 hoogstens een snelle no-op,
    // omdat MediaTagSyncService eerst vergelijkt en alleen werkelijk gewijzigde tags opslaat.
    void QueueMmdSync(Song? song)
    {
        if (song is null) return;
        if (_settings.AutoSyncMmdOnMetadataChange) _mmdDirtySongIds.Add(song.Id);
        if (_settings.AutoSyncId3OnMetadataChange)
        {
            _fileTagDirtySongIds.Add(song.Id);
            _fileTagRetryCounts.Remove(song.Id);
        }
        if (_mmdDirtySongIds.Count == 0 && _fileTagDirtySongIds.Count == 0) return;
        _mmdSyncTimer.Stop();
        _mmdSyncTimer.Start();
    }

    async void FlushQueuedMmdSyncBackground()
    {
        if (_mmdSyncBusy || (_mmdDirtySongIds.Count == 0 && _fileTagDirtySongIds.Count == 0)) return;
        _mmdSyncBusy = true;
        try
        {
            var mmdIds = _mmdDirtySongIds.ToList();
            var tagIds = _fileTagDirtySongIds.ToList();
            _mmdDirtySongIds.Clear();
            _fileTagDirtySongIds.Clear();

            // Maak op de UI-thread alleen kleine snapshots. XML/tag-I/O gebeurt daarna
            // volledig in de achtergrond zodat typen, cuepunten slepen en mixeditor niet haperen.
            var mmdJobs = new List<(long SongId, Song Snapshot, List<string> Targets)>();
            var tagJobs = new List<(long SongId, Song Snapshot, List<string> Targets)>();
            foreach (var id in mmdIds.Union(tagIds).Distinct())
            {
                var song = _songs.FirstOrDefault(x => x.Id == id);
                if (song is null) continue;
                var snapshot = SnapshotSongForMmd(song);
                if (mmdIds.Contains(id))
                {
                    var targets = GetMmdAudioTargets(song, null).ToList();
                    if (targets.Count > 0) mmdJobs.Add((id, snapshot, targets));
                }
                if (tagIds.Contains(id))
                {
                    var targets = GetMetadataAudioTargets(song, null).Where(MediaTagSyncService.SupportsStandardId3).ToList();
                    if (targets.Count > 0) tagJobs.Add((id, snapshot, targets));
                }
            }

            var retryIds = await System.Threading.Tasks.Task.Run(() =>
            {
                var retries = new HashSet<long>();
                foreach (var job in mmdJobs)
                    foreach (var target in job.Targets)
                        _ = MairListMmdService.WriteOrUpdate(job.Snapshot, target);

                foreach (var job in tagJobs)
                {
                    foreach (var target in job.Targets)
                    {
                        var result = MediaTagSyncService.WriteStandardTags(job.Snapshot, target);
                        if (!result.Success && result.RetryRecommended) retries.Add(job.SongId);
                    }
                }
                return retries.ToList();
            });

            if (_settings.RetryLockedFileTags && retryIds.Count > 0)
            {
                foreach (var id in retryIds)
                {
                    var attempt = _fileTagRetryCounts.TryGetValue(id, out var previous) ? previous + 1 : 1;
                    _fileTagRetryCounts[id] = attempt;
                    if (attempt <= 12) _fileTagRetrySongIds.Add(id);
                }
                if (_fileTagRetrySongIds.Count > 0)
                {
                    _fileTagRetryTimer.Stop();
                    _fileTagRetryTimer.Start();
                }
            }
        }
        catch
        {
            // Automatische sync mag de editor nooit onderbreken. De handmatige sync-knoppen
            // tonen schrijfproblemen expliciet.
        }
        finally
        {
            _mmdSyncBusy = false;
            if (_mmdDirtySongIds.Count > 0 || _fileTagDirtySongIds.Count > 0)
            {
                _mmdSyncTimer.Stop();
                _mmdSyncTimer.Start();
            }
        }
    }

    static Song SnapshotSongForMmd(Song source)
    {
        var copy = new Song
        {
            Id = source.Id,
            Artist = source.Artist,
            Title = source.Title,
            ItemType = source.ItemType,
            FileName = source.FileName,
            LocalFileName = source.LocalFileName,
            ManualLocalFileName = source.ManualLocalFileName,
            Duration = source.Duration,
            GainDb = source.GainDb,
            LoudnessLufs = source.LoudnessLufs,
            AudioPeakLinear = source.AudioPeakLinear,
            LoudnessAnalyzedUtc = source.LoudnessAnalyzedUtc,
            LoudnessSource = source.LoudnessSource,
            LoudnessNormalizationGainDb = source.LoudnessNormalizationGainDb,
            LoudnessNormalizationTargetLufs = source.LoudnessNormalizationTargetLufs,
            LoudnessNormalizationPeakLimited = source.LoudnessNormalizationPeakLimited,
            Genre = source.Genre,
            Year = source.Year,
            Bpm = source.Bpm,
            Isrc = source.Isrc,
            SpotifyIsrc = source.SpotifyIsrc,
            Language = source.Language,
            Energy = source.Energy,
            Mood = source.Mood,
            Era = source.Era,
            Gender = source.Gender,
            SoundCode = source.SoundCode,
            ArtistGroup = source.ArtistGroup,
            TitleGroup = source.TitleGroup,
            SpotifyPopularity = source.SpotifyPopularity,
            LastFmListeners = source.LastFmListeners,
            LastFmPlayCount = source.LastFmPlayCount,
            DiscogsLabel = source.DiscogsLabel,
            DiscogsCountry = source.DiscogsCountry,
            DiscogsGenres = source.DiscogsGenres,
            DiscogsStyles = source.DiscogsStyles,
            LastFmTags = source.LastFmTags
        };
        foreach (var marker in source.CueMarkers)
            copy.CueMarkers.Add(new CueMarker { Name = marker.Name, Seconds = marker.Seconds, Source = marker.Source });
        return copy;
    }

    void FlushQueuedMmdSync(bool showStatus)
    {
        if (_mmdSyncBusy || (_mmdDirtySongIds.Count == 0 && _fileTagDirtySongIds.Count == 0)) return;
        _mmdSyncTimer.Stop();
        _mmdSyncBusy = true;
        try
        {
            var mmdIds = _mmdDirtySongIds.ToHashSet();
            var tagIds = _fileTagDirtySongIds.ToHashSet();
            _mmdDirtySongIds.Clear();
            _fileTagDirtySongIds.Clear();
            var mmdOk = 0;
            var mmdChanged = 0;
            var tagOk = 0;
            var tagChanged = 0;
            var failed = new List<string>();

            foreach (var id in mmdIds.Union(tagIds))
            {
                var song = _songs.FirstOrDefault(x => x.Id == id);
                if (song is null) continue;

                if (mmdIds.Contains(id))
                {
                    var result = SyncSongMmd(song);
                    if (result.Success)
                    {
                        mmdOk++;
                        if (result.Changed) mmdChanged++;
                    }
                    else if (!string.IsNullOrWhiteSpace(result.Message)) failed.Add($"MMD {song.Display}: {result.Message}");
                }

                if (tagIds.Contains(id))
                {
                    var targets = GetMetadataAudioTargets(song, null).Where(MediaTagSyncService.SupportsStandardId3).ToList();
                    if (targets.Count == 0) tagOk++;
                    else
                    {
                        var any = false;
                        foreach (var target in targets)
                        {
                            var tag = MediaTagSyncService.WriteStandardTags(SnapshotSongForMmd(song), target);
                            if (tag.Success)
                            {
                                any = true;
                                if (tag.Changed) tagChanged++;
                            }
                            else
                            {
                                failed.Add($"ID3 {song.Display}: {tag.Message}");
                                if (_settings.RetryLockedFileTags && tag.RetryRecommended)
                                {
                                    var attempt = _fileTagRetryCounts.TryGetValue(song.Id, out var previous) ? previous + 1 : 1;
                                    _fileTagRetryCounts[song.Id] = attempt;
                                    if (attempt <= 12) _fileTagRetrySongIds.Add(song.Id);
                                }
                            }
                        }
                        if (any) tagOk++;
                    }
                }
            }

            if (_settings.RetryLockedFileTags && _fileTagRetrySongIds.Count > 0)
            {
                _fileTagRetryTimer.Stop();
                _fileTagRetryTimer.Start();
            }

            if (showStatus)
                StatusText.Text = failed.Count == 0
                    ? $"Metadata-sync klaar: MMD {mmdOk} item(s)/{mmdChanged} gewijzigd • ID3 {tagOk} item(s)/{tagChanged} gewijzigd."
                    : $"Metadata-sync deels klaar: MMD {mmdOk}, ID3 {tagOk}, fouten {failed.Count}. Eerste: {failed[0]}";
        }
        finally { _mmdSyncBusy = false; }
    }

    MmdBatchResult SyncSongMmd(Song song, string? forcedAudioPath = null)
    {
        var audioTargets = GetMmdAudioTargets(song, forcedAudioPath).ToList();
        if (audioTargets.Count == 0)
            return new(false, false, "Geen bestaand audiobestand gevonden om een companion .mmd naast te schrijven.", Array.Empty<string>());

        var written = new List<string>();
        var changed = false;
        var errors = new List<string>();
        foreach (var audioPath in audioTargets)
        {
            var result = MairListMmdService.WriteOrUpdate(song, audioPath);
            if (result.Success)
            {
                written.Add(result.MmdPath);
                changed |= result.Changed;
            }
            else errors.Add($"{result.MmdPath}: {result.Message}");
        }

        return written.Count > 0
            ? new(true, changed, errors.Count == 0 ? "" : string.Join(" | ", errors), written)
            : new(false, false, errors.Count == 0 ? "MMD kon niet worden geschreven." : string.Join(" | ", errors), written);
    }

    IEnumerable<string> GetMmdAudioTargets(Song song, string? forcedAudioPath)
        => GetMetadataAudioTargets(song, forcedAudioPath);

    IEnumerable<string> GetMetadataAudioTargets(Song song, string? forcedAudioPath)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var raw = new List<string?> { forcedAudioPath };

        // 1.4.75: bij een item uit de echte mAirListDB schrijven we – indien bereikbaar
        // en toegestaan in Settings – bewust ook naast het ORIGINELE bronbestand. Hierdoor
        // blijft de sidecar op de plek waar mAirList hem verwacht, naast eventuele lokale
        // Rotation One-pathmapping/copy.
        if (_settings.SyncOriginalMairListSourceFiles && song.Id > 0) raw.Add(song.FileName);
        raw.Add(ResolveSongAudioPath(song));
        raw.Add(song.ManualLocalFileName);
        raw.Add(song.LocalFileName);
        if (_settings.SyncOriginalMairListSourceFiles || song.Id <= 0) raw.Add(song.FileName);

        foreach (var candidate in raw)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            string full;
            try { full = Path.GetFullPath(NormalizeWindowsPath(candidate)); }
            catch { continue; }
            if (!File.Exists(full) || !seen.Add(full)) continue;
            yield return full;
        }
    }

    void SaveSelectedSongMmd_Click(object sender, RoutedEventArgs e)
    {
        var songs = DatabaseSongsGrid.SelectedItems.Cast<Song>().Distinct().ToList();
        if (songs.Count == 0 && _selectedSong is not null) songs.Add(_selectedSong);
        if (songs.Count == 0)
        {
            WpfMessageBox.Show("Selecteer eerst één of meerdere database-items.", "MMD + ID3 opslaan");
            return;
        }

        CommitDatabaseGridEdit();
        var mmdOk = 0;
        var mmdChanged = 0;
        var tagOk = 0;
        var tagChanged = 0;
        var allPaths = new List<string>();
        var failures = new List<string>();
        foreach (var song in songs)
        {
            var mmd = SyncSongMmd(song);
            if (mmd.Success)
            {
                mmdOk++;
                if (mmd.Changed) mmdChanged++;
                allPaths.AddRange(mmd.Paths);
                _mmdDirtySongIds.Remove(song.Id);
            }
            else failures.Add($"MMD {song.Display}: {mmd.Message}");

            var tagTargets = GetMetadataAudioTargets(song, null).Where(MediaTagSyncService.SupportsStandardId3).ToList();
            if (tagTargets.Count == 0)
            {
                tagOk++; // geen MP3 is geen fout voor deze gecombineerde actie
            }
            else
            {
                var songTagOk = false;
                foreach (var path in tagTargets)
                {
                    var tag = MediaTagSyncService.WriteStandardTags(SnapshotSongForMmd(song), path);
                    if (tag.Success)
                    {
                        songTagOk = true;
                        if (tag.Changed) tagChanged++;
                    }
                    else failures.Add($"ID3 {song.Display}: {tag.Message}");
                }
                if (songTagOk) tagOk++;
            }
            _fileTagDirtySongIds.Remove(song.Id);
            _fileTagRetrySongIds.Remove(song.Id);
            _fileTagRetryCounts.Remove(song.Id);
        }

        var dbNote = songs.Any(x => x.Id > 0)
            ? "\n\nDe MMD en MP3-ID3 naast bereikbare originele mAirList-bronbestanden zijn nu bijgewerkt. Let op: een bestaand mAirListDB-record heeft bij laden voorrang op MMD/file-tag; gebruik in mAirListDB daarna Synchronize/Re-read metadata als je ook het database-record zelf wilt verversen. Rotation One schrijft de .mldb bewust niet rechtstreeks."
            : "";
        var message = $"MMD: {mmdOk}/{songs.Count} item(s), {mmdChanged} bestand(en) gewijzigd.\nID3: {tagOk}/{songs.Count} item(s), {tagChanged} MP3-tag(s) gewijzigd."
                    + (allPaths.Count > 0 ? $"\n\nVoorbeeld MMD: {allPaths[0]}" : "")
                    + (failures.Count > 0 ? $"\n\nEerste fout: {failures[0]}" : "")
                    + dbNote;
        WpfMessageBox.Show(message, "Rotation One → MMD + ID3", MessageBoxButton.OK,
            failures.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        AudioStatusText.Text = failures.Count == 0 ? "MMD + ID3 bijgewerkt voor geselecteerde item(s)." : "Metadata-sync deels mislukt; zie melding.";
    }

    void SyncAllMetadataFiles175_Click(object sender, RoutedEventArgs e)
    {
        SaveMetadataSyncSettings175();
        CommitDatabaseGridEdit();
        var candidates = _songs.Where(x => GetMetadataAudioTargets(x, null).Any()).ToList();
        foreach (var song in candidates)
        {
            if (_settings.AutoSyncMmdOnMetadataChange) _mmdDirtySongIds.Add(song.Id);
            if (_settings.AutoSyncId3OnMetadataChange) _fileTagDirtySongIds.Add(song.Id);
        }
        _mmdSyncTimer.Stop();
        _mmdSyncTimer.Start();
        StatusText.Text = $"Volledige metadata-sync ingepland voor {candidates.Count} item(s): MMD + ID3 gebeurt op de achtergrond.";
    }

    void CueMarkersGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || _selectedSong is null) return;
        MarkProjectDirty1515();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            // CellEditEnding loopt nog terwijl WPF de editor afsluit. Wacht één dispatch-cyclus
            // en schrijf daarna de nieuwe markerwaarde naar de companion MMD.
            QueueMmdSync(_selectedSong);
            DrawWaveformMarkers();
        }), DispatcherPriority.Background);
    }

    void QueueMmdSyncForPreviousPrimary(PlaylistItem movedItem)
    {
        if (MixHourBox.SelectedItem is not HourBlock hour || movedItem.IsSweeper) return;
        var previous = GetMixItems(hour)
            .Where(x => !ReferenceEquals(x, movedItem) && !x.IsSweeper && x.Start <= movedItem.Start)
            .OrderByDescending(x => x.Start)
            .FirstOrDefault();
        if (previous is not null) QueueMmdSync(SongFor(previous));
    }

    void SyncSongMmdForExport(Song? song, string? exactAudioPath = null)
    {
        if (song is null) return;
        var result = SyncSongMmd(song, exactAudioPath);
        if (result.Success) _mmdDirtySongIds.Remove(song.Id);
    }

    sealed record MmdBatchResult(bool Success, bool Changed, string Message, IReadOnlyList<string> Paths);
}

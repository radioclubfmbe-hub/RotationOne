using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using WpfMessageBox = System.Windows.MessageBox;

namespace VersuzMusicPlanner;

public partial class MainWindow
{
    bool _loudnessAnalysisBusy;

    void RecalculateLoudnessNormalization(Song? song)
    {
        if (song is null || !song.LoudnessLufs.HasValue)
        {
            if (song is not null)
            {
                song.LoudnessNormalizationGainDb = null;
                song.LoudnessNormalizationTargetLufs = null;
                song.LoudnessNormalizationPeakLimited = false;
            }
            return;
        }

        var target = Math.Clamp(_settings.LoudnessTargetLufs, -30.0, -5.0);
        var maxBoost = Math.Clamp(_settings.LoudnessMaximumBoostDb, 0.0, 24.0);
        var peakCeiling = Math.Clamp(_settings.LoudnessPeakCeilingDbfs, -12.0, 0.0);

        var desiredGain = target - song.LoudnessLufs.Value;
        // Extreme corrections usually indicate wrong source audio or silence; keep the
        // actual playout correction inside a broadcast-safe working range.
        desiredGain = Math.Clamp(desiredGain, -24.0, maxBoost);

        var appliedGain = desiredGain;
        var peakLimited = false;
        if (desiredGain > 0 && song.AudioPeakLinear.HasValue && song.AudioPeakLinear.Value > 0)
        {
            var peakDbfs = 20.0 * Math.Log10(song.AudioPeakLinear.Value);
            var peakSafeGain = peakCeiling - peakDbfs;
            if (appliedGain > peakSafeGain)
            {
                appliedGain = Math.Max(0.0, peakSafeGain);
                peakLimited = true;
            }
        }

        song.LoudnessNormalizationGainDb = Math.Round(appliedGain, 3);
        song.LoudnessNormalizationTargetLufs = target;
        song.LoudnessNormalizationPeakLimited = peakLimited;
    }

    void RecalculateAllLoudnessNormalization(bool queueMmd)
    {
        foreach (var song in _songs.Where(x => x.LoudnessLufs.HasValue))
        {
            RecalculateLoudnessNormalization(song);
            if (queueMmd) QueueMmdSync(song);
        }
        DatabaseSongsGrid?.Items.Refresh();
        RefreshSelectedSongLoudnessUi();
    }

    void RefreshSelectedSongLoudnessUi()
    {
        if (LoudnessEdit is null) return;
        if (_selectedSong is null)
        {
            LoudnessEdit.Text = "";
            if (LoudnessCorrectionEdit is not null) LoudnessCorrectionEdit.Text = "";
            if (LoudnessResultEdit is not null) LoudnessResultEdit.Text = "";
            if (LoudnessPeakEdit is not null) LoudnessPeakEdit.Text = "";
            return;
        }

        LoudnessEdit.Text = _selectedSong.LoudnessLufs.HasValue ? _selectedSong.LoudnessLufs.Value.ToString("0.00") : "";
        if (LoudnessCorrectionEdit is not null)
            LoudnessCorrectionEdit.Text = _selectedSong.LoudnessNormalizationGainDb.HasValue
                ? _selectedSong.LoudnessNormalizationGainDb.Value.ToString("+0.00;-0.00;0.00") + " dB"
                : "";
        if (LoudnessResultEdit is not null)
            LoudnessResultEdit.Text = _selectedSong.LoudnessExpectedLufs.HasValue
                ? _selectedSong.LoudnessExpectedLufs.Value.ToString("0.00") + " LUFS"
                : "";
        if (LoudnessPeakEdit is not null)
            LoudnessPeakEdit.Text = _selectedSong.LoudnessExpectedPeakDbfs.HasValue
                ? _selectedSong.LoudnessExpectedPeakDbfs.Value.ToString("0.00") + " dBFS"
                : "";

        var limiterNote = _selectedSong.LoudnessNormalizationPeakLimited ? " • boost begrensd door peaklimiet" : "";
        LoudnessEdit.ToolTip = _selectedSong.LoudnessLufs.HasValue
            ? $"{_selectedSong.LoudnessSource} • gemeten {_selectedSong.LoudnessAnalyzedUtc?.ToLocalTime():g}{limiterNote}"
            : "Nog niet door Rotation One geanalyseerd.";
    }

    void ApplyLoudnessNormalizationSettings_Click(object sender, RoutedEventArgs e)
    {
        SavePerformanceSettingsFromUi();
        RecalculateAllLoudnessNormalization(true);
        StatusText.Text = $"Loudness-normalisatie toegepast op {_songs.Count(x => x.LoudnessLufs.HasValue)} geanalyseerde items • doel {_settings.LoudnessTargetLufs:0.0} LUFS • MMD-sync ingepland.";
    }

    async void AnalyzeSelectedLoudness_Click(object sender, RoutedEventArgs e)
    {
        if (_loudnessAnalysisBusy)
        {
            WpfMessageBox.Show("Er loopt al een LUFS-analyse. Wacht tot die klaar is.", "LUFS analyseren");
            return;
        }

        var songs = GetSelectedDatabaseSongs();
        if (songs.Count == 0 && _selectedSong is not null) songs.Add(_selectedSong);
        if (songs.Count == 0)
        {
            WpfMessageBox.Show("Selecteer eerst één of meerdere database-items.", "LUFS analyseren");
            return;
        }

        // Resolve paths on the UI thread. The expensive decode/R128 work runs entirely in the background.
        var jobs = songs.Select(song => new LoudnessJob(song, ResolveSongAudioPath(song)))
            .ToList();
        var missing = jobs.Where(x => string.IsNullOrWhiteSpace(x.AudioPath) || !File.Exists(x.AudioPath)).ToList();
        var runnable = jobs.Except(missing).ToList();
        if (runnable.Count == 0)
        {
            WpfMessageBox.Show("Voor de selectie is geen lokaal audiobestand gevonden. Gebruik eerst Song localiseren of een padvertaling.", "LUFS analyseren");
            return;
        }

        _loudnessAnalysisBusy = true;
        var results = new ConcurrentBag<LoudnessJobResult>();
        var done = 0;
        try
        {
            AudioStatusText.Text = $"EBU R128-analyse gestart voor {runnable.Count} item(s)…";
            StatusText.Text = $"LUFS-analyse: 0/{runnable.Count}";

            // Loudness scanning is CPU-heavy but also continuously reads audio from disk. Up to eight
            // parallel decoders uses modern CPUs strongly without turning a spinning/network disk into
            // a random-I/O bottleneck. The user's configured CPU limit is respected.
            var maxParallel = Math.Clamp(_settings.MaxCpuCores, 1, 8);
            await Parallel.ForEachAsync(runnable,
                new ParallelOptions { MaxDegreeOfParallelism = maxParallel },
                async (job, token) =>
                {
                    var result = await Task.Run(() => EbuR128LoudnessService.Analyze(job.AudioPath, token), token);
                    results.Add(new LoudnessJobResult(job.Song, job.AudioPath, result));
                    var current = System.Threading.Interlocked.Increment(ref done);
                    if (current == runnable.Count || current % Math.Max(1, runnable.Count / 20) == 0)
                    {
                        await Dispatcher.InvokeAsync(() =>
                        {
                            StatusText.Text = $"LUFS-analyse: {current}/{runnable.Count}";
                            AudioStatusText.Text = $"EBU R128: {current}/{runnable.Count} verwerkt…";
                        });
                    }
                });

            var ok = 0;
            var failed = new List<string>();
            foreach (var row in results.OrderBy(x => x.Song.Display, StringComparer.OrdinalIgnoreCase))
            {
                if (!row.Result.Success || !row.Result.LoudnessLufs.HasValue)
                {
                    failed.Add($"{row.Song.Display}: {row.Result.Message}");
                    continue;
                }

                row.Song.LoudnessLufs = row.Result.LoudnessLufs;
                row.Song.AudioPeakLinear = row.Result.PeakLinear;
                row.Song.LoudnessAnalyzedUtc = DateTime.UtcNow;
                row.Song.LoudnessSource = "Rotation One EBU R128";
                RecalculateLoudnessNormalization(row.Song);
                QueueMmdSync(row.Song);
                ok++;
            }

            foreach (var row in missing)
                failed.Add($"{row.Song.Display}: audio niet gevonden.");

            DatabaseSongsGrid.Items.Refresh();
            RefreshSelectedSongLoudnessUi();

            // Force one background MMD cycle soon. QueueMmdSync already protects the UI from disk I/O.
            AudioStatusText.Text = failed.Count == 0
                ? $"LUFS klaar: {ok} item(s). De gemeten waarde wordt naar MMD gesynchroniseerd."
                : $"LUFS klaar: {ok} gelukt, {failed.Count} overgeslagen/mislukt.";
            StatusText.Text = AudioStatusText.Text;

            if (failed.Count > 0)
                WpfMessageBox.Show($"{ok} item(s) geanalyseerd.\n{failed.Count} item(s) niet verwerkt.\n\nEerste meldingen:\n" +
                    string.Join("\n", failed.Take(8)), "LUFS-analyse", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AudioStatusText.Text = "LUFS-analyse mislukt: " + ex.Message;
            StatusText.Text = AudioStatusText.Text;
        }
        finally
        {
            _loudnessAnalysisBusy = false;
        }
    }

    sealed record LoudnessJob(Song Song, string AudioPath);
    sealed record LoudnessJobResult(Song Song, string AudioPath, EbuR128LoudnessService.Result Result);
}

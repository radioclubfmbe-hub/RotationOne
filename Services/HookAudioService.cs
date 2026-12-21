using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

public sealed record HookAnalysisResult(double HookInSeconds, double HookOutSeconds, double Score, string Method);

public sealed class HookAudioService
{
    // 1.4.64: een korte radiovriendelijke fade op het einde voorkomt harde cuts
    // wanneer hooks rechtstreeks achter elkaar of tegen een stinger worden gezet.
    public const double DefaultFadeOutSeconds = 0.35;
    // 1.4.74: de radiosegue staat standaard ruimer dan in 1.4.73. mAirList-gebruikers
    // zetten Start Next bij jingles vaak ongeveer één seconde vóór het einde; met 0,75 s vóór
    // Hook Fade + de fysieke fade van 0,35 s ontstaat standaard ongeveer 1,1 s overlap.
    public const double DefaultStartNextLeadSeconds = 0.75;

    public static double CurrentFadeOutSeconds { get; private set; } = DefaultFadeOutSeconds;
    public static double CurrentStartNextLeadSeconds { get; private set; } = DefaultStartNextLeadSeconds;
    public static bool WriteStartNextToMmd { get; private set; } = true;
    public static bool WriteFadeOutFallbackToMmd { get; private set; } = true;
    public static bool InheritSourceGain { get; private set; } = true;
    public static bool RefreshMmdBeforeExport { get; private set; } = true;
    // 1.4.77: hookclips worden zelf op loudness gemeten. Daardoor is een luid refrein
    // niet afhankelijk van de gemiddelde gain van de volledige bronsong.
    public static double LoudnessTargetLufs { get; private set; } = -16.0;
    public static double LoudnessPeakCeilingDbfs { get; private set; } = -1.0;
    public static double LoudnessMaximumBoostDb { get; private set; } = 12.0;

    public static void Configure(ProjectSettings? settings)
    {
        if (settings is null) return;
        CurrentFadeOutSeconds = Math.Clamp(settings.HookGlobalFadeOutSeconds, 0.05, 2.0);
        CurrentStartNextLeadSeconds = Math.Clamp(settings.HookGlobalStartNextLeadSeconds, 0.0, 3.0);
        WriteStartNextToMmd = settings.HookGlobalWriteStartNextToMmd;
        WriteFadeOutFallbackToMmd = settings.HookGlobalWriteFadeOutFallbackToMmd;
        InheritSourceGain = settings.HookGlobalInheritSourceGain;
        RefreshMmdBeforeExport = settings.HookGlobalRefreshMmdBeforeExport;
        LoudnessTargetLufs = Math.Clamp(settings.LoudnessTargetLufs, -30.0, -5.0);
        LoudnessPeakCeilingDbfs = Math.Clamp(settings.LoudnessPeakCeilingDbfs, -12.0, 0.0);
        LoudnessMaximumBoostDb = Math.Clamp(settings.LoudnessMaximumBoostDb, 0.0, 24.0);
    }

    public async Task<HookAnalysisResult> AnalyzeAsync(string audioPath, double maxSeconds = 10, CancellationToken cancellationToken = default)
        => await Task.Run(() => Analyze(audioPath, maxSeconds, cancellationToken), cancellationToken);

    public HookAnalysisResult Analyze(string audioPath, double maxSeconds = 10, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(audioPath) || !File.Exists(audioPath))
            throw new FileNotFoundException("Audiobestand voor hookanalyse niet gevonden.", audioPath);

        using var reader = new AudioFileReader(audioPath);
        var total = reader.TotalTime.TotalSeconds;
        if (total <= 0.25) throw new InvalidDataException("Audio is te kort voor een hook.");

        var hookLength = Math.Clamp(maxSeconds, 2.0, 10.0);
        hookLength = Math.Min(hookLength, Math.Max(1.0, total - 0.05));
        if (total <= hookLength + 1)
            return new HookAnalysisResult(0, Math.Min(total, hookLength), 0, "volledige korte audio");

        // Vermijd intro en pure outro wanneer daar ruimte voor is. Bij korte items wordt het zoekgebied automatisch ruimer.
        var searchStart = total >= 60 ? Math.Min(25, total * 0.18) : Math.Max(0, total * 0.08);
        var searchEnd = total >= 60 ? Math.Max(searchStart + hookLength, total - Math.Min(25, total * 0.12)) : total - Math.Max(0.5, total * 0.05);
        if (searchEnd - searchStart < hookLength)
        {
            searchStart = 0;
            searchEnd = total;
        }

        reader.CurrentTime = TimeSpan.FromSeconds(searchStart);
        var sampleRate = reader.WaveFormat.SampleRate;
        var channels = Math.Max(1, reader.WaveFormat.Channels);
        const double blockSeconds = 0.25;
        var framesPerBlock = Math.Max(256, (int)Math.Round(sampleRate * blockSeconds));
        var samplesPerBlock = framesPerBlock * channels;
        var buffer = new float[samplesPerBlock];
        var energy = new List<double>();
        var blocks = new List<double>();
        var position = searchStart;

        while (position < searchEnd)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = reader.Read(buffer, 0, buffer.Length);
            if (read <= 0) break;
            double sum = 0;
            for (var i = 0; i < read; i++) sum += buffer[i] * buffer[i];
            var rms = Math.Sqrt(sum / Math.Max(1, read));
            energy.Add(rms);
            blocks.Add(position);
            var framesRead = read / (double)channels;
            position += framesRead / sampleRate;
        }

        if (energy.Count == 0)
            return new HookAnalysisResult(searchStart, Math.Min(total, searchStart + hookLength), 0, "fallback");

        var wantedBlocks = Math.Max(1, (int)Math.Round(hookLength / blockSeconds));
        wantedBlocks = Math.Min(wantedBlocks, energy.Count);
        double running = 0;
        for (var i = 0; i < wantedBlocks; i++) running += energy[i];
        var bestScore = double.MinValue;
        var bestIndex = 0;

        for (var i = 0; i + wantedBlocks <= energy.Count; i++)
        {
            if (i > 0)
            {
                running -= energy[i - 1];
                running += energy[i + wantedBlocks - 1];
            }
            var average = running / wantedBlocks;
            var centerSeconds = blocks[Math.Min(blocks.Count - 1, i + wantedBlocks / 2)];
            var relative = total <= 0 ? 0.5 : centerSeconds / total;
            // Radiohooks zitten vaak in een herkenbaar, energiek midden-/refreingedeelte.
            // De positiebonus is bewust klein: audio-energie blijft doorslaggevend.
            var positionBonus = relative >= 0.30 && relative <= 0.78 ? 1.06 : relative >= 0.20 && relative <= 0.88 ? 1.02 : 1.0;
            var score = average * positionBonus;
            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        var hookIn = Math.Clamp(blocks[Math.Min(bestIndex, blocks.Count - 1)], 0, Math.Max(0, total - hookLength));
        var hookOut = Math.Min(total, hookIn + hookLength);
        return new HookAnalysisResult(hookIn, hookOut, bestScore, "energie/refrein-scan");
    }

    public static (double In, double Out)? ReadHookRange(Song song, double maxSeconds = 10)
    {
        var hookIn = song.CueMarkers.FirstOrDefault(x => Canonical(x.Name) == "hookin")?.Seconds;
        var hookOut = song.CueMarkers.FirstOrDefault(x => Canonical(x.Name) == "hookout")?.Seconds;
        if (!hookIn.HasValue || !hookOut.HasValue || hookOut.Value <= hookIn.Value) return null;
        var limit = Math.Clamp(maxSeconds, 1, 10);
        return (Math.Max(0, hookIn.Value), Math.Min(hookOut.Value, hookIn.Value + limit));
    }

    public static double ResolveFadeStartSeconds(Song song, double hookIn, double hookOut)
    {
        var duration = Math.Max(0.01, hookOut - hookIn);
        var marker = song.CueMarkers.FirstOrDefault(x => Canonical(x.Name) == "hookfade")?.Seconds;
        if (marker.HasValue && marker.Value > hookIn && marker.Value < hookOut)
            return Math.Clamp(marker.Value - hookIn, 0, duration);

        // Bij een zeer korte hook schalen we de fade een beetje mee; bij normale hooks is 350 ms de standaard.
        var fadeLength = Math.Clamp(duration * 0.18, 0.12, CurrentFadeOutSeconds);
        return Math.Max(0, duration - fadeLength);
    }

    public static double ResolveStartNextSeconds(Song song, double hookIn, double hookOut)
    {
        var duration = Math.Max(0.01, hookOut - hookIn);
        var fadeStart = ResolveFadeStartSeconds(song, hookIn, hookOut);
        // Start Next iets vóór de fade. Bij zeer korte hooks nooit vóór 45% van de clip,
        // zodat een nummerjingle/effect de hook niet praktisch volledig bedekt.
        var lead = Math.Min(CurrentStartNextLeadSeconds, Math.Max(0.04, duration * 0.30));
        var earliest = duration * 0.45;
        return Math.Clamp(fadeStart - lead, Math.Min(earliest, fadeStart), fadeStart);
    }

    public static string GetHookExportPath(Song song, string outputFolder, double maxSeconds = 10)
    {
        var identity = $"{song.Artist} - {song.Title}";
        var safe = ExportFileNameService.ToAsciiFilePart(identity, "Hook", 110);
        var suffix = Math.Abs(song.Id).ToString(CultureInfo.InvariantCulture);
        var normalizedMax = Math.Clamp(maxSeconds, 1, 10);
        // 1.5.47: 10 s behoudt exact de historische bestandsnaam. Kortere/custom hooks
        // krijgen een eigen pad; anders kunnen twee lijsten met bv. 6 s en 10 s dezelfde
        // __ID_HOOK.mp3 overschrijven tijdens parallelle stationplanning.
        if (Math.Abs(normalizedMax - 10.0) < 0.0005)
            return Path.Combine(outputFolder, $"{safe}__{suffix}_HOOK.mp3");
        var secondsToken = normalizedMax.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', 'p');
        return Path.Combine(outputFolder, $"{safe}__{suffix}_HOOK_{secondsToken}s.mp3");
    }

    public string ExportMp3(Song song, string audioPath, string outputFolder, double maxSeconds = 10)
    {
        if (string.IsNullOrWhiteSpace(audioPath) || !File.Exists(audioPath))
            throw new FileNotFoundException("Audiobestand voor hookexport niet gevonden.", audioPath);
        var range = ReadHookRange(song, maxSeconds) ?? throw new InvalidOperationException("Hook In/Hook Out ontbreken of zijn ongeldig.");
        var duration = Math.Clamp(range.Out - range.In, 0.25, 10.0);
        Directory.CreateDirectory(outputFolder);

        var destination = GetHookExportPath(song, outputFolder, maxSeconds);
        var temp = destination + ".tmp.mp3";

        try
        {
            if (File.Exists(temp)) File.Delete(temp);
            using var reader = new AudioFileReader(audioPath);
            ISampleProvider segment = new OffsetSampleProvider(reader)
            {
                SkipOver = TimeSpan.FromSeconds(range.In),
                Take = TimeSpan.FromSeconds(duration)
            };

            // 1.4.64: de fade wordt fysiek in de hook-MP3 gerenderd. Een handmatige
            // Hook Fade-marker krijgt voorrang; anders start de standaardfade vlak voor Hook Out.
            var fadeStart = ResolveFadeStartSeconds(song, range.In, range.In + duration);
            segment = new TailFadeSampleProvider(segment, duration, fadeStart);

            MediaFoundationEncoder.EncodeToMp3(segment.ToWaveProvider16(), temp);
            if (!File.Exists(temp) || new FileInfo(temp).Length == 0)
                throw new IOException("De MP3-encoder maakte een leeg hookbestand.");
            File.Move(temp, destination, true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
        return destination;
    }

    sealed class TailFadeSampleProvider : ISampleProvider
    {
        readonly ISampleProvider _source;
        readonly double _durationSeconds;
        readonly double _fadeStartSeconds;
        long _samplePosition;

        public TailFadeSampleProvider(ISampleProvider source, double durationSeconds, double fadeStartSeconds)
        {
            _source = source;
            _durationSeconds = Math.Max(0.001, durationSeconds);
            _fadeStartSeconds = Math.Clamp(fadeStartSeconds, 0, _durationSeconds);
            WaveFormat = source.WaveFormat;
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            var read = _source.Read(buffer, offset, count);
            var channels = Math.Max(1, WaveFormat.Channels);
            var sampleRate = Math.Max(1, WaveFormat.SampleRate);
            var fadeLength = Math.Max(0.001, _durationSeconds - _fadeStartSeconds);

            for (var i = 0; i < read; i++)
            {
                var frame = (_samplePosition + i) / channels;
                var seconds = frame / (double)sampleRate;
                if (seconds < _fadeStartSeconds) continue;
                var gain = Math.Clamp((_durationSeconds - seconds) / fadeLength, 0.0, 1.0);
                buffer[offset + i] *= (float)gain;
            }

            _samplePosition += read;
            return read;
        }
    }

    static string Canonical(string? value)
        => new string((value ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

}

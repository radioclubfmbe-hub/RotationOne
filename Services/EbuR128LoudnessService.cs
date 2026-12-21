using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Managed EBU R128 / ITU-R BS.1770 style integrated-loudness scanner.
/// Audio is decoded with the same robust Windows/NAudio strategy as the cue editor,
/// resampled to 48 kHz, K-weighted, measured in 400 ms blocks with 75% overlap,
/// and gated at -70 LUFS plus the relative -10 LU threshold.
/// </summary>
public static class EbuR128LoudnessService
{
    public sealed record Result(
        bool Success,
        double? LoudnessLufs,
        double? PeakLinear,
        double? PeakDbfs,
        double DurationSeconds,
        int SampleRate,
        int Channels,
        string Message);

    const int AnalysisRate = 48000;
    const int StepFrames = AnalysisRate / 10; // 100 ms
    const int WindowSteps = 4;                 // 400 ms window, 75% overlap

    public static Result Analyze(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return new(false, null, null, null, 0, 0, 0, "Audiobestand niet gevonden.");

        try
        {
            var opened = OpenAudio(path);
            using (opened.Owner)
            {
                // Track the decoded source sample peak before any resampling. The R128
                // K-weighting path itself is standardized at 48 kHz below.
                var peakTracker = new PeakTrackingSampleProvider(opened.Provider);
                ISampleProvider provider = peakTracker;
                if (provider.WaveFormat.SampleRate != AnalysisRate)
                    provider = new WdlResamplingSampleProvider(provider, AnalysisRate);

                var channels = Math.Max(1, provider.WaveFormat.Channels);
                var filters = Enumerable.Range(0, channels)
                    .Select(_ => new KWeightingFilter())
                    .ToArray();
                var weights = ChannelWeights(channels);

                var chunkSquares = new double[channels];
                var window = new Queue<double[]>();
                var blockEnergies = new List<double>(Math.Max(16, (int)(opened.DurationSeconds * 10)));
                var totalSquares = new double[channels];
                long totalFrames = 0;
                var framesInChunk = 0;

                var buffer = new float[32768 - (32768 % channels)];
                int read;
                while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var complete = read - (read % channels);
                    for (var i = 0; i < complete; i += channels)
                    {
                        for (var ch = 0; ch < channels; ch++)
                        {
                            var sample = Math.Clamp(buffer[i + ch], -8f, 8f);
                            var weighted = filters[ch].Process(sample);
                            var square = weighted * weighted;
                            chunkSquares[ch] += square;
                            totalSquares[ch] += square;
                        }

                        totalFrames++;
                        framesInChunk++;
                        if (framesInChunk >= StepFrames)
                        {
                            PushChunk(chunkSquares, window, blockEnergies, weights);
                            Array.Clear(chunkSquares, 0, chunkSquares.Length);
                            framesInChunk = 0;
                        }
                    }
                }

                if (totalFrames <= 0)
                    return new(false, null, null, null, 0, AnalysisRate, channels, "Audiobestand bevat geen decodeerbare samples.");

                var peak = peakTracker.PeakLinear;

                // For very short imaging items (<400 ms), there is no complete R128 gating window.
                // Keep the same K-weighting but use the entire item as one ungated measurement.
                double loudness;
                if (blockEnergies.Count == 0)
                {
                    var z = 0.0;
                    for (var ch = 0; ch < channels; ch++)
                        z += weights[ch] * (totalSquares[ch] / totalFrames);
                    if (z <= 0) return new(true, null, peak, ToDb(peak), totalFrames / (double)AnalysisRate, AnalysisRate, channels, "Stilte: geen bruikbare LUFS-waarde.");
                    loudness = LoudnessFromEnergy(z);
                }
                else
                {
                    loudness = IntegratedLoudness(blockEnergies);
                    if (double.IsNaN(loudness) || double.IsInfinity(loudness))
                        return new(true, null, peak, ToDb(peak), totalFrames / (double)AnalysisRate, AnalysisRate, channels, "Stilte: geen bruikbare LUFS-waarde.");
                }

                var duration = totalFrames / (double)AnalysisRate;
                return new(true, loudness, peak, ToDb(peak), duration, AnalysisRate, channels,
                    $"EBU R128 analyse klaar: {loudness:0.00} LUFS.");
            }
        }
        catch (OperationCanceledException)
        {
            return new(false, null, null, null, 0, 0, 0, "Analyse geannuleerd.");
        }
        catch (Exception ex)
        {
            return new(false, null, null, null, 0, 0, 0, ex.Message);
        }
    }

    static void PushChunk(double[] chunkSquares, Queue<double[]> window, List<double> blockEnergies, double[] weights)
    {
        window.Enqueue((double[])chunkSquares.Clone());
        while (window.Count > WindowSteps) window.Dequeue();
        if (window.Count < WindowSteps) return;

        var z = 0.0;
        for (var ch = 0; ch < weights.Length; ch++)
        {
            var sum = 0.0;
            foreach (var chunk in window) sum += chunk[ch];
            z += weights[ch] * (sum / (StepFrames * WindowSteps));
        }
        if (z > 0) blockEnergies.Add(z);
    }

    static double IntegratedLoudness(List<double> energies)
    {
        // Absolute gate at -70 LUFS.
        var absolute = energies.Where(z => z > 0 && LoudnessFromEnergy(z) >= -70.0).ToList();
        if (absolute.Count == 0) return double.NaN;

        var ungatedEnergy = absolute.Average();
        var relativeThreshold = LoudnessFromEnergy(ungatedEnergy) - 10.0;
        var relative = absolute.Where(z => LoudnessFromEnergy(z) >= relativeThreshold).ToList();
        if (relative.Count == 0) return double.NaN;
        return LoudnessFromEnergy(relative.Average());
    }

    static double LoudnessFromEnergy(double z) => -0.691 + 10.0 * Math.Log10(Math.Max(z, 1e-30));
    static double? ToDb(double value) => value > 0 ? 20.0 * Math.Log10(value) : null;

    static double[] ChannelWeights(int channels)
    {
        var w = Enumerable.Repeat(1.0, channels).ToArray();
        // Typical WAVEFORMATEXTENSIBLE 5.1 order: L R C LFE Ls Rs.
        if (channels >= 6)
        {
            w[3] = 0.0;             // LFE is excluded by BS.1770
            w[4] = Math.Sqrt(2.0);  // surround channels
            w[5] = Math.Sqrt(2.0);
        }
        return w;
    }

    static (IDisposable Owner, ISampleProvider Provider, double DurationSeconds) OpenAudio(string path)
    {
        Span<byte> header = stackalloc byte[12];
        using (var fs = File.OpenRead(path)) _ = fs.Read(header);

        static bool IsMpeg(ReadOnlySpan<byte> h)
            => h.Length >= 3 && (h[0] == (byte)'I' && h[1] == (byte)'D' && h[2] == (byte)'3' ||
                                h.Length >= 2 && h[0] == 0xFF && (h[1] & 0xE0) == 0xE0);

        static (IDisposable Owner, ISampleProvider Provider, double DurationSeconds) Finish(WaveStream stream)
        {
            try { return (stream, stream.ToSampleProvider(), Math.Max(0.01, stream.TotalTime.TotalSeconds)); }
            catch { stream.Dispose(); throw; }
        }

        var errors = new List<Exception>();
        var isWave = header.Length >= 12 && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F';
        var isAiff = header.Length >= 12 && header[0] == (byte)'F' && header[1] == (byte)'O' && header[2] == (byte)'R' && header[3] == (byte)'M';

        if (isWave)
        {
            try { return Finish(new WaveFileReader(path)); } catch (Exception ex) { errors.Add(ex); }
            try
            {
                var source = new WaveFileReader(path);
                try { return Finish(WaveFormatConversionStream.CreatePcmStream(source)); }
                catch { source.Dispose(); throw; }
            }
            catch (Exception ex) { errors.Add(ex); }
            try { return Finish(new MediaFoundationReader(path)); } catch (Exception ex) { errors.Add(ex); }
        }
        else if (isAiff)
        {
            try { return Finish(new AiffFileReader(path)); } catch (Exception ex) { errors.Add(ex); }
        }
        else if (IsMpeg(header))
        {
            try { return Finish(new Mp3FileReader(path)); } catch (Exception ex) { errors.Add(ex); }
            try { return Finish(new MediaFoundationReader(path)); } catch (Exception ex) { errors.Add(ex); }
        }
        else
        {
            try { return Finish(new AudioFileReader(path)); } catch (Exception ex) { errors.Add(ex); }
            try { return Finish(new MediaFoundationReader(path)); } catch (Exception ex) { errors.Add(ex); }
        }

        throw new InvalidDataException($"Audio kan niet worden gedecodeerd: {Path.GetFileName(path)}.", new AggregateException(errors));
    }


    sealed class PeakTrackingSampleProvider : ISampleProvider
    {
        readonly ISampleProvider _source;
        public WaveFormat WaveFormat => _source.WaveFormat;
        public double PeakLinear { get; private set; }

        public PeakTrackingSampleProvider(ISampleProvider source) => _source = source;

        public int Read(float[] buffer, int offset, int count)
        {
            var read = _source.Read(buffer, offset, count);
            var end = offset + read;
            for (var i = offset; i < end; i++)
                PeakLinear = Math.Max(PeakLinear, Math.Abs(buffer[i]));
            return read;
        }
    }

    sealed class KWeightingFilter
    {
        readonly Biquad _shelf = new(1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585);
        readonly Biquad _highPass = new(1.0, -2.0, 1.0, -1.99004745483398, 0.99007225036621);
        public double Process(double sample) => _highPass.Process(_shelf.Process(sample));
    }

    sealed class Biquad
    {
        readonly double _b0, _b1, _b2, _a1, _a2;
        double _z1, _z2;
        public Biquad(double b0, double b1, double b2, double a1, double a2)
        { _b0 = b0; _b1 = b1; _b2 = b2; _a1 = a1; _a2 = a2; }
        public double Process(double x)
        {
            var y = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * y + _z2;
            _z2 = _b2 * x - _a2 * y;
            return y;
        }
    }
}

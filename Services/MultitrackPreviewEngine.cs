using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using NAudio.CoreAudioApi;
using System.Threading;
using System.Threading.Tasks;

namespace VersuzMusicPlanner.Services;

public sealed class MultitrackPreviewTrack
{
    public string FilePath { get; init; } = "";
    public double TimelineStartSeconds { get; init; }
    public double DurationSeconds { get; init; }
    public double CueInSeconds { get; init; }
    public double CueOutSeconds { get; init; }
    public double GainDb { get; init; }
    public double FadeInSeconds { get; init; }
    public double FadeOutSeconds { get; init; }
    public string Curve { get; init; } = "Lineair";
    public bool Muted { get; init; }
    public bool Solo { get; init; }
    public bool IsSweeper { get; init; }
    public double DuckOthersDb { get; init; } = -8;
}

internal sealed class NAudioMultitrackPreviewEngine : IDisposable
{
    const int SampleRate = 44100;
    static readonly ConcurrentDictionary<string, DecodedAudio> DecodedCache = new(StringComparer.OrdinalIgnoreCase);
    static readonly object CacheTrimLock = new();
    const long MaximumDecodedCacheBytes = 1_200_000_000;
    const int Channels = 2;
    readonly List<IDisposable> _owned = new();
    readonly Stopwatch _clock = new();
    IWavePlayer? _output;
    IWaveProvider? _snapshotWaveProvider;
    float[]? _snapshotSamples;
    long _bufferUnderruns;
    double _timelineStart;
    double _previewLength;
    bool _paused;

    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;
    public bool IsPaused => _paused;
    public double TimelinePositionSeconds => _timelineStart + Math.Min(_clock.Elapsed.TotalSeconds, _previewLength);
    public double BufferedSeconds => _snapshotSamples is null ? 0 : Math.Max(0, _previewLength - _clock.Elapsed.TotalSeconds);
    public long BufferUnderruns => Interlocked.Read(ref _bufferUnderruns);
    public event EventHandler? PlaybackStopped;

    public void Start(IEnumerable<MultitrackPreviewTrack> tracks, double timelineStartSeconds, double previewLengthSeconds)
    {
        Stop();
        _timelineStart = Math.Max(0, timelineStartSeconds);
        _previewLength = Math.Max(0.25, previewLengthSeconds);
        var end = _timelineStart + _previewLength;
        var sourceTracks = tracks.Where(x => !x.Muted && File.Exists(x.FilePath) && x.DurationSeconds > 0 && x.TimelineStartSeconds < end && x.TimelineStartSeconds + x.DurationSeconds > _timelineStart).ToList();
        if (sourceTracks.Any(x => x.Solo)) sourceTracks = sourceTracks.Where(x => x.Solo).ToList();
        if (sourceTracks.Count == 0) throw new InvalidOperationException("Geen afspeelbare audio-items in dit tijdsvenster.");

        var mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels)) { ReadFully = true };
        var sweeperWindows = sourceTracks.Where(x => x.IsSweeper).Select(x => new DuckWindow(
            Math.Max(0, x.TimelineStartSeconds - _timelineStart),
            Math.Max(0, x.TimelineStartSeconds - _timelineStart) + Math.Max(0.05, (x.CueOutSeconds > x.CueInSeconds ? x.CueOutSeconds - x.CueInSeconds : x.DurationSeconds)),
            Math.Clamp(x.DuckOthersDb, -24, 0))).ToList();
        var decodeErrors = new List<string>();
        var addedInputs = 0;
        foreach (var track in sourceTracks)
        {
            // AudioFileReader uses Media Foundation for MP3 and creates a COM source reader
            // on the caller thread. WaveOut reads on another worker thread, which can cause
            // InvalidCastException/COM marshaling failures. Prefer NAudio's managed MP3/WAV
            // readers and keep Media Foundation only as a guarded fallback.
            var elapsedInTrack = Math.Max(0, _timelineStart - track.TimelineStartSeconds);
            var delay = Math.Max(0, track.TimelineStartSeconds - _timelineStart);
            var audibleDuration = track.CueOutSeconds > track.CueInSeconds
                ? track.CueOutSeconds - track.CueInSeconds
                : track.DurationSeconds;
            var available = Math.Min(audibleDuration - elapsedInTrack, _previewLength - delay);
            if (available <= 0) continue;
            var sourceOffset = Math.Max(0, track.CueInSeconds + elapsedInTrack);
            // Decodeer vóór WaveOut start naar RAM. De realtime audiothread leest daarna
            // uitsluitend uit float-arrays en hoeft geen MP3/Media Foundation I/O meer te doen.
            // Dit gebruikt bewust meer CPU/RAM bij het voorbereiden, maar voorkomt haperingen.
            try
            {
                var decoded = GetOrDecode(track.FilePath);
                var provider = decoded.CreateProvider(sourceOffset, available);
                mixer.AddMixerInput(new ScheduledTrackSampleProvider(provider, delay, elapsedInTrack, available, audibleDuration,
                    track.GainDb, track.FadeInSeconds, track.FadeOutSeconds, track.Curve, track.IsSweeper ? Array.Empty<DuckWindow>() : sweeperWindows));
                addedInputs++;
            }
            catch (Exception ex)
            {
                decodeErrors.Add($"{Path.GetFileName(track.FilePath)}: {ex.Message}");
            }
        }

        if (addedInputs == 0)
            throw new InvalidOperationException("Geen geselecteerde audiolaag kon worden gedecodeerd. " + string.Join(" | ", decodeErrors));

        var limited = new OffsetSampleProvider(mixer) { Take = TimeSpan.FromSeconds(_previewLength) };

        // 0.7.02: maak vóór Play één vaste lokale playback-snapshot. De twee songs,
        // sweepers, fades en ducking worden één keer gemengd. Tijdens playback leest
        // WASAPI uitsluitend sequentieel uit deze float-array: geen producer-task,
        // geen ringbuffer die kan leeglopen en geen bestands-I/O of resampling.
        _snapshotSamples = RenderSnapshot(limited, _previewLength);
        var snapshotProvider = new MemorySampleProvider(
            _snapshotSamples, 0, _snapshotSamples.Length,
            WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels));
        _snapshotWaveProvider = snapshotProvider.ToWaveProvider();
        Interlocked.Exchange(ref _bufferUnderruns, 0);

        try
        {
            _output = new WasapiOut(AudioClientShareMode.Shared, true, 180);
            _output.Init(_snapshotWaveProvider);
        }
        catch
        {
            // Sommige Remote Desktop-/serveraudioapparaten ondersteunen WASAPI niet goed.
            // Gebruik dan WaveOut met ruime buffers, nog altijd vanuit dezelfde snapshot.
            _output?.Dispose();
            _output = new WaveOutEvent { DesiredLatency = 250, NumberOfBuffers = 10 };
            _output.Init(_snapshotWaveProvider);
        }

        _output.PlaybackStopped += OnPlaybackStopped;
        _clock.Restart();
        _paused = false;
        _output.Play();
    }

    public void Pause()
    {
        if (_output?.PlaybackState != PlaybackState.Playing) return;
        _output.Pause(); _clock.Stop(); _paused = true;
    }

    public void Resume()
    {
        if (_output?.PlaybackState != PlaybackState.Paused) return;
        _output.Play(); _clock.Start(); _paused = false;
    }

    public void Stop()
    {
        if (_output is not null)
        {
            _output.PlaybackStopped -= OnPlaybackStopped;
            try { _output.Stop(); } catch { }
            _output.Dispose();
            _output = null;
        }

        _snapshotWaveProvider = null;
        _snapshotSamples = null;
        _clock.Reset();
        _paused = false;
        foreach (var item in _owned) item.Dispose();
        _owned.Clear();
    }

    static float[] RenderSnapshot(ISampleProvider source, double previewLengthSeconds)
    {
        var requested = (long)Math.Ceiling(Math.Max(0.25, previewLengthSeconds) * SampleRate * Channels);
        if (requested > int.MaxValue)
            throw new InvalidOperationException("De geselecteerde preview is te lang om veilig in het geheugen te mengen.");

        var result = new float[(int)requested];
        var position = 0;
        const int blockSamples = 32768;
        while (position < result.Length)
        {
            var wanted = Math.Min(blockSamples, result.Length - position);
            var read = source.Read(result, position, wanted);
            if (read <= 0) break;
            position += read;
        }

        if (position == result.Length) return result;
        if (position <= 0) throw new InvalidOperationException("De voorbereide mix bevat geen audio.");
        Array.Resize(ref result, position);
        return result;
    }

    void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        _clock.Stop(); _paused = false;
        PlaybackStopped?.Invoke(this, EventArgs.Empty);
    }


    static DecodedAudio GetOrDecode(string path)
    {
        var fi = new FileInfo(path);
        var key = $"{Path.GetFullPath(path)}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
        if (DecodedCache.TryGetValue(key, out var cached))
        {
            cached.LastUsedUtc = DateTime.UtcNow;
            return cached;
        }

        var decoded = DecodeWholeFile(path);
        DecodedCache[key] = decoded;
        TrimDecodedCache();
        return decoded;
    }

    static DecodedAudio DecodeWholeFile(string path)
    {
        var stream = OpenAudioStreamRobust(path);
        using (stream)
        {
            var provider = ConvertFormat(stream.ToSampleProvider(), SampleRate, Channels);
            var data = new List<float>(Math.Max(8192, (int)Math.Min(int.MaxValue, stream.TotalTime.TotalSeconds * SampleRate * Channels)));
            var buffer = new float[SampleRate * Channels];
            int read;
            while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i < read; i++) data.Add(buffer[i]);
            }
            return new DecodedAudio(data.ToArray(), WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels));
        }
    }


    static WaveStream OpenAudioStreamRobust(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var errors = new List<Exception>();

        WaveStream Validate(WaveStream candidate)
        {
            try
            {
                _ = candidate.ToSampleProvider();
                return candidate;
            }
            catch
            {
                candidate.Dispose();
                throw;
            }
        }

        if (extension == ".wav")
        {
            try { return Validate(new WaveFileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }

            try
            {
                var source = new WaveFileReader(path);
                try { return Validate(WaveFormatConversionStream.CreatePcmStream(source)); }
                catch { source.Dispose(); throw; }
            }
            catch (Exception ex) { errors.Add(ex); }

            try { return Validate(new MediaFoundationReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }
        else if (extension is ".aif" or ".aiff")
        {
            try { return Validate(new AiffFileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }
        else if (extension == ".mp3")
        {
            try { return Validate(new Mp3FileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
            try { return Validate(new MediaFoundationReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }
        else
        {
            try { return Validate(new AudioFileReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
            try { return Validate(new MediaFoundationReader(path)); }
            catch (Exception ex) { errors.Add(ex); }
        }

        throw new InvalidDataException(
            $"Audiobestand kan niet worden gedecodeerd: {Path.GetFileName(path)}. " +
            "Mogelijk gebruikt de WAV een niet-ondersteunde codec of is de header beschadigd.",
            new AggregateException(errors));
    }

    static void TrimDecodedCache()
    {
        lock (CacheTrimLock)
        {
            long total = DecodedCache.Values.Sum(x => x.SizeBytes);
            if (total <= MaximumDecodedCacheBytes) return;
            foreach (var entry in DecodedCache.OrderBy(x => x.Value.LastUsedUtc).ToList())
            {
                if (total <= MaximumDecodedCacheBytes * 0.75) break;
                if (DecodedCache.TryRemove(entry.Key, out var removed)) total -= removed.SizeBytes;
            }
        }
    }

    sealed class DecodedAudio
    {
        readonly float[] _samples;
        readonly WaveFormat _format;
        public DateTime LastUsedUtc { get; set; } = DateTime.UtcNow;
        public long SizeBytes => (long)_samples.Length * sizeof(float);

        public DecodedAudio(float[] samples, WaveFormat format) { _samples = samples; _format = format; }

        public ISampleProvider CreateProvider(double offsetSeconds, double takeSeconds)
        {
            var start = Math.Clamp((long)Math.Floor(offsetSeconds * _format.SampleRate) * _format.Channels, 0, _samples.LongLength);
            var count = Math.Clamp((long)Math.Ceiling(takeSeconds * _format.SampleRate) * _format.Channels, 0, _samples.LongLength - start);
            return new MemorySampleProvider(_samples, (int)start, (int)count, _format);
        }
    }

    sealed class MemorySampleProvider : ISampleProvider
    {
        readonly float[] _samples;
        readonly int _end;
        int _position;
        public MemorySampleProvider(float[] samples, int offset, int count, WaveFormat format)
        {
            _samples = samples; _position = offset; _end = Math.Min(samples.Length, offset + count); WaveFormat = format;
        }
        public WaveFormat WaveFormat { get; }
        public int Read(float[] buffer, int offset, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            if (offset < 0 || count < 0 || offset > buffer.Length - count)
                throw new ArgumentOutOfRangeException(nameof(offset), "Ongeldige audiobuffergrenzen.");

            var available = Math.Min(count, Math.Max(0, _end - _position));
            if (available <= 0) return 0;

            // Gebruik typed spans in plaats van Array.Copy. Zo kan de audiothread nooit
            // een ArrayTypeMismatchException krijgen door runtime-arraycovariantie.
            _samples.AsSpan(_position, available).CopyTo(buffer.AsSpan(offset, available));
            _position += available;
            return available;
        }
    }

    static ISampleProvider ConvertFormat(ISampleProvider input, int sampleRate, int channels)
    {
        ISampleProvider result = input;
        if (result.WaveFormat.SampleRate != sampleRate) result = new WdlResamplingSampleProvider(result, sampleRate);
        if (result.WaveFormat.Channels == 1 && channels == 2) result = new MonoToStereoSampleProvider(result);
        else if (result.WaveFormat.Channels > 2 && channels == 2) result = new MultiplexingSampleProvider(new[] { result }, 2);
        return result;
    }


    readonly record struct DuckWindow(double StartSeconds, double EndSeconds, double GainDb);

    public void Dispose() => Stop();

    sealed class ScheduledTrackSampleProvider : ISampleProvider
    {
        readonly ISampleProvider _source;
        readonly int _channels;
        readonly long _delaySamples;
        readonly long _takeSamples;
        readonly double _sourceStartSeconds;
        readonly double _trackDurationSeconds;
        readonly double _gain;
        readonly double _fadeIn;
        readonly double _fadeOut;
        readonly string _curve;
        readonly IReadOnlyList<DuckWindow> _duckWindows;
        long _position;
        bool _sourceFailed;

        public ScheduledTrackSampleProvider(ISampleProvider source, double delaySeconds, double skipSeconds, double takeSeconds,
            double trackDurationSeconds, double gainDb, double fadeInSeconds, double fadeOutSeconds, string curve, IReadOnlyList<DuckWindow> duckWindows)
        {
            _source = source; WaveFormat = source.WaveFormat; _channels = WaveFormat.Channels;
            _delaySamples = SecondsToSamples(delaySeconds, WaveFormat);
            _takeSamples = SecondsToSamples(takeSeconds, WaveFormat);
            _sourceStartSeconds = skipSeconds; _trackDurationSeconds = trackDurationSeconds;
            _gain = Math.Pow(10, gainDb / 20.0); _fadeIn = Math.Max(0, fadeInSeconds); _fadeOut = Math.Max(0, fadeOutSeconds); _curve = curve ?? ""; _duckWindows = duckWindows;
        }

        public WaveFormat WaveFormat { get; }

        public int Read(float[] buffer, int offset, int count)
        {
            Array.Clear(buffer, offset, count);
            if (_position >= _delaySamples + _takeSamples) return 0;
            var written = 0;
            if (_position < _delaySamples)
            {
                var zeros = (int)Math.Min(count, _delaySamples - _position);
                _position += zeros; written += zeros;
                if (written == count) return written;
            }
            var contentPosition = _position - _delaySamples;
            var wanted = (int)Math.Min(count - written, _takeSamples - contentPosition);
            if (wanted <= 0) return written;
            int read;
            try
            {
                read = _sourceFailed ? 0 : _source.Read(buffer, offset + written, wanted);
            }
            catch (Exception)
            {
                // A single corrupt/unsupported source must not terminate the complete
                // multitrack preview or crash the application from the audio callback.
                _sourceFailed = true;
                read = 0;
            }
            for (var i = 0; i < read; i++)
            {
                var frame = (contentPosition + i) / _channels;
                var localSeconds = _sourceStartSeconds + frame / (double)WaveFormat.SampleRate;
                var envelope = Envelope(localSeconds);
                var previewSeconds = (_position + i) / (double)(WaveFormat.SampleRate * _channels);
                var duck = 1.0;
                foreach (var window in _duckWindows)
                {
                    if (previewSeconds >= window.StartSeconds && previewSeconds <= window.EndSeconds)
                    {
                        duck = Math.Min(duck, Math.Pow(10, window.GainDb / 20.0));
                    }
                }
                buffer[offset + written + i] = (float)Math.Clamp(buffer[offset + written + i] * _gain * envelope * duck, -1.0, 1.0);
            }
            _position += read; written += read;
            return written;
        }

        double Envelope(double localSeconds)
        {
            var value = 1.0;
            if (_fadeIn > 0 && localSeconds < _fadeIn) value *= Curve(Math.Clamp(localSeconds / _fadeIn, 0, 1), true);
            if (_fadeOut > 0 && localSeconds > _trackDurationSeconds - _fadeOut)
                value *= Curve(Math.Clamp((_trackDurationSeconds - localSeconds) / _fadeOut, 0, 1), false);
            return value;
        }

        double Curve(double value, bool fadeIn)
        {
            if (_curve.Contains("Equal", StringComparison.OrdinalIgnoreCase)) return Math.Sin(value * Math.PI / 2);
            if (_curve.Contains("S-curve", StringComparison.OrdinalIgnoreCase)) return value * value * (3 - 2 * value);
            if (_curve.Contains("duck", StringComparison.OrdinalIgnoreCase)) return fadeIn ? Math.Sqrt(value) : value * value;
            return value;
        }

        void SkipSource(double seconds)
        {
            var remaining = SecondsToSamples(seconds, WaveFormat);
            var scratch = new float[Math.Min(32768, Math.Max(1024, WaveFormat.SampleRate * WaveFormat.Channels / 4))];
            while (remaining > 0)
            {
                int read;
                try
                {
                    read = _source.Read(scratch, 0, (int)Math.Min(scratch.Length, remaining));
                }
                catch (Exception)
                {
                    _sourceFailed = true;
                    break;
                }
                if (read <= 0) break;
                remaining -= read;
            }
        }

        static long SecondsToSamples(double seconds, WaveFormat format)
            => (long)Math.Max(0, Math.Round(seconds * format.SampleRate) * format.Channels);
    }

}

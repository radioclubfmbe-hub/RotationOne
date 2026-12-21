using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Realtime BASSmix preview. In tegenstelling tot de oude preview wordt de volledige
/// 75 seconden niet eerst naar een grote float-array gerenderd. BASSmix leest de bronnen
/// realtime en plant ze op de mix-timeline.
/// </summary>
internal sealed class BassMultitrackPreviewEngine197 : IDisposable
{
    const uint SampleRate = 44100;
    const uint Channels = 2;

    readonly List<uint> _sources = new();
    readonly BassNative197.SyncProc _previewEndCallback;
    readonly BassNative197.SyncProc _stallCallback;
    uint _mixer;
    uint _previewEndSync;
    uint _stallSync;
    double _timelineStart;
    double _previewLength;
    long _bufferUnderruns;
    bool _stopping;

    internal BassMultitrackPreviewEngine197()
    {
        _previewEndCallback = OnPreviewEnd;
        _stallCallback = OnStall;
    }

    internal event EventHandler? PlaybackStopped;
    internal bool IsPlaying => _mixer != 0 && BassNative197.BASS_ChannelIsActive(_mixer) == BassNative197.BASS_ACTIVE_PLAYING;
    internal bool IsPaused => _mixer != 0 && BassNative197.BASS_ChannelIsActive(_mixer) == BassNative197.BASS_ACTIVE_PAUSED;
    internal long BufferUnderruns => Interlocked.Read(ref _bufferUnderruns);
    internal double LastStartMilliseconds { get; private set; }
    internal int LastSourceCount { get; private set; }

    internal double TimelinePositionSeconds
    {
        get
        {
            if (_mixer == 0) return _timelineStart;
            var pos = BassNative197.BASS_ChannelGetPosition(_mixer, BassNative197.BASS_POS_BYTE);
            if (pos == ulong.MaxValue) return _timelineStart;
            var seconds = BassNative197.BASS_ChannelBytes2Seconds(_mixer, pos);
            return _timelineStart + Math.Clamp(seconds, 0, _previewLength);
        }
    }

    internal double BufferedSeconds => Math.Max(0, _previewLength - (TimelinePositionSeconds - _timelineStart));

    internal void Start(IEnumerable<MultitrackPreviewTrack> tracks, double timelineStartSeconds, double previewLengthSeconds)
    {
        var startTimer = Stopwatch.StartNew();
        Stop();
        BassAudioRuntime197.EnsureInitialized();
        _timelineStart = Math.Max(0, timelineStartSeconds);
        _previewLength = Math.Max(0.25, previewLengthSeconds);
        var end = _timelineStart + _previewLength;
        var sourceTracks = tracks
            .Where(x => !x.Muted && File.Exists(x.FilePath) && x.DurationSeconds > 0 && x.TimelineStartSeconds < end && x.TimelineStartSeconds + x.DurationSeconds > _timelineStart)
            .ToList();
        if (sourceTracks.Any(x => x.Solo)) sourceTracks = sourceTracks.Where(x => x.Solo).ToList();
        if (sourceTracks.Count == 0) throw new InvalidOperationException("Geen afspeelbare audio-items in dit tijdsvenster.");

        _mixer = BassNative197.BASS_Mixer_StreamCreate(
            SampleRate,
            Channels,
            BassNative197.BASS_SAMPLE_FLOAT | BassNative197.BASS_MIXER_RESUME | BassNative197.BASS_MIXER_NONSTOP);
        if (_mixer == 0) ThrowLastError("BASSmix kon de realtime mixer niet maken");

        try
        {
            var sweeperWindows = sourceTracks
                .Where(x => x.IsSweeper)
                .Select(x => new DuckWindow(
                    Math.Max(0, x.TimelineStartSeconds - _timelineStart),
                    Math.Max(0, x.TimelineStartSeconds - _timelineStart) + Math.Max(0.05, x.CueOutSeconds > x.CueInSeconds ? x.CueOutSeconds - x.CueInSeconds : x.DurationSeconds),
                    Math.Clamp(x.DuckOthersDb, -24, 0)))
                .ToList();

            var errors = new List<string>();
            var added = 0;
            foreach (var track in sourceTracks)
            {
                try
                {
                    if (AddTrack(track, sweeperWindows)) added++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(track.FilePath)}: {ex.Message}");
                }
            }

            if (added == 0)
                throw new InvalidOperationException("Geen audiolaag kon aan BASSmix worden toegevoegd. " + string.Join(" | ", errors));

            var stopAt = BassNative197.BASS_ChannelSeconds2Bytes(_mixer, _previewLength);
            _previewEndSync = BassNative197.BASS_ChannelSetSync(
                _mixer,
                BassNative197.BASS_SYNC_POS | BassNative197.BASS_SYNC_MIXTIME,
                stopAt,
                _previewEndCallback,
                IntPtr.Zero);
            _stallSync = BassNative197.BASS_ChannelSetSync(_mixer, BassNative197.BASS_SYNC_STALL, 0, _stallCallback, IntPtr.Zero);
            Interlocked.Exchange(ref _bufferUnderruns, 0);

            if (!BassNative197.BASS_ChannelPlay(_mixer, true)) ThrowLastError("BASSmix kon playback niet starten");
            startTimer.Stop();
            LastStartMilliseconds = startTimer.Elapsed.TotalMilliseconds;
            LastSourceCount = added;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    bool AddTrack(MultitrackPreviewTrack track, IReadOnlyList<DuckWindow> sweeperWindows)
    {
        var elapsedInTrack = Math.Max(0, _timelineStart - track.TimelineStartSeconds);
        var delay = Math.Max(0, track.TimelineStartSeconds - _timelineStart);
        var audibleDuration = track.CueOutSeconds > track.CueInSeconds
            ? track.CueOutSeconds - track.CueInSeconds
            : track.DurationSeconds;
        var available = Math.Min(audibleDuration - elapsedInTrack, _previewLength - delay);
        if (available <= 0.01) return false;

        var sourceOffset = Math.Max(0, track.CueInSeconds + elapsedInTrack);
        var source = BassNative197.BASS_StreamCreateFile(
            BassNative197.BASS_FILE_NAME,
            track.FilePath,
            0,
            0,
            // FAST PATH 1.4.99: geen volledige prescan voor realtime Mix Editor-preview.
            // Cue-seeking gebeurt direct; offline rendering/metadata blijft onaangetast.
            BassNative197.BASS_UNICODE | BassNative197.BASS_SAMPLE_FLOAT | BassNative197.BASS_STREAM_DECODE | BassNative197.BASS_ASYNCFILE);
        if (source == 0) ThrowLastError("BASS kon bronbestand niet decoderen");
        _sources.Add(source);

        var sourcePosition = BassNative197.BASS_ChannelSeconds2Bytes(source, sourceOffset);
        if (!BassNative197.BASS_ChannelSetPosition(source, sourcePosition, BassNative197.BASS_POS_BYTE))
            ThrowLastError("BASS kon Cue In niet seeken");

        var gain = (float)Math.Clamp(Math.Pow(10, track.GainDb / 20.0), 0, 4);
        BassNative197.BASS_ChannelSetAttribute(source, BassNative197.BASS_ATTRIB_VOL, gain);

        var startBytes = BassNative197.BASS_ChannelSeconds2Bytes(_mixer, delay);
        var lengthBytes = BassNative197.BASS_ChannelSeconds2Bytes(_mixer, available);
        if (!BassNative197.BASS_Mixer_StreamAddChannelEx(
                _mixer,
                source,
                BassNative197.BASS_MIXER_CHAN_DOWNMIX | BassNative197.BASS_MIXER_CHAN_NORAMPIN,
                startBytes,
                lengthBytes))
            ThrowLastError("BASSmix kon bron niet in de timeline plaatsen");

        var nodes = BuildVolumeEnvelope(track, elapsedInTrack, audibleDuration, delay, available, sweeperWindows);
        if (nodes.Length >= 2)
        {
            if (!BassNative197.BASS_Mixer_ChannelSetEnvelope(source, BassNative197.BASS_MIXER_ENV_VOL, nodes, (uint)nodes.Length))
                ThrowLastError("BASSmix kon fade/duck-envelope niet instellen");
            var envelopePosition = BassNative197.BASS_ChannelSeconds2Bytes(_mixer, elapsedInTrack);
            BassNative197.BASS_Mixer_ChannelSetEnvelopePos(source, BassNative197.BASS_MIXER_ENV_VOL, envelopePosition);
        }
        return true;
    }

    BassNative197.MixerNode[] BuildVolumeEnvelope(
        MultitrackPreviewTrack track,
        double elapsedInTrack,
        double audibleDuration,
        double delay,
        double available,
        IReadOnlyList<DuckWindow> sweeperWindows)
    {
        var points = new SortedSet<double>();
        AddPoint(0);
        AddPoint(audibleDuration);
        AddPoint(elapsedInTrack);
        AddPoint(Math.Min(audibleDuration, elapsedInTrack + available));

        AddCurveSamples(0, Math.Min(audibleDuration, Math.Max(0, track.FadeInSeconds)));
        var fadeOutStart = Math.Max(0, audibleDuration - Math.Max(0, track.FadeOutSeconds));
        AddCurveSamples(fadeOutStart, audibleDuration);

        if (!track.IsSweeper)
        {
            foreach (var window in sweeperWindows)
            {
                // preview time = delay + (local - elapsedInTrack)
                var localStart = elapsedInTrack + (window.StartSeconds - delay);
                var localEnd = elapsedInTrack + (window.EndSeconds - delay);
                const double ramp = 0.025;
                AddPoint(localStart - ramp);
                AddPoint(localStart);
                AddPoint(localEnd);
                AddPoint(localEnd + ramp);
            }
        }

        var usable = points
            .Where(x => x >= -0.0001 && x <= audibleDuration + 0.0001)
            .Select(x => Math.Clamp(x, 0, audibleDuration))
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        var nodes = new List<BassNative197.MixerNode>(usable.Count);
        ulong last = ulong.MaxValue;
        foreach (var local in usable)
        {
            var pos = BassNative197.BASS_ChannelSeconds2Bytes(_mixer, local);
            if (pos == last) continue;
            last = pos;
            var level = (float)Math.Clamp(EnvelopeValue(track, local, audibleDuration) * DuckValue(track, local, elapsedInTrack, delay, sweeperWindows), 0, 1);
            nodes.Add(new BassNative197.MixerNode(pos, level));
        }
        return nodes.ToArray();

        void AddPoint(double value)
        {
            if (!double.IsNaN(value) && !double.IsInfinity(value)) points.Add(Math.Clamp(value, 0, audibleDuration));
        }

        void AddCurveSamples(double start, double end)
        {
            if (end - start <= 0.001) return;
            const int steps = 24;
            for (var i = 0; i <= steps; i++) AddPoint(start + (end - start) * i / steps);
        }
    }

    static double EnvelopeValue(MultitrackPreviewTrack track, double localSeconds, double trackDuration)
    {
        var value = 1.0;
        if (track.FadeInSeconds > 0 && localSeconds < track.FadeInSeconds)
            value *= Curve(Math.Clamp(localSeconds / track.FadeInSeconds, 0, 1), track.Curve, true);
        if (track.FadeOutSeconds > 0 && localSeconds > trackDuration - track.FadeOutSeconds)
            value *= Curve(Math.Clamp((trackDuration - localSeconds) / track.FadeOutSeconds, 0, 1), track.Curve, false);
        return value;
    }

    static double DuckValue(MultitrackPreviewTrack track, double localSeconds, double elapsedInTrack, double delay, IReadOnlyList<DuckWindow> windows)
    {
        if (track.IsSweeper) return 1;
        var previewSeconds = delay + (localSeconds - elapsedInTrack);
        var duck = 1.0;
        foreach (var window in windows)
        {
            if (previewSeconds >= window.StartSeconds && previewSeconds <= window.EndSeconds)
                duck = Math.Min(duck, Math.Pow(10, window.GainDb / 20.0));
        }
        return duck;
    }

    static double Curve(double value, string? curve, bool fadeIn)
    {
        value = Math.Clamp(value, 0, 1);
        var c = curve ?? "";
        if (c.Contains("Equal", StringComparison.OrdinalIgnoreCase)) return Math.Sin(value * Math.PI / 2);
        if (c.Contains("S-curve", StringComparison.OrdinalIgnoreCase)) return value * value * (3 - 2 * value);
        if (c.Contains("duck", StringComparison.OrdinalIgnoreCase)) return fadeIn ? Math.Sqrt(value) : value * value;
        return value;
    }

    internal void Pause()
    {
        if (_mixer != 0 && IsPlaying) BassNative197.BASS_ChannelPause(_mixer);
    }

    internal void Resume()
    {
        if (_mixer != 0 && IsPaused) BassNative197.BASS_ChannelPlay(_mixer, false);
    }

    internal void Stop()
    {
        _stopping = true;
        try
        {
            if (_mixer != 0)
            {
                try { BassNative197.BASS_ChannelStop(_mixer); } catch { }
                try { BassNative197.BASS_StreamFree(_mixer); } catch { }
            }
            _mixer = 0;
            _previewEndSync = 0;
            _stallSync = 0;
            foreach (var source in _sources)
            {
                try { BassNative197.BASS_StreamFree(source); } catch { }
            }
            _sources.Clear();
        }
        finally
        {
            _stopping = false;
        }
    }

    void OnPreviewEnd(uint handle, uint channel, uint data, IntPtr user)
    {
        if (_stopping) return;
        try { if (_mixer != 0) BassNative197.BASS_ChannelStop(_mixer); } catch { }
        PlaybackStopped?.Invoke(this, EventArgs.Empty);
    }

    void OnStall(uint handle, uint channel, uint data, IntPtr user)
    {
        // data == 0 betekent stall; een hervatting geeft een andere waarde.
        if (data == 0) Interlocked.Increment(ref _bufferUnderruns);
    }

    static void ThrowLastError(string prefix)
    {
        var error = BassNative197.BASS_ErrorGetCode();
        throw new InvalidOperationException($"{prefix}: {BassNative197.ErrorText(error)}.");
    }

    readonly record struct DuckWindow(double StartSeconds, double EndSeconds, double GainDb);

    public void Dispose() => Stop();
}

using System;
using System.Collections.Generic;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// 1.4.97: BASSmix is de voorkeursengine. De bewezen NAudio snapshot-engine blijft
/// volledig aanwezig als automatische fallback, zodat een BASS/device-probleem nooit
/// de Mix Editor onbruikbaar maakt.
/// </summary>
public sealed class MultitrackPreviewEngine : IDisposable
{
    readonly BassMultitrackPreviewEngine197 _bass = new();
    readonly NAudioMultitrackPreviewEngine _fallback = new();
    bool _usingBass;

    public MultitrackPreviewEngine()
    {
        _bass.PlaybackStopped += ForwardStopped;
        _fallback.PlaybackStopped += ForwardStopped;
    }

    public event EventHandler? PlaybackStopped;
    public string BackendName => _usingBass ? "BASSmix realtime" : "NAudio veilige fallback";
    public string LastBassFallbackReason { get; private set; } = "";
    public bool IsPlaying => _usingBass ? _bass.IsPlaying : _fallback.IsPlaying;
    public bool IsPaused => _usingBass ? _bass.IsPaused : _fallback.IsPaused;
    public double TimelinePositionSeconds => _usingBass ? _bass.TimelinePositionSeconds : _fallback.TimelinePositionSeconds;
    public double BufferedSeconds => _usingBass ? _bass.BufferedSeconds : _fallback.BufferedSeconds;
    public long BufferUnderruns => _usingBass ? _bass.BufferUnderruns : _fallback.BufferUnderruns;
    public double LastStartMilliseconds => _usingBass ? _bass.LastStartMilliseconds : 0;
    public int LastSourceCount => _usingBass ? _bass.LastSourceCount : 0;

    public void Start(IEnumerable<MultitrackPreviewTrack> tracks, double timelineStartSeconds, double previewLengthSeconds)
    {
        Stop();
        try
        {
            _bass.Start(tracks, timelineStartSeconds, previewLengthSeconds);
            _usingBass = true;
            LastBassFallbackReason = "";
        }
        catch (Exception ex)
        {
            try { _bass.Stop(); } catch { }
            _usingBass = false;
            LastBassFallbackReason = ex.Message;
            _fallback.Start(tracks, timelineStartSeconds, previewLengthSeconds);
        }
    }

    public void Pause()
    {
        if (_usingBass) _bass.Pause(); else _fallback.Pause();
    }

    public void Resume()
    {
        if (_usingBass) _bass.Resume(); else _fallback.Resume();
    }

    public void Stop()
    {
        try { _bass.Stop(); } catch { }
        try { _fallback.Stop(); } catch { }
    }

    void ForwardStopped(object? sender, EventArgs e) => PlaybackStopped?.Invoke(this, e);

    public void Dispose()
    {
        _bass.PlaybackStopped -= ForwardStopped;
        _fallback.PlaybackStopped -= ForwardStopped;
        _bass.Dispose();
        _fallback.Dispose();
    }
}

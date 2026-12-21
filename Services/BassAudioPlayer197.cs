using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace VersuzMusicPlanner.Services;

/// <summary>Snelle, synchroon seekbare BASS-player voor database audition.</summary>
internal sealed class BassAudioPlayer197 : IDisposable
{
    uint _stream;
    uint _endSync;
    uint _stallSync;
    long _bufferUnderruns;
    readonly BassNative197.SyncProc _endCallback;
    readonly BassNative197.SyncProc _stallCallback;

    internal BassAudioPlayer197()
    {
        _endCallback = OnEnd;
        _stallCallback = OnStall;
    }

    internal event EventHandler? PlaybackEnded;

    internal bool HasStream => _stream != 0;
    internal string SourcePath { get; private set; } = "";
    internal bool IsPlaying => _stream != 0 && BassNative197.BASS_ChannelIsActive(_stream) == BassNative197.BASS_ACTIVE_PLAYING;
    internal bool IsPaused => _stream != 0 && BassNative197.BASS_ChannelIsActive(_stream) == BassNative197.BASS_ACTIVE_PAUSED;
    internal double LastOpenMilliseconds { get; private set; }
    internal double LastPlayMilliseconds { get; private set; }
    internal long BufferUnderruns => Interlocked.Read(ref _bufferUnderruns);

    internal double DurationSeconds
    {
        get
        {
            if (_stream == 0) return 0;
            var bytes = BassNative197.BASS_ChannelGetLength(_stream, BassNative197.BASS_POS_BYTE);
            return bytes == ulong.MaxValue ? 0 : Math.Max(0, BassNative197.BASS_ChannelBytes2Seconds(_stream, bytes));
        }
    }

    internal double PositionSeconds
    {
        get
        {
            if (_stream == 0) return 0;
            var bytes = BassNative197.BASS_ChannelGetPosition(_stream, BassNative197.BASS_POS_BYTE);
            return bytes == ulong.MaxValue ? 0 : Math.Max(0, BassNative197.BASS_ChannelBytes2Seconds(_stream, bytes));
        }
    }

    internal void Open(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new FileNotFoundException("Audiobestand niet gevonden.", path);
        var sw = Stopwatch.StartNew();
        BassAudioRuntime197.EnsureInitialized();
        Close();

        // 1.4.99 FAST PATH: geen BASS_STREAM_PRESCAN bij interactief beluisteren.
        // Moderne BASS-versies hebben veel betere MP3-seeking zonder vooraf de hele file te scannen.
        // Hierdoor start een nieuwe song vrijwel direct, ook vanaf netwerk-/grote audiobestanden.
        _stream = BassNative197.BASS_StreamCreateFile(
            BassNative197.BASS_FILE_NAME,
            path,
            0,
            0,
            BassNative197.BASS_UNICODE | BassNative197.BASS_SAMPLE_FLOAT | BassNative197.BASS_ASYNCFILE);
        if (_stream == 0) ThrowLastError("Audio kon niet met BASS worden geopend");

        SourcePath = path;
        _endSync = BassNative197.BASS_ChannelSetSync(_stream, BassNative197.BASS_SYNC_END, 0, _endCallback, IntPtr.Zero);
        _stallSync = BassNative197.BASS_ChannelSetSync(_stream, BassNative197.BASS_SYNC_STALL, 0, _stallCallback, IntPtr.Zero);
        Interlocked.Exchange(ref _bufferUnderruns, 0);
        sw.Stop();
        LastOpenMilliseconds = sw.Elapsed.TotalMilliseconds;
    }

    internal void Play()
    {
        if (_stream == 0) throw new InvalidOperationException("Open eerst een audiobestand.");
        var sw = Stopwatch.StartNew();
        var duration = DurationSeconds;
        if (duration > 0 && PositionSeconds >= duration - 0.01) Seek(0);
        if (!BassNative197.BASS_ChannelPlay(_stream, false)) ThrowLastError("BASS kon playback niet starten");
        sw.Stop();
        LastPlayMilliseconds = sw.Elapsed.TotalMilliseconds;
    }

    internal void Pause()
    {
        if (_stream == 0) return;
        BassNative197.BASS_ChannelPause(_stream);
    }

    internal void Stop(bool rewind = true)
    {
        if (_stream == 0) return;
        BassNative197.BASS_ChannelStop(_stream);
        if (rewind) Seek(0);
    }

    internal void Seek(double seconds)
    {
        if (_stream == 0) return;
        var duration = DurationSeconds;
        var safe = duration > 0 ? Math.Clamp(seconds, 0, duration) : Math.Max(0, seconds);
        var bytes = BassNative197.BASS_ChannelSeconds2Bytes(_stream, safe);
        if (!BassNative197.BASS_ChannelSetPosition(_stream, bytes, BassNative197.BASS_POS_BYTE))
            ThrowLastError("BASS kon niet naar de gekozen audiopositie springen");
    }

    internal void SetGainDb(double gainDb)
    {
        if (_stream == 0) return;
        var linear = (float)Math.Clamp(Math.Pow(10, gainDb / 20.0), 0, 4);
        BassNative197.BASS_ChannelSetAttribute(_stream, BassNative197.BASS_ATTRIB_VOL, linear);
    }

    internal void Close()
    {
        if (_stream != 0)
        {
            try { BassNative197.BASS_ChannelStop(_stream); } catch { }
            try { BassNative197.BASS_StreamFree(_stream); } catch { }
        }
        _stream = 0;
        _endSync = 0;
        _stallSync = 0;
        SourcePath = "";
    }

    void OnEnd(uint handle, uint channel, uint data, IntPtr user)
        => PlaybackEnded?.Invoke(this, EventArgs.Empty);

    void OnStall(uint handle, uint channel, uint data, IntPtr user)
    {
        if (data == 0) Interlocked.Increment(ref _bufferUnderruns);
    }

    static void ThrowLastError(string prefix)
    {
        var error = BassNative197.BASS_ErrorGetCode();
        throw new InvalidOperationException($"{prefix}: {BassNative197.ErrorText(error)}.");
    }

    public void Dispose() => Close();
}

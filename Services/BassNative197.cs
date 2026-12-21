using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// Rotation One 1.4.97 - minimale native BASS interop.
/// We praten rechtstreeks met de officiële x64 BASS DLL's. Daardoor is Bass.Net.dll
/// niet nodig voor runtime en blijft de audio-backend klein en voorspelbaar.
/// </summary>
internal static class BassNative197
{
    internal const uint BASS_FILE_NAME = 0;
    internal const uint BASS_SAMPLE_FLOAT = 0x100;
    internal const uint BASS_STREAM_PRESCAN = 0x20000;
    internal const uint BASS_STREAM_DECODE = 0x200000;
    internal const uint BASS_ASYNCFILE = 0x40000000;
    internal const uint BASS_UNICODE = 0x80000000;

    internal const uint BASS_POS_BYTE = 0;
    internal const uint BASS_ATTRIB_VOL = 2;

    internal const uint BASS_SYNC_POS = 0;
    internal const uint BASS_SYNC_END = 2;
    internal const uint BASS_SYNC_STALL = 6;
    internal const uint BASS_SYNC_MIXTIME = 0x40000000;

    internal const uint BASS_ACTIVE_STOPPED = 0;
    internal const uint BASS_ACTIVE_PLAYING = 1;
    internal const uint BASS_ACTIVE_STALLED = 2;
    internal const uint BASS_ACTIVE_PAUSED = 3;

    internal const uint BASS_CONFIG_BUFFER = 0;
    internal const uint BASS_CONFIG_UPDATEPERIOD = 1;
    internal const uint BASS_CONFIG_UPDATETHREADS = 24;

    internal const uint BASS_MIXER_RESUME = 0x1000;
    internal const uint BASS_MIXER_END = 0x10000;
    internal const uint BASS_MIXER_NONSTOP = 0x20000;
    internal const uint BASS_MIXER_CHAN_DOWNMIX = 0x400000;
    internal const uint BASS_MIXER_CHAN_NORAMPIN = 0x800000;

    internal const uint BASS_MIXER_ENV_VOL = 2;

    internal const uint BASS_FX_BPM_BKGRND = 1;
    internal const uint BASS_FX_BPM_MULT2 = 2;
    internal const uint BASS_FX_FREESOURCE = 0x10000;

    [StructLayout(LayoutKind.Sequential)]
    internal struct MixerNode
    {
        internal ulong pos;
        internal float value;

        internal MixerNode(ulong position, float level)
        {
            pos = position;
            value = level;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void SyncProc(uint handle, uint channel, uint data, IntPtr user);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    internal delegate void BeatProc(uint channel, double beatPositionSeconds, IntPtr user);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_Init(int device, uint frequency, uint flags, IntPtr window, IntPtr dsguid);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_Free();

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern int BASS_ErrorGetCode();

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_GetVersion();

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_SetConfig(uint option, uint value);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_GetConfig(uint option);

    [DllImport("bass.dll", EntryPoint = "BASS_StreamCreateFile", CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    internal static extern uint BASS_StreamCreateFile(uint fileType, [MarshalAs(UnmanagedType.LPWStr)] string file, ulong offset, ulong length, uint flags);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_StreamFree(uint handle);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_ChannelPlay(uint handle, [MarshalAs(UnmanagedType.Bool)] bool restart);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_ChannelPause(uint handle);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_ChannelStop(uint handle);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_ChannelIsActive(uint handle);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern ulong BASS_ChannelGetLength(uint handle, uint mode);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern ulong BASS_ChannelGetPosition(uint handle, uint mode);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_ChannelSetPosition(uint handle, ulong position, uint mode);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern double BASS_ChannelBytes2Seconds(uint handle, ulong position);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern ulong BASS_ChannelSeconds2Bytes(uint handle, double seconds);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_ChannelSetAttribute(uint handle, uint attribute, float value);

    [DllImport("bass.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_ChannelSetSync(uint handle, uint type, ulong parameter, SyncProc callback, IntPtr user);

    [DllImport("bassmix.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_Mixer_GetVersion();

    [DllImport("bassmix.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_Mixer_StreamCreate(uint frequency, uint channels, uint flags);

    [DllImport("bassmix.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_Mixer_StreamAddChannelEx(uint mixer, uint channel, uint flags, ulong start, ulong length);

    [DllImport("bassmix.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_Mixer_ChannelSetEnvelope(uint channel, uint type, [In] MixerNode[] nodes, uint count);

    [DllImport("bassmix.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_Mixer_ChannelSetEnvelopePos(uint channel, uint type, ulong position);

    [DllImport("bass_fx.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern uint BASS_FX_GetVersion();

    [DllImport("bass_fx.dll", CallingConvention = CallingConvention.StdCall)]
    internal static extern float BASS_FX_BPM_DecodeGet(uint channel, double startSeconds, double endSeconds, uint minMaxBpm, uint flags, IntPtr progressCallback, IntPtr user);

    [DllImport("bass_fx.dll", CallingConvention = CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool BASS_FX_BPM_BeatDecodeGet(uint channel, double startSeconds, double endSeconds, uint flags, BeatProc callback, IntPtr user);

    internal static string ErrorText(int error) => error switch
    {
        0 => "OK",
        1 => "onvoldoende geheugen",
        2 => "bestand kan niet worden geopend",
        3 => "geen geldig audioapparaat",
        5 => "ongeldige audiohandle",
        6 => "audioformaat niet ondersteund",
        7 => "ongeldige audiopositie",
        8 => "BASS is niet geïnitialiseerd",
        14 => "audio-object is al geïnitialiseerd/actief",
        17 => "bestand bevat geen audio",
        18 => "geen vrij audiokanaal",
        20 => "ongeldige BASS-parameter",
        23 => "ongeldig audioapparaat",
        25 => "ongeldige samplefrequentie",
        27 => "bron is geen bestandstream",
        31 => "audiobestand bevat geen sampledata",
        37 => "gevraagde BASS-functie niet beschikbaar",
        38 => "verkeerd decode/playback-kanaaltype",
        41 => "bestandsformaat niet ondersteund",
        43 => "BASS add-on heeft een andere versie nodig",
        44 => "audio-codec niet beschikbaar",
        45 => "einde van audiobestand",
        46 => "audioapparaat is bezet",
        _ => $"BASS-fout {error}"
    };
}

internal static class BassAudioRuntime197
{
    static readonly object Gate = new();
    static bool _initialized;
    static string _lastError = "";

    internal static string LastError => _lastError;
    internal static bool IsInitialized => _initialized;
    internal static uint ConfiguredBufferMs => _initialized ? BassNative197.BASS_GetConfig(BassNative197.BASS_CONFIG_BUFFER) : 350;
    internal static uint ConfiguredUpdatePeriodMs => _initialized ? BassNative197.BASS_GetConfig(BassNative197.BASS_CONFIG_UPDATEPERIOD) : 20;
    internal static uint ConfiguredUpdateThreads => _initialized ? BassNative197.BASS_GetConfig(BassNative197.BASS_CONFIG_UPDATETHREADS) : 2;

    internal static void EnsureInitialized()
    {
        lock (Gate)
        {
            if (_initialized) return;
            if (!Environment.Is64BitProcess)
                throw new InvalidOperationException("Rotation One gebruikt de x64 BASS-engine en moet als 64-bit proces draaien.");

            var required = new[] { "bass.dll", "bassmix.dll", "bass_fx.dll" };
            var missing = new List<string>();
            foreach (var name in required)
            {
                if (!File.Exists(Path.Combine(AppContext.BaseDirectory, name))) missing.Add(name);
            }
            if (missing.Count > 0)
                throw new FileNotFoundException("BASS runtime ontbreekt naast RotationOne.exe: " + string.Join(", ", missing));

            try
            {
                // 1.5.00 STABLE FAST: 1.4.99 gebruikte 100/10 ms. Dat was zeer direct,
                // maar op sommige Windows-drivers of bij tijdelijke I/O-belasting te krap.
                // 350/20 ms blijft responsief maar geeft de decoder aanzienlijk meer reserve.
                BassNative197.BASS_SetConfig(BassNative197.BASS_CONFIG_BUFFER, 350);
                BassNative197.BASS_SetConfig(BassNative197.BASS_CONFIG_UPDATEPERIOD, 20);
                // Twee update-threads voorkomen dat een trage stream alle andere playbackbuffers ophoudt.
                BassNative197.BASS_SetConfig(BassNative197.BASS_CONFIG_UPDATETHREADS, 2);
                // 1.5.02: hook-workers gebruiken device 0 (no-sound), zodat honderden
                // analyses nooit het echte Windows-audioapparaat openen of met de hoofdapp concurreren.
                var noSoundWorker = string.Equals(Environment.GetEnvironmentVariable("ROTATIONONE_BASS_NOSOUND"), "1", StringComparison.Ordinal);
                var bassDevice = noSoundWorker ? 0 : -1;
                if (!BassNative197.BASS_Init(bassDevice, 44100, 0, IntPtr.Zero, IntPtr.Zero))
                {
                    var error = BassNative197.BASS_ErrorGetCode();
                    if (error != 14)
                    {
                        _lastError = BassNative197.ErrorText(error);
                        throw new InvalidOperationException("BASS audio-engine kon niet starten: " + _lastError);
                    }
                }
                _initialized = true;
                _lastError = "";
            }
            catch (DllNotFoundException ex)
            {
                _lastError = ex.Message;
                throw new InvalidOperationException("BASS runtime-DLL kon niet worden geladen. Controleer of de x64 DLL's naast RotationOne.exe staan.", ex);
            }
            catch (BadImageFormatException ex)
            {
                _lastError = ex.Message;
                throw new InvalidOperationException("Verkeerde BASS-architectuur geladen. Rotation One vereist x64 BASS-DLL's.", ex);
            }
        }
    }

    internal static string FormatVersion(uint raw)
    {
        var major = (raw >> 24) & 0xff;
        var minor = (raw >> 16) & 0xff;
        var revision = (raw >> 8) & 0xff;
        var build = raw & 0xff;
        return $"{major}.{minor}.{revision}.{build}";
    }

    internal static string VersionText()
    {
        try
        {
            EnsureInitialized();
            return FormatVersion(BassNative197.BASS_GetVersion());
        }
        catch { return "niet beschikbaar"; }
    }

    internal static string MixerVersionText()
    {
        try
        {
            EnsureInitialized();
            return FormatVersion(BassNative197.BASS_Mixer_GetVersion());
        }
        catch (Exception ex) { return "niet beschikbaar (" + ex.Message + ")"; }
    }

    internal static string FxVersionText()
    {
        try
        {
            EnsureInitialized();
            return FormatVersion(BassNative197.BASS_FX_GetVersion());
        }
        catch (Exception ex) { return "niet beschikbaar (" + ex.Message + ")"; }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;

namespace VersuzMusicPlanner;

/// <summary>
/// 1.5.44 – Mix Editor kan nu ook playlistitems zonder SongId (vooral Voice tracks)
/// rechtstreeks uit FileName afspelen en een waveform tonen. Remote SERVER:-paden
/// worden eerst via de bestaande beveiligde audition-cache naar de client gehaald.
/// </summary>
public partial class MainWindow
{
    readonly Dictionary<PlaylistItem, string> _mixDirectAudioPath1544 = new();
    readonly Dictionary<PlaylistItem, WaveformData> _mixDirectWaveform1544 = new();

    async Task<string> ResolveMixItemAudioPath1544Async(PlaylistItem item)
    {
        if (_mixDirectAudioPath1544.TryGetValue(item, out var cached) && File.Exists(cached)) return cached;

        string path = "";
        var song = SongFor(item);
        if (song is not null)
        {
            try { path = await ResolveAuditionAudioPathAsync1505(song); }
            catch { path = ResolveSongAudioPath(song); }
        }
        else
        {
            var raw = item.FileName?.Trim() ?? "";
            if (raw.StartsWith("SERVER:", StringComparison.OrdinalIgnoreCase))
            {
                var serverPath = raw["SERVER:".Length..].Trim();
                if (!string.IsNullOrWhiteSpace(serverPath))
                {
                    // Server Client draait vaak op dezelfde Windows-pc als de centrale audio.
                    // Gebruik het fysieke serverpad dan rechtstreeks; een externe client haalt
                    // exact hetzelfde bestand via de bestaande beveiligde audition-cache op.
                    if (File.Exists(serverPath)) path = serverPath;
                    else if (RemoteClientService1505.IsRemoteSession)
                    {
                        try { path = await RemoteClientService1505.GetAuditionAudioPathAsync(serverPath); }
                        catch { path = ""; }
                    }
                }
            }
            else if (File.Exists(raw)) path = raw;
        }

        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) _mixDirectAudioPath1544[item] = path;
        return path;
    }

    string ResolveMixItemAudioPath1544(PlaylistItem item, Song? song)
    {
        if (_mixDirectAudioPath1544.TryGetValue(item, out var cached) && File.Exists(cached)) return cached;
        if (song is not null)
        {
            var local = ResolveSongAudioPath(song);
            if (File.Exists(local)) return local;
        }
        var raw = item.FileName?.Trim() ?? "";
        if (raw.StartsWith("SERVER:", StringComparison.OrdinalIgnoreCase))
        {
            var serverPath = raw["SERVER:".Length..].Trim();
            if (File.Exists(serverPath)) return serverPath;
            return ""; // remote cache wordt asynchroon voorbereid door EnsureMixWaveformAsync.
        }
        if (File.Exists(raw)) return raw;
        return "";
    }

    bool TryGetMixWaveform1544(PlaylistItem item, out WaveformData waveform)
    {
        if (item.SongId is long id && _waveformCache.TryGetValue(id, out waveform!)) return true;
        return _mixDirectWaveform1544.TryGetValue(item, out waveform!);
    }
}

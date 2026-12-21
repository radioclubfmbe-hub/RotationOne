using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// 1.5.47: cross-process hookcache voor parallelle stationplanning.
/// Meerdere plannerprocessen delen dezelfde export\hooks-map. Een kleine atomische
/// sidecar bewaart welke audio/cuepunten exact in de gerenderde MP3 zitten en een
/// exclusieve file-lock voorkomt dat twee stations tegelijk hetzelfde hookbestand
/// analyseren/renderen.
/// </summary>
internal sealed class HookSharedCacheMetadata1547
{
    public int SchemaVersion { get; set; } = 3;
    public long SongId { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string AudioPath { get; set; } = "";
    public string AudioIdentity { get; set; } = "";
    public double MaxSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double HookIn { get; set; }
    public double HookOut { get; set; }
    public double HookFade { get; set; }
    public double SourceHookIn { get; set; }
    public double SourceHookOut { get; set; }
    public double? SourceHookFade { get; set; }
    public double? CacheFadeMarker { get; set; }
    public string CacheKey { get; set; } = "";
    public string OutputFile { get; set; } = "";
    public long OutputLength { get; set; }
    public DateTime OutputLastWriteUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string AnalysisMethod { get; set; } = "";
    public double AnalysisScore { get; set; }
    public DateTime? AnalyzedUtc { get; set; }
}

internal static class HookSharedCache1547
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    internal static string BuildCacheKey(
        Song song,
        string audioPath,
        string audioIdentity,
        double hookIn,
        double hookOut,
        double? hookFade,
        double maxSeconds,
        double fadeOutSeconds)
    {
        maxSeconds = Math.Clamp(maxSeconds, 1, 10);
        var signature = string.Join("|",
            "hook-cache-v4-audio-payload",
            fadeOutSeconds.ToString("0.000000", CultureInfo.InvariantCulture),
            song.Id.ToString(CultureInfo.InvariantCulture),
            audioPath,
            audioIdentity,
            hookIn.ToString("0.000000", CultureInfo.InvariantCulture),
            hookOut.ToString("0.000000", CultureInfo.InvariantCulture),
            (hookFade ?? -1).ToString("0.000000", CultureInfo.InvariantCulture),
            maxSeconds.ToString("0.000000", CultureInfo.InvariantCulture));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signature)));
    }

    internal static string ExpectedOutputFile(Song song, string outputFolder, double maxSeconds)
        => HookAudioService.GetHookExportPath(song, outputFolder, maxSeconds);

    internal static string MetadataPath(string outputFile) => outputFile + ".hookcache.json";

    internal static bool IsHookVariantForSong(string? outputFile, Song song)
    {
        if (string.IsNullOrWhiteSpace(outputFile)) return false;
        try
        {
            var suffix = $"__{Math.Abs(song.Id).ToString(CultureInfo.InvariantCulture)}_HOOK";
            return Path.GetFileNameWithoutExtension(outputFile).Contains(suffix, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    internal static async Task<IDisposable> AcquireAsync(
        Song song,
        string audioPath,
        string audioIdentity,
        string outputFolder,
        double maxSeconds,
        double fadeOutSeconds,
        CancellationToken cancellationToken)
    {
        var lockFolder = Path.Combine(outputFolder, ".rotationone-hooklocks");
        Directory.CreateDirectory(lockFolder);
        var identity = string.Join("|",
            "rotationone-hook-lock-v1",
            song.Id.ToString(CultureInfo.InvariantCulture),
            Path.GetFullPath(audioPath),
            audioIdentity,
            Math.Clamp(maxSeconds, 1, 10).ToString("0.000", CultureInfo.InvariantCulture),
            Math.Clamp(fadeOutSeconds, 0.05, 2.0).ToString("0.000", CultureInfo.InvariantCulture));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        var lockPath = Path.Combine(lockFolder, hash + ".lock");
        var started = Stopwatch.StartNew();

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var stream = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.None);
                try
                {
                    stream.SetLength(0);
                    using var writer = new StreamWriter(stream, Encoding.UTF8, 1024, leaveOpen: true);
                    writer.Write($"pid={Environment.ProcessId};utc={DateTime.UtcNow:O}");
                    writer.Flush();
                    stream.Flush(true);
                    stream.Position = 0;
                }
                catch { }
                return new FileLockLease1547(stream);
            }
            catch (IOException)
            {
                if (started.Elapsed > TimeSpan.FromMinutes(4))
                    throw new TimeoutException($"Hookcache-lock bleef langer dan 4 minuten bezet voor {song.Artist} - {song.Title}.");
                await Task.Delay(120, cancellationToken);
            }
            catch (UnauthorizedAccessException)
            {
                if (started.Elapsed > TimeSpan.FromSeconds(20)) throw;
                await Task.Delay(200, cancellationToken);
            }
        }
    }

    internal static bool TryReadValid(
        Song song,
        string audioPath,
        string audioIdentity,
        string outputFolder,
        double maxSeconds,
        double fadeOutSeconds,
        out HookSharedCacheMetadata1547 metadata)
    {
        metadata = new HookSharedCacheMetadata1547();
        try
        {
            var output = ExpectedOutputFile(song, outputFolder, maxSeconds);
            var sidecar = MetadataPath(output);
            if (!File.Exists(output) || !File.Exists(sidecar)) return false;

            var parsed = JsonSerializer.Deserialize<HookSharedCacheMetadata1547>(File.ReadAllText(sidecar), Json);
            if (parsed is null || parsed.SchemaVersion != 3 || parsed.SongId != song.Id) return false;
            if (!string.Equals(parsed.AudioIdentity, audioIdentity, StringComparison.Ordinal)) return false;
            if (!string.Equals(Path.GetFullPath(parsed.AudioPath ?? ""), Path.GetFullPath(audioPath), StringComparison.OrdinalIgnoreCase)) return false;
            if (Math.Abs(parsed.MaxSeconds - Math.Clamp(maxSeconds, 1, 10)) > 0.0005) return false;
            if (Math.Abs(parsed.FadeOutSeconds - Math.Clamp(fadeOutSeconds, 0.05, 2.0)) > 0.0005) return false;
            if (parsed.HookOut <= parsed.HookIn || parsed.HookFade < parsed.HookIn || parsed.HookFade > parsed.HookOut) return false;
            if (parsed.SourceHookOut <= parsed.SourceHookIn) return false;

            // Als het huidige project al Hook In/Out bevat, zijn DIE markers leidend.
            // Zo kan een oude sidecar na een handmatige markerwijziging nooit opnieuw
            // verouderde cuepunten in een parallelle worker injecteren.
            var currentRange = HookAudioService.ReadHookRange(song, maxSeconds);
            if (currentRange is not null)
            {
                var expectedFade = currentRange.Value.In
                    + HookAudioService.ResolveFadeStartSeconds(song, currentRange.Value.In, currentRange.Value.Out);
                if (Math.Abs(parsed.HookIn - currentRange.Value.In) > 0.0005) return false;
                if (Math.Abs(parsed.HookOut - currentRange.Value.Out) > 0.0005) return false;
                if (Math.Abs(parsed.HookFade - expectedFade) > 0.0005) return false;
            }

            var info = new FileInfo(output);
            if (info.Length <= 0 || parsed.OutputLength <= 0 || info.Length != parsed.OutputLength) return false;
            // LastWriteTime kan op verschillende filesystems afronden; één seconde marge voorkomt false misses.
            if (parsed.OutputLastWriteUtc != default && Math.Abs((info.LastWriteTimeUtc - parsed.OutputLastWriteUtc).TotalSeconds) > 1.1) return false;

            var expectedKey = BuildCacheKey(song, audioPath, audioIdentity, parsed.HookIn, parsed.HookOut, parsed.CacheFadeMarker, maxSeconds, fadeOutSeconds);
            if (string.IsNullOrWhiteSpace(parsed.CacheKey) || !string.Equals(parsed.CacheKey, expectedKey, StringComparison.Ordinal)) return false;
            if (currentRange is not null)
            {
                var currentRawFade = song.CueMarkers.FirstOrDefault(x => Canonical(x.Name) == "hookfade")?.Seconds;
                var currentKey = BuildCacheKey(song, audioPath, audioIdentity,
                    currentRange.Value.In, currentRange.Value.Out, currentRawFade, maxSeconds, fadeOutSeconds);
                if (!string.Equals(parsed.CacheKey, currentKey, StringComparison.Ordinal)) return false;
            }

            parsed.OutputFile = output;
            metadata = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static void WriteAtomic(
        Song song,
        string audioPath,
        string audioIdentity,
        string outputFile,
        double maxSeconds,
        double fadeOutSeconds,
        double hookIn,
        double hookOut,
        double hookFade,
        double sourceHookIn,
        double sourceHookOut,
        double? sourceHookFade,
        double? cacheFadeMarker,
        string cacheKey,
        string analysisMethod,
        double analysisScore,
        DateTime? analyzedUtc)
    {
        var info = new FileInfo(outputFile);
        if (!info.Exists || info.Length <= 0) throw new IOException("Hook-MP3 bestaat niet of is leeg; shared cache wordt niet geschreven.");

        var metadata = new HookSharedCacheMetadata1547
        {
            SchemaVersion = 3,
            SongId = song.Id,
            Artist = song.Artist ?? "",
            Title = song.Title ?? "",
            AudioPath = Path.GetFullPath(audioPath),
            AudioIdentity = audioIdentity,
            MaxSeconds = Math.Clamp(maxSeconds, 1, 10),
            FadeOutSeconds = Math.Clamp(fadeOutSeconds, 0.05, 2.0),
            HookIn = hookIn,
            HookOut = hookOut,
            HookFade = hookFade,
            SourceHookIn = sourceHookIn,
            SourceHookOut = sourceHookOut,
            SourceHookFade = sourceHookFade,
            CacheFadeMarker = cacheFadeMarker,
            CacheKey = cacheKey,
            OutputFile = outputFile,
            OutputLength = info.Length,
            OutputLastWriteUtc = info.LastWriteTimeUtc,
            CreatedUtc = DateTime.UtcNow,
            AnalysisMethod = analysisMethod ?? "",
            AnalysisScore = analysisScore,
            AnalyzedUtc = analyzedUtc
        };

        var sidecar = MetadataPath(outputFile);
        Directory.CreateDirectory(Path.GetDirectoryName(sidecar) ?? ".");
        var temp = sidecar + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(metadata, Json));
            File.Move(temp, sidecar, true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    internal static void TryDeleteMetadata(string? outputFile)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(outputFile))
            {
                var sidecar = MetadataPath(outputFile);
                if (File.Exists(sidecar)) File.Delete(sidecar);
            }
        }
        catch { }
    }

    internal static void TryDeleteAllVariants(string outputFolder, Song song)
    {
        try
        {
            if (!Directory.Exists(outputFolder)) return;
            foreach (var file in Directory.EnumerateFiles(outputFolder, "*.mp3", SearchOption.TopDirectoryOnly))
            {
                if (!IsHookVariantForSong(file, song)) continue;
                try { File.Delete(file); } catch { }
                try { if (File.Exists(file + ".mmd")) File.Delete(file + ".mmd"); } catch { }
                TryDeleteMetadata(file);
            }
        }
        catch { }
    }

    static string Canonical(string? value)
        => new string((value ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    sealed class FileLockLease1547 : IDisposable
    {
        FileStream? _stream;
        public FileLockLease1547(FileStream stream) => _stream = stream;
        public void Dispose()
        {
            var stream = Interlocked.Exchange(ref _stream, null);
            if (stream is null) return;
            try { stream.Dispose(); } catch { }
        }
    }
}

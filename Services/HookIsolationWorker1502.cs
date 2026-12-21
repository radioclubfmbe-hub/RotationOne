using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

internal sealed class HookIsolationRequest1502
{
    public long SongId { get; set; }
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string AudioPath { get; set; } = "";
    public string OutputFolder { get; set; } = "";
    public double MaxSeconds { get; set; } = 10;
    public bool AutoAnalyze { get; set; }
    public double FadeOutSeconds { get; set; } = HookAudioService.DefaultFadeOutSeconds;
    public List<HookIsolationMarker1502> ExistingMarkers { get; set; } = new();
}

internal sealed class HookIsolationMarker1502
{
    public string Name { get; set; } = "";
    public double Seconds { get; set; }
    public string Source { get; set; } = "";
}

internal sealed class HookIsolationResult1502
{
    public bool Success { get; set; }
    public string Error { get; set; } = "";
    public string OutputFile { get; set; } = "";
    public bool Analyzed { get; set; }
    public double HookIn { get; set; }
    public double HookOut { get; set; }
    public double HookFade { get; set; }
    public string AnalysisMethod { get; set; } = "";
    public double AnalysisScore { get; set; }
    public DateTime? AnalyzedUtc { get; set; }
}

internal static class HookIsolationWorker1502
{
    internal const string WorkerSwitch = "--hook-worker-1502";

    internal static bool IsWorkerInvocation(string[] args)
        => args.Length >= 3 && string.Equals(args[0], WorkerSwitch, StringComparison.OrdinalIgnoreCase);

    internal static int RunWorker(string requestPath, string resultPath)
    {
        HookIsolationResult1502 result;
        try
        {
            var requestJson = File.ReadAllText(requestPath);
            var request = JsonSerializer.Deserialize<HookIsolationRequest1502>(requestJson)
                ?? throw new InvalidDataException("Lege hook-workeropdracht.");

            if (string.IsNullOrWhiteSpace(request.AudioPath) || !File.Exists(request.AudioPath))
                throw new FileNotFoundException("Audiobestand voor hook-worker niet gevonden.", request.AudioPath);

            Directory.CreateDirectory(request.OutputFolder);

            // De worker gebruikt bewust BASS device 0 (no-sound). Zo concurreert de
            // achtergrondanalyse nooit met de echte preview/outputdevice van Rotation One.
            Environment.SetEnvironmentVariable("ROTATIONONE_BASS_NOSOUND", "1");

            HookAudioService.Configure(new ProjectSettings
            {
                HookGlobalFadeOutSeconds = Math.Clamp(request.FadeOutSeconds, 0.05, 2.0)
            });

            var song = new Song
            {
                Id = request.SongId,
                Artist = request.Artist ?? "",
                Title = request.Title ?? ""
            };
            foreach (var marker in request.ExistingMarkers ?? new())
            {
                song.CueMarkers.Add(new CueMarker
                {
                    Name = marker.Name ?? "",
                    Seconds = marker.Seconds,
                    Source = marker.Source ?? ""
                });
            }

            var service = new HookAudioService();
            string method = "";
            double score = 0;
            DateTime? analyzedUtc = null;
            var didAnalyze = request.AutoAnalyze || HookAudioService.ReadHookRange(song, request.MaxSeconds) is null;

            if (didAnalyze)
            {
                var analysis = service.Analyze(request.AudioPath, request.MaxSeconds, CancellationToken.None);
                var beatSnap = BassBeatAnalysisService197.TrySnapHook(
                    request.AudioPath,
                    analysis.HookInSeconds,
                    analysis.HookOutSeconds,
                    request.MaxSeconds);

                var hookIn = beatSnap?.HookInSeconds ?? analysis.HookInSeconds;
                var hookOut = beatSnap?.HookOutSeconds ?? analysis.HookOutSeconds;
                var duration = Math.Max(0.01, hookOut - hookIn);
                var fadeLength = Math.Clamp(duration * 0.18, 0.12, HookAudioService.CurrentFadeOutSeconds);
                var hookFade = Math.Max(hookIn, hookOut - fadeLength);

                ReplaceHookMarker(song, "Hook In", hookIn);
                ReplaceHookMarker(song, "Hook Out", hookOut);
                ReplaceHookMarker(song, "Hook Fade", hookFade);

                method = beatSnap is null ? analysis.Method : $"{analysis.Method} + {beatSnap.Detail}";
                score = analysis.Score;
                analyzedUtc = DateTime.UtcNow;
            }

            var range = HookAudioService.ReadHookRange(song, request.MaxSeconds)
                ?? throw new InvalidOperationException("Hook In/Hook Out ontbreken in hook-worker.");
            var fade = song.CueMarkers.FirstOrDefault(x => Canonical(x.Name) == "hookfade")?.Seconds
                ?? Math.Max(range.In, range.Out - HookAudioService.CurrentFadeOutSeconds);

            var output = service.ExportMp3(song, request.AudioPath, request.OutputFolder, request.MaxSeconds);
            result = new HookIsolationResult1502
            {
                Success = true,
                OutputFile = output,
                Analyzed = didAnalyze,
                HookIn = range.In,
                HookOut = range.Out,
                HookFade = fade,
                AnalysisMethod = method,
                AnalysisScore = score,
                AnalyzedUtc = analyzedUtc
            };
        }
        catch (Exception ex)
        {
            result = new HookIsolationResult1502
            {
                Success = false,
                Error = ex.ToString()
            };
        }
        finally
        {
            try { BassNative197.BASS_Free(); } catch { }
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(resultPath) ?? AppContext.BaseDirectory);
            var temp = resultPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(result));
            File.Move(temp, resultPath, true);
        }
        catch
        {
            return 12;
        }
        return result.Success ? 0 : 10;
    }

    internal static async Task<HookIsolationResult1502> RunIsolatedAsync(
        Song song,
        string audioPath,
        string outputFolder,
        double maxSeconds,
        bool autoAnalyze,
        double fadeOutSeconds,
        CancellationToken cancellationToken)
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VersuzMusicPlanner",
            "HookWorker");
        Directory.CreateDirectory(root);

        var token = Guid.NewGuid().ToString("N");
        var requestPath = Path.Combine(root, $"request-{token}.json");
        var resultPath = Path.Combine(root, $"result-{token}.json");
        var request = new HookIsolationRequest1502
        {
            SongId = song.Id,
            Artist = song.Artist,
            Title = song.Title,
            AudioPath = audioPath,
            OutputFolder = outputFolder,
            MaxSeconds = Math.Clamp(maxSeconds, 1, 10),
            AutoAnalyze = autoAnalyze,
            FadeOutSeconds = fadeOutSeconds,
            ExistingMarkers = song.CueMarkers
                .Where(x => Canonical(x.Name) is "hookin" or "hookout" or "hookfade")
                .Select(x => new HookIsolationMarker1502 { Name = x.Name, Seconds = x.Seconds, Source = x.Source })
                .ToList()
        };
        await File.WriteAllTextAsync(requestPath, JsonSerializer.Serialize(request), cancellationToken);

        Process? process = null;
        try
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
                executable = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
                throw new FileNotFoundException("RotationOne.exe kon niet worden gevonden voor de geïsoleerde hook-worker.");

            var psi = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            psi.ArgumentList.Add(WorkerSwitch);
            psi.ArgumentList.Add(requestPath);
            psi.ArgumentList.Add(resultPath);
            psi.Environment["ROTATIONONE_BASS_NOSOUND"] = "1";

            process = Process.Start(psi) ?? throw new InvalidOperationException("Hook-worker kon niet worden gestart.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("Hook-worker reageerde langer dan 3 minuten niet en is veilig beëindigd.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(resultPath))
                throw new InvalidOperationException($"Hook-worker stopte onverwacht (exitcode {process.ExitCode}) zonder resultaat. De hoofdapp blijft actief.");

            var json = await File.ReadAllTextAsync(resultPath, cancellationToken);
            var result = JsonSerializer.Deserialize<HookIsolationResult1502>(json)
                ?? throw new InvalidDataException("Hook-worker gaf een ongeldig resultaat terug.");
            if (!result.Success)
                throw new InvalidOperationException(CompactWorkerError(result.Error));
            return result;
        }
        finally
        {
            try { process?.Dispose(); } catch { }
            try { if (File.Exists(requestPath)) File.Delete(requestPath); } catch { }
            try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
        }
    }

    static void ReplaceHookMarker(Song song, string name, double seconds)
    {
        var canonical = Canonical(name);
        var marker = song.CueMarkers.FirstOrDefault(x => Canonical(x.Name) == canonical);
        if (marker is null)
        {
            marker = new CueMarker { Name = name };
            song.CueMarkers.Add(marker);
        }
        marker.Seconds = seconds;
        marker.Source = "Rotation One Auto Hook";
    }

    static string CompactWorkerError(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "Onbekende hook-workerfout.";
        var line = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return line.Length <= 700 ? line : line[..700] + "…";
    }

    static string Canonical(string? value)
        => new string((value ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

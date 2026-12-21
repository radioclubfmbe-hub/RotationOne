using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace VersuzMusicPlanner.Services;

public sealed record UpdateManifest(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("downloadUrl")] string DownloadUrl,
    [property: JsonPropertyName("sha256")] string? Sha256 = null,
    [property: JsonPropertyName("releaseNotes")] string? ReleaseNotes = null);

public sealed record SelfUpdateConfig(
    string FeedUrl,
    bool AutoCheckEnabled = true,
    bool AutoInstallOnStartup = false);

public sealed record SelfUpdateCheckResult(
    string CurrentVersion,
    string LatestVersion,
    bool UpdateAvailable,
    UpdateManifest Manifest);

public sealed class SelfUpdateService
{
    public const string DefaultFeedUrl = "https://github.com/radioclubfmbe-hub/RotationOne/releases/latest/download/latest.json";
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromMinutes(5) };
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _configPath;

    public SelfUpdateService(string? configPath = null)
    {
        if (!string.IsNullOrWhiteSpace(configPath))
        {
            var dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            _configPath = configPath;
        }
        else
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RotationOne");
            Directory.CreateDirectory(folder);
            _configPath = Path.Combine(folder, "updatefeed.json");
        }
    }

    public static string GetCurrentAppVersion()
    {
        var ver = Assembly.GetEntryAssembly()?.GetName().Version
                  ?? Assembly.GetExecutingAssembly().GetName().Version;
        if (ver is null) return "0.0.0";
        return $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
    }

    public SelfUpdateConfig LoadConfig()
    {
        if (!File.Exists(_configPath))
            return new SelfUpdateConfig(DefaultFeedUrl, AutoCheckEnabled: true, AutoInstallOnStartup: false);

        var json = File.ReadAllText(_configPath);
        var doc = JsonSerializer.Deserialize<SelfUpdateConfig>(json, JsonOptions);
        if (doc is null)
            return new SelfUpdateConfig(DefaultFeedUrl, AutoCheckEnabled: true, AutoInstallOnStartup: false);

        var url = string.IsNullOrWhiteSpace(doc.FeedUrl) ? DefaultFeedUrl : doc.FeedUrl.Trim();
        return doc with { FeedUrl = url };
    }

    public void SaveConfig(SelfUpdateConfig config)
    {
        var normalized = config with { FeedUrl = (config.FeedUrl ?? string.Empty).Trim() };
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        var tmp = _configPath + $".tmp.{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Move(tmp, _configPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp))
            {
                try { File.Delete(tmp); } catch (IOException) { }
            }
        }
    }

    public string? LoadFeedSource()
    {
        var cfg = LoadConfig();
        return string.IsNullOrWhiteSpace(cfg.FeedUrl) ? null : cfg.FeedUrl;
    }

    public void SaveFeedSource(string feedSource)
    {
        var current = LoadConfig();
        SaveConfig(current with { FeedUrl = feedSource.Trim() });
    }

    public async Task<SelfUpdateCheckResult?> TryBackgroundCheckAsync(CancellationToken cancellationToken = default)
    {
        var cfg = LoadConfig();
        if (!cfg.AutoCheckEnabled || string.IsNullOrWhiteSpace(cfg.FeedUrl))
            return null;

        try
        {
            var result = await CheckForUpdateAsync(cfg.FeedUrl, cancellationToken: cancellationToken).ConfigureAwait(false);
            return result.UpdateAvailable ? result : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or JsonException or FormatException)
        {
            // Achtergrondcheck mag opstarten nooit blokkeren als de pc offline is of de feed tijdelijk onbereikbaar is.
            return null;
        }
    }

    public async Task<SelfUpdateCheckResult> CheckForUpdateAsync(
        string manifestSource,
        string? currentVersion = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(manifestSource))
            throw new ArgumentException("Geef een geldige URL of bestandslocatie naar latest.json op.", nameof(manifestSource));

        string json;
        if (IsHttpUrl(manifestSource))
        {
            json = await SharedHttp.GetStringAsync(manifestSource, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            if (!File.Exists(manifestSource))
                throw new FileNotFoundException($"Update-manifest niet gevonden: '{manifestSource}'.", manifestSource);
            json = await File.ReadAllTextAsync(manifestSource, cancellationToken).ConfigureAwait(false);
        }

        var manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOptions)
                       ?? throw new InvalidDataException("Update-manifest (latest.json) is leeg of ongeldig.");

        if (string.IsNullOrWhiteSpace(manifest.Version) || string.IsNullOrWhiteSpace(manifest.DownloadUrl))
            throw new InvalidDataException("Update-manifest mist verplichte velden 'version' of 'downloadUrl'.");

        var current = string.IsNullOrWhiteSpace(currentVersion) ? GetCurrentAppVersion() : currentVersion;
        var available = IsNewerVersion(manifest.Version, current);

        return new SelfUpdateCheckResult(current, manifest.Version.Trim(), available, manifest);
    }

    public static bool IsNewerVersion(string candidateVersion, string currentVersion)
    {
        var candidate = ParseNormalizedVersion(candidateVersion);
        var current = ParseNormalizedVersion(currentVersion);
        return candidate > current;
    }

    public static string ResolveDownloadSource(string downloadUrl, string manifestSource)
    {
        if (IsHttpUrl(downloadUrl) || Path.IsPathRooted(downloadUrl))
            return downloadUrl;

        if (IsHttpUrl(manifestSource))
        {
            var baseUri = new Uri(manifestSource);
            return new Uri(baseUri, downloadUrl).ToString();
        }

        var baseDir = Path.GetDirectoryName(manifestSource) ?? Environment.CurrentDirectory;
        return Path.GetFullPath(Path.Combine(baseDir, downloadUrl));
    }

    public async Task<string> DownloadAndVerifyZipAsync(
        UpdateManifest manifest,
        string manifestSource,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var updatesDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RotationOne",
            "Updates",
            SanitizePathSegment(manifest.Version));
        Directory.CreateDirectory(updatesDir);

        var zipPath = Path.Combine(updatesDir, $"RotationOne_{SanitizePathSegment(manifest.Version)}.zip");
        var source = ResolveDownloadSource(manifest.DownloadUrl, manifestSource);

        if (IsHttpUrl(source))
        {
            using var response = await SharedHttp.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var totalBytes = response.Content.Headers.ContentLength;

            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

            var buffer = new byte[81920];
            long totalRead = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                totalRead += read;
                if (totalBytes is > 0)
                    progress?.Report(Math.Clamp((double)totalRead / totalBytes.Value * 100.0, 0, 100));
            }
        }
        else
        {
            if (!File.Exists(source))
                throw new FileNotFoundException($"Update-pakket niet gevonden: '{source}'.", source);
            File.Copy(source, zipPath, overwrite: true);
            progress?.Report(100);
        }

        if (!string.IsNullOrWhiteSpace(manifest.Sha256))
        {
            var actual = await ComputeSha256Async(zipPath, cancellationToken).ConfigureAwait(false);
            if (!actual.Equals(manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(zipPath); } catch (IOException) { }
                throw new InvalidOperationException("SHA256-controle van het updatepakket is mislukt. Update afgebroken.");
            }
        }

        return zipPath;
    }

    public static void StageAndLaunchUpdater(string zipPath, string? targetDirectory = null, string? exePath = null)
    {
        if (!File.Exists(zipPath))
            throw new FileNotFoundException("Gedownload updatepakket ontbreekt.", zipPath);

        var appDir = string.IsNullOrWhiteSpace(targetDirectory)
            ? AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            : targetDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var executable = string.IsNullOrWhiteSpace(exePath)
            ? Environment.ProcessPath ?? Path.Combine(appDir, "RotationOne.exe")
            : exePath;

        var stagingDir = Path.Combine(Path.GetDirectoryName(zipPath)!, "staging");
        if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, recursive: true);
        Directory.CreateDirectory(stagingDir);

        ZipFile.ExtractToDirectory(zipPath, stagingDir, overwriteFiles: true);

        // Als de zip één bovenliggende map bevat (bijv. RotationOne/), pak die inhoud als root.
        var topDirs = Directory.GetDirectories(stagingDir);
        var topFiles = Directory.GetFiles(stagingDir);
        var payloadRoot = (topDirs.Length == 1 && topFiles.Length == 0) ? topDirs[0] : stagingDir;

        var pid = Environment.ProcessId;
        var scriptPath = Path.Combine(Path.GetTempPath(), $"RotationOne_ApplyUpdate_{pid}.ps1");
        var script = $$"""
            param([int]$TargetPid, [string]$SourceDir, [string]$TargetDir, [string]$ExePath)
            $ErrorActionPreference = 'Stop'
            for ($i = 0; $i -lt 60; $i++) {
                if (-not (Get-Process -Id $TargetPid -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 250
            }
            Copy-Item -Path (Join-Path $SourceDir '*') -Destination $TargetDir -Recurse -Force
            Start-Process -FilePath $ExePath -WorkingDirectory $TargetDir
            Remove-Item -Path $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
            """;
        File.WriteAllText(scriptPath, script, Encoding.UTF8);

        var needsElevation = !IsDirectoryWritable(appDir);
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\" -TargetPid {pid} -SourceDir \"{payloadRoot}\" -TargetDir \"{appDir}\" -ExePath \"{executable}\"",
            UseShellExecute = needsElevation,
            CreateNoWindow = true,
            Verb = needsElevation ? "runas" : ""
        };
        Process.Start(psi);
    }

    public static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static Version ParseNormalizedVersion(string raw)
    {
        var clean = raw.Trim().TrimStart('v', 'V');
        var dashIdx = clean.IndexOf('-');
        if (dashIdx >= 0) clean = clean[..dashIdx];
        if (!Version.TryParse(clean, out var parsed))
            throw new FormatException($"Ongeldig versienummer in update-manifest: '{raw}'.");
        return new Version(
            Math.Max(0, parsed.Major),
            Math.Max(0, parsed.Minor),
            Math.Max(0, parsed.Build),
            Math.Max(0, parsed.Revision));
    }

    private static string SanitizePathSegment(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(value.Trim().Select(c => invalid.Contains(c) ? '_' : c));
    }

    private static bool IsDirectoryWritable(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, $".write_probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }
}

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;

/// <summary>
/// 1.5.36 – centrale update authority voor alle Rotation One clients.
/// De server bewaart exact één actieve clientrelease, registreert clientversies en
/// kan UpdateAvailable/ServerMaintenance realtime naar alle verbonden clients sturen.
/// </summary>
sealed class UpdateHub1536 : Hub
{
}

sealed class UpdateDistribution1536
{
    readonly ServerConfig _config;
    readonly object _manifestSync = new();
    readonly ConcurrentDictionary<string, UpdateClientState1536> _clients = new(StringComparer.OrdinalIgnoreCase);

    public UpdateDistribution1536(ServerConfig config)
    {
        _config = config;
        Directory.CreateDirectory(_config.UpdateRoot);
    }

    public string ManifestPath => Path.Combine(_config.UpdateRoot, "current-release.json");

    public UpdateRelease1536? CurrentRelease()
    {
        if (!_config.ClientUpdatesEnabled || !File.Exists(ManifestPath)) return null;
        lock (_manifestSync)
        {
            try
            {
                var release = JsonSerializer.Deserialize<UpdateRelease1536>(File.ReadAllText(ManifestPath), JsonOptions());
                if (release is null || !release.Enabled || string.IsNullOrWhiteSpace(release.Version)) return null;
                return release;
            }
            catch { return null; }
        }
    }

    public ClientUpdateStatus1536 Status(string? currentVersion, string? machine, string? clientKind)
    {
        var release = CurrentRelease();
        var installed = NormalizeVersion(currentVersion);
        var latest = NormalizeVersion(release?.Version);
        var minimum = NormalizeVersion(release?.MinimumClientVersion);
        var available = release is not null && Compare(installed, latest) < 0;
        var mandatory = available && (release!.Mandatory || (!string.IsNullOrWhiteSpace(minimum) && Compare(installed, minimum) < 0));
        var packageExists = release is not null && File.Exists(PackagePath(release));

        return new ClientUpdateStatus1536
        {
            Enabled = _config.ClientUpdatesEnabled,
            CurrentVersion = installed,
            LatestVersion = latest,
            MinimumClientVersion = minimum,
            UpdateAvailable = available,
            Mandatory = mandatory,
            PackageReady = packageExists,
            PackageFileName = release?.PackageFileName ?? "",
            Sha256 = release?.Sha256 ?? "",
            SizeBytes = release?.SizeBytes ?? 0,
            ReleaseNotes = release?.ReleaseNotes ?? "",
            PublishedUtc = release?.PublishedUtc,
            ClientKind = string.IsNullOrWhiteSpace(clientKind) ? "client" : clientKind.Trim(),
            Machine = string.IsNullOrWhiteSpace(machine) ? "unknown" : machine.Trim()
        };
    }

    public UpdateClientState1536 RegisterClient(string userName, ClientUpdateHeartbeat1536 heartbeat)
    {
        var machine = string.IsNullOrWhiteSpace(heartbeat.Machine) ? "unknown" : heartbeat.Machine.Trim();
        var kind = string.IsNullOrWhiteSpace(heartbeat.ClientKind) ? "client" : heartbeat.ClientKind.Trim();
        var key = $"{machine}|{kind}|{userName}";
        var status = Status(heartbeat.Version, machine, kind);
        var state = new UpdateClientState1536
        {
            Key = key,
            Machine = machine,
            UserName = userName,
            ClientKind = kind,
            Version = NormalizeVersion(heartbeat.Version),
            ProcessId = heartbeat.ProcessId,
            SessionId = string.IsNullOrWhiteSpace(heartbeat.SessionId) ? "" : heartbeat.SessionId.Trim(),
            LastSeenUtc = DateTimeOffset.UtcNow,
            UpdateAvailable = status.UpdateAvailable,
            UpdateMandatory = status.Mandatory,
            LatestVersion = status.LatestVersion
        };
        _clients[key] = state;
        PruneClients();
        return state;
    }

    public IReadOnlyList<UpdateClientState1536> Clients()
    {
        PruneClients();
        var release = CurrentRelease();
        var latest = NormalizeVersion(release?.Version);
        return _clients.Values
            .Select(x =>
            {
                var status = Status(x.Version, x.Machine, x.ClientKind);
                x.UpdateAvailable = status.UpdateAvailable;
                x.UpdateMandatory = status.Mandatory;
                x.LatestVersion = latest;
                return x;
            })
            .OrderByDescending(x => x.LastSeenUtc)
            .ThenBy(x => x.Machine, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<UpdateRelease1536> PublishAsync(
        Stream input,
        string version,
        string minimumClientVersion,
        bool mandatory,
        string releaseNotes,
        string fileName,
        CancellationToken cancellationToken)
    {
        version = NormalizeVersion(version);
        minimumClientVersion = NormalizeVersion(minimumClientVersion);
        if (!Version.TryParse(version, out _)) throw new InvalidOperationException("Ongeldig versienummer.");
        if (!string.IsNullOrWhiteSpace(minimumClientVersion) && !Version.TryParse(minimumClientVersion, out _))
            throw new InvalidOperationException("Ongeldige minimumClientVersion.");

        fileName = SafeFileName(fileName);
        if (!fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("De clientupdate moet een .exe installer zijn.");

        Directory.CreateDirectory(_config.UpdateRoot);
        var destination = Path.Combine(_config.UpdateRoot, fileName);
        var temporary = destination + ".uploading";
        if (File.Exists(temporary)) File.Delete(temporary);

        long total = 0;
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1024 * 256];
        try
        {
            await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true))
            {
                while (true)
                {
                    var read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                    if (read <= 0) break;
                    total += read;
                    if (total > _config.MaxUploadBytes)
                        throw new InvalidOperationException($"Updatepakket is groter dan MaxUploadBytes ({_config.MaxUploadBytes} bytes).");
                    hasher.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                await output.FlushAsync(cancellationToken);
            }
            if (total <= 0) throw new InvalidOperationException("Het updatepakket is leeg.");
        }
        catch
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }
            throw;
        }

        var sha256 = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
        File.Move(temporary, destination, true);

        var release = new UpdateRelease1536
        {
            Version = version,
            MinimumClientVersion = string.IsNullOrWhiteSpace(minimumClientVersion) ? version : minimumClientVersion,
            Mandatory = mandatory,
            Enabled = true,
            PackageFileName = fileName,
            Sha256 = sha256,
            SizeBytes = total,
            ReleaseNotes = TrimTo((releaseNotes ?? "").Trim(), 4000),
            PublishedUtc = DateTimeOffset.UtcNow
        };
        SaveRelease(release);
        return release;
    }

    public bool DisableCurrentRelease()
    {
        if (!File.Exists(ManifestPath)) return false;
        lock (_manifestSync)
        {
            try
            {
                var release = JsonSerializer.Deserialize<UpdateRelease1536>(File.ReadAllText(ManifestPath), JsonOptions());
                if (release is null) return false;
                release.Enabled = false;
                var temp = ManifestPath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(release, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, ManifestPath, true);
                return true;
            }
            catch { return false; }
        }
    }

    public void SaveRelease(UpdateRelease1536 release)
    {
        Directory.CreateDirectory(_config.UpdateRoot);
        lock (_manifestSync)
        {
            var temp = ManifestPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(release, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, ManifestPath, true);
        }
    }

    public string PackagePath(UpdateRelease1536 release)
    {
        var safe = SafeFileName(release.PackageFileName);
        var root = Path.GetFullPath(_config.UpdateRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(root, safe));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return "";
        return path;
    }

    public object Overview()
    {
        var release = CurrentRelease();
        var clients = Clients();
        return new
        {
            enabled = _config.ClientUpdatesEnabled,
            updateRoot = _config.UpdateRoot,
            release,
            packageExists = release is not null && File.Exists(PackagePath(release)),
            clients,
            onlineClientCount = clients.Count,
            utc = DateTimeOffset.UtcNow
        };
    }

    void PruneClients()
    {
        var cutoff = DateTimeOffset.UtcNow.AddHours(-24);
        foreach (var row in _clients)
            if (row.Value.LastSeenUtc < cutoff) _clients.TryRemove(row.Key, out _);
    }

    static string TrimTo(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

    static string SafeFileName(string? value)
    {
        var result = Path.GetFileName((value ?? "RotationOne_Update.exe").Trim().Trim('"'));
        foreach (var c in Path.GetInvalidFileNameChars()) result = result.Replace(c, '_');
        return string.IsNullOrWhiteSpace(result) ? "RotationOne_Update.exe" : result;
    }

    static string NormalizeVersion(string? value)
    {
        var text = (value ?? "").Trim().TrimStart('v', 'V');
        if (Version.TryParse(text, out var version))
            return version.Build >= 0 ? $"{version.Major}.{version.Minor}.{version.Build}" : $"{version.Major}.{version.Minor}.0";
        return string.IsNullOrWhiteSpace(text) ? "0.0.0" : text;
    }

    static int Compare(string left, string right)
    {
        if (!Version.TryParse(NormalizeVersion(left), out var a)) a = new Version(0, 0, 0);
        if (!Version.TryParse(NormalizeVersion(right), out var b)) b = new Version(0, 0, 0);
        return a.CompareTo(b);
    }

    static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };
}

sealed class UpdateRelease1536
{
    public string Version { get; set; } = "";
    public string MinimumClientVersion { get; set; } = "";
    public bool Mandatory { get; set; }
    public bool Enabled { get; set; } = true;
    public string PackageFileName { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long SizeBytes { get; set; }
    public string ReleaseNotes { get; set; } = "";
    public DateTimeOffset PublishedUtc { get; set; } = DateTimeOffset.UtcNow;
}

sealed class ClientUpdateStatus1536
{
    public bool Enabled { get; set; }
    public string CurrentVersion { get; set; } = "";
    public string LatestVersion { get; set; } = "";
    public string MinimumClientVersion { get; set; } = "";
    public bool UpdateAvailable { get; set; }
    public bool Mandatory { get; set; }
    public bool PackageReady { get; set; }
    public string PackageFileName { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long SizeBytes { get; set; }
    public string ReleaseNotes { get; set; } = "";
    public DateTimeOffset? PublishedUtc { get; set; }
    public string ClientKind { get; set; } = "client";
    public string Machine { get; set; } = "";
}

sealed class ClientUpdateHeartbeat1536
{
    public string Version { get; set; } = "";
    public string Machine { get; set; } = "";
    public string ClientKind { get; set; } = "client";
    public int ProcessId { get; set; }
    public string SessionId { get; set; } = "";
}

sealed class UpdateClientState1536
{
    public string Key { get; set; } = "";
    public string Machine { get; set; } = "";
    public string UserName { get; set; } = "";
    public string ClientKind { get; set; } = "client";
    public string Version { get; set; } = "";
    public int ProcessId { get; set; }
    public string SessionId { get; set; } = "";
    public DateTimeOffset LastSeenUtc { get; set; }
    public bool UpdateAvailable { get; set; }
    public bool UpdateMandatory { get; set; }
    public string LatestVersion { get; set; } = "";
}

sealed class ServerMaintenanceRequest1536
{
    public int Minutes { get; set; } = 2;
    public string Message { get; set; } = "Rotation One Server wordt bijgewerkt. Sla je wijzigingen op.";
    public bool MandatoryDisconnect { get; set; }
}

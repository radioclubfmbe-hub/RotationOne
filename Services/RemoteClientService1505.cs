using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VersuzMusicPlanner.Models;

namespace VersuzMusicPlanner.Services;

/// <summary>
/// 1.5.11 – dunne Rotation One clientlaag met centrale media-migratie. Het centrale .vmp-project en audition-audio
/// blijven op RotationOne.Server; de WPF-client bewaart alleen een tijdelijke cache.
/// </summary>
public static class RemoteClientService1505
{
    static readonly object Sync = new();
    static HttpClient? _http;
    static string _token = "";
    static string _revision = "";
    static string _serverAddress = "";
    static bool _hasEditLock;
    static string _lockOwner = "";
    static string _lockClientName = "";
    static string _serverUploadAudioRoot = "";
    static string _serverTrafficRoot = "";
    static string _serverExportRoot = "";
    static string _serverPlayoutPathRoot = "";
    static string _serverMairListDatabasePath = "";
    static bool _serverMairListReadOnly = true;
    static bool _serverUseOriginalMairListPathsDirectly = true;
    static List<RemotePlayoutPathMapping1510> _serverPlayoutPathMappings = new();
    static bool _lastProjectLoadUsedCache;
    static long _serverMaxUploadBytes = 2L * 1024L * 1024L * 1024L;

    public static bool IsRemoteSession => !string.IsNullOrWhiteSpace(_token) && !string.IsNullOrWhiteSpace(_serverAddress);
    public static bool HasEditLock => IsRemoteSession && _hasEditLock;
    public static bool IsReadOnly => IsRemoteSession && !_hasEditLock;
    public static string ServerAddress => _serverAddress;
    public static string LockOwner => _lockOwner;
    public static string LockClientName => _lockClientName;
    public static string CurrentRevision => _revision;
    public static string ServerUploadAudioRoot => _serverUploadAudioRoot;
    public static string ServerTrafficRoot => _serverTrafficRoot;
    public static string ServerExportRoot => _serverExportRoot;
    public static string ServerPlayoutPathRoot => _serverPlayoutPathRoot;
    public static string ServerMairListDatabasePath => _serverMairListDatabasePath;
    public static bool ServerMairListReadOnly => _serverMairListReadOnly;
    public static bool ServerUseOriginalMairListPathsDirectly => _serverUseOriginalMairListPathsDirectly;
    public static IReadOnlyList<RemotePlayoutPathMapping1510> ServerPlayoutPathMappings => _serverPlayoutPathMappings;
    public static bool LastProjectLoadUsedCache => _lastProjectLoadUsedCache;
    public static long ServerMaxUploadBytes => _serverMaxUploadBytes;
    // 1.5.37: gebruikt uitsluitend door de centrale updater/SignalR updatehub.
    internal static string UpdateAccessToken1536 => _token;
    public static string ClientVersion1536
    {
        get
        {
            var v = typeof(RemoteClientService1505).Assembly.GetName().Version;
            return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        }
    }
    public static string ClientKind1536 => ServerClientMode1516.IsServerClient ? "server-client" : "client";

    public static string StateFolder
    {
        get
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VersuzMusicPlanner");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string SettingsPath => Path.Combine(StateFolder, "remote-client.json");
    public static string CacheFolder
    {
        get
        {
            var folder = LocalProfileService1510.CurrentCacheRoot;
            if (string.IsNullOrWhiteSpace(folder)) folder = Path.Combine(StateFolder, "RemoteCache");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }
    public static string CachedProjectPath => Path.Combine(CacheFolder, "RotationOneRemoteProject.vmp");
    public static string CachedProjectRevisionPath => Path.Combine(CacheFolder, "RotationOneRemoteProject.revision");

    // 1.5.22: een fout ingestelde/alleen-lezen profielcache mag een normale Save of
    // het afsluiten nooit meer breken. Bij Access Denied valt Rotation One terug op LocalAppData.
    public static string GetWritableProjectCachePath1516()
    {
        try
        {
            var path = CachedProjectPath;
            var folder = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, ".rotationone-write-test");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return path;
        }
        catch
        {
            var folder = Path.Combine(StateFolder, "RemoteCacheFallback");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "RotationOneRemoteProject.vmp");
        }
    }

    public static string DatabaseCacheFolder
    {
        get
        {
            var folder = Path.Combine(CacheFolder, "Database");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string AudioCacheFolder
    {
        get
        {
            var folder = Path.Combine(CacheFolder, "Audio");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string TrafficCacheFolder
    {
        get
        {
            var folder = Path.Combine(CacheFolder, "Traffic");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static string ExportStagingFolder
    {
        get
        {
            var folder = Path.Combine(CacheFolder, "ExportStaging");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public static RemoteClientSettings1505 LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
                return JsonSerializer.Deserialize<RemoteClientSettings1505>(File.ReadAllText(SettingsPath), JsonOptions()) ?? new RemoteClientSettings1505();
        }
        catch { }
        return new RemoteClientSettings1505();
    }

    public static void SaveSettings(RemoteClientSettings1505 settings)
    {
        Directory.CreateDirectory(StateFolder);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static async Task<RemoteLoginResult1505> LoginAsync(string serverAddress, string userName, string password, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeServerAddress(serverAddress);
        var client = CreateClient(normalized);
        using var response = await client.PostAsync("api/auth/login", JsonContent(new { userName, password }), cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await SafeReadAsync(response, cancellationToken).ConfigureAwait(false);
            return new RemoteLoginResult1505(false, $"Serverlogin mislukt ({(int)response.StatusCode}). {detail}", null);
        }

        var dto = JsonSerializer.Deserialize<RemoteLoginResponse1505>(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false), JsonOptions());
        if (dto is null || string.IsNullOrWhiteSpace(dto.Token)) return new RemoteLoginResult1505(false, "De server gaf geen geldig login-token terug.", null);

        lock (Sync)
        {
            _serverAddress = normalized;
            _token = dto.Token;
            _http = client;
            _revision = "";
            _hasEditLock = false;
            _lockOwner = "";
            _lockClientName = "";
            ApplyAuthorizationHeader();
        }

        await RefreshStorageInfoAsync(cancellationToken).ConfigureAwait(false);

        var user = new UserAccount
        {
            UserName = dto.UserName ?? userName,
            DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? userName : dto.DisplayName,
            Enabled = true,
            IsAdministrator = dto.IsAdministrator,
            Permissions = dto.Permissions ?? new List<string>()
        };
        return new RemoteLoginResult1505(true, "Verbonden met Rotation One Server.", user);
    }

    public static async Task<RemoteLockResult1505> AcquireEditLockAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var clientName = Environment.MachineName + " / " + Environment.UserName;
        using var response = await _http!.PostAsync("api/project/lock/acquire", JsonContent(new { clientName }), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return new RemoteLockResult1505(false, true, "", "", "Projectlock kon niet worden aangevraagd: " + text);
        var dto = JsonSerializer.Deserialize<RemoteLockResponse1505>(text, JsonOptions()) ?? new RemoteLockResponse1505();
        _hasEditLock = dto.Acquired;
        _lockOwner = dto.Owner ?? "";
        _lockClientName = dto.ClientName ?? "";
        var message = dto.Acquired
            ? "Schrijflock actief: wijzigingen kunnen centraal worden opgeslagen."
            : $"Alleen-lezen: {dto.Owner} bewerkt het project op {dto.ClientName}.";
        return new RemoteLockResult1505(dto.Acquired, dto.ReadOnly, _lockOwner, _lockClientName, message);
    }

    public static async Task<string> DownloadProjectAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        _lastProjectLoadUsedCache = false;
        using var response = await _http!.GetAsync("api/project/download", HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Centraal project kon niet worden gedownload: " + await SafeReadAsync(response, cancellationToken).ConfigureAwait(false));

        var revision = ReadRevision(response);
        var temp = CachedProjectPath + ".tmp";
        await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
        await using (var output = File.Create(temp))
            await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        File.Move(temp, CachedProjectPath, true);
        _revision = revision;
        try { File.WriteAllText(CachedProjectRevisionPath, revision ?? ""); } catch { }
        return CachedProjectPath;
    }

    public static async Task<string> DownloadProjectIfChangedAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        _lastProjectLoadUsedCache = false;
        try
        {
            using var response = await _http!.GetAsync("api/project/info", cancellationToken).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var info = JsonSerializer.Deserialize<RemoteProjectInfo1510>(text, JsonOptions());
                var localRevision = File.Exists(CachedProjectRevisionPath) ? File.ReadAllText(CachedProjectRevisionPath).Trim() : "";
                if (info?.Exists == true && File.Exists(CachedProjectPath) && !string.IsNullOrWhiteSpace(info.Revision)
                    && string.Equals(info.Revision, localRevision, StringComparison.OrdinalIgnoreCase))
                {
                    _revision = info.Revision!;
                    _lastProjectLoadUsedCache = true;
                    return CachedProjectPath;
                }
            }
        }
        catch { /* Cachecheck mag een normale download nooit blokkeren. */ }
        return await DownloadProjectAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task UploadProjectAsync(string localProjectPath, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!_hasEditLock) throw new InvalidOperationException($"Dit project is alleen-lezen. Actieve editor: {_lockOwner} op {_lockClientName}.");
        if (!File.Exists(localProjectPath)) throw new FileNotFoundException("Lokale projectcache ontbreekt.", localProjectPath);

        var fileInfo = new FileInfo(localProjectPath);
        if (_serverMaxUploadBytes > 0 && fileInfo.Length > _serverMaxUploadBytes)
            throw new InvalidOperationException($"Het Rotation One-project is {fileInfo.Length / 1024d / 1024d:0.0} MB, maar de server laat maximaal {_serverMaxUploadBytes / 1024d / 1024d:0.0} MB toe. Verhoog MaxUploadBytes in serverconfig.json en herstart RotationOne.Server.");

        // 1.5.23: iedere poging krijgt een NIEUWE FileStream/HttpRequestMessage. Een afgebroken
        // TCP-upload kan niet betrouwbaar vanaf dezelfde StreamContent worden hervat. Eén retry
        // vangt een korte netwerkreset op zonder de lokale projectsave kwijt te raken.
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                await using var input = new FileStream(localProjectPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan);
                using var content = new StreamContent(input, 1024 * 256);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                content.Headers.ContentLength = fileInfo.Length;
                using var request = new HttpRequestMessage(HttpMethod.Put, "api/project/upload") { Content = content };
                request.Headers.ExpectContinue = true;
                if (!string.IsNullOrWhiteSpace(_revision)) request.Headers.TryAddWithoutValidation("X-RotationOne-Base-Revision", _revision);

                using var response = await _http!.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.Conflict)
                    throw new InvalidOperationException("Centraal opslaan geweigerd om overschrijven te voorkomen. " + text);
                if ((int)response.StatusCode == 413)
                    throw new InvalidOperationException("Centraal opslaan geweigerd omdat het project groter is dan MaxUploadBytes op RotationOne.Server. " + text);
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException($"Centraal opslaan mislukt ({(int)response.StatusCode}). {text}");

                var dto = JsonSerializer.Deserialize<RemoteUploadResponse1505>(text, JsonOptions());
                if (!string.IsNullOrWhiteSpace(dto?.Revision))
                {
                    _revision = dto.Revision!;
                    try { File.WriteAllText(CachedProjectRevisionPath, _revision); } catch { }
                }
                return;
            }
            catch (HttpRequestException ex) when (attempt == 1 && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(750, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException ex) when (attempt == 1 && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(750, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new IOException($"De verbinding met Rotation One Server werd verbroken tijdens het centraal opslaan van {fileInfo.Length / 1024d / 1024d:0.0} MB. De lokale projectcache is wel veilig bewaard. Controleer de server en probeer Opslaan opnieuw.", ex);
            }
            catch (IOException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new IOException($"De projectupload naar Rotation One Server werd onderbroken. De lokale projectcache is wel veilig bewaard. Controleer netwerk/server en probeer Opslaan opnieuw. Detail: {ex.Message}", ex);
            }
        }
    }

    // 1.5.29: dezelfde .vmp-snapshot als vroeger, maar gecomprimeerd en volledig op de
    // background worker. Dit laat het projectformaat en de bewezen loader ongemoeid terwijl
    // 200-300 MB JSON in de praktijk vaak tot enkele tientallen MB netwerkverkeer krimpt.
    public static async Task UploadProjectGzip1529Async(string localProjectPath, string gzipPath, long uncompressedLength, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!_hasEditLock) throw new RemoteFastSyncUploadException1529($"Dit project is alleen-lezen. Actieve editor: {_lockOwner} op {_lockClientName}.", conflict: true);
        if (!File.Exists(localProjectPath)) throw new FileNotFoundException("Lokale projectcache ontbreekt.", localProjectPath);
        if (!File.Exists(gzipPath)) throw new FileNotFoundException("Fast-sync pakket ontbreekt.", gzipPath);
        if (_serverMaxUploadBytes > 0 && uncompressedLength > _serverMaxUploadBytes)
            throw new RemoteFastSyncUploadException1529($"Het Rotation One-project is {uncompressedLength / 1024d / 1024d:0.0} MB, maar de server laat maximaal {_serverMaxUploadBytes / 1024d / 1024d:0.0} MB toe.", conflict: true);

        var compressedInfo = new FileInfo(gzipPath);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                await using var input = new FileStream(gzipPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan);
                using var content = new StreamContent(input, 1024 * 256);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
                content.Headers.ContentLength = compressedInfo.Length;
                using var request = new HttpRequestMessage(HttpMethod.Put, "api/project/upload-gzip") { Content = content };
                request.Headers.ExpectContinue = true;
                request.Headers.TryAddWithoutValidation("X-RotationOne-Uncompressed-Length", uncompressedLength.ToString(System.Globalization.CultureInfo.InvariantCulture));
                request.Headers.TryAddWithoutValidation("X-RotationOne-FastSync", "1.5.29");
                if (!string.IsNullOrWhiteSpace(_revision)) request.Headers.TryAddWithoutValidation("X-RotationOne-Base-Revision", _revision);

                using var response = await _http!.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                // Compatibiliteit met een nog niet bijgewerkte server: de worker valt terug
                // op de 1.5.23 raw upload, nog steeds buiten de UI-thread.
                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
                {
                    await UploadProjectAsync(localProjectPath, cancellationToken).ConfigureAwait(false);
                    return;
                }
                if (response.StatusCode == HttpStatusCode.Conflict)
                    throw new RemoteFastSyncUploadException1529("Fast Sync geweigerd om overschrijven te voorkomen. " + text, conflict: true);
                if ((int)response.StatusCode == 423)
                    throw new RemoteFastSyncUploadException1529("Serverplanning is bezig; Fast Sync wacht automatisch en probeert opnieuw.", transient: true);
                if ((int)response.StatusCode == 413)
                    throw new RemoteFastSyncUploadException1529("Fast Sync geweigerd omdat het project groter is dan MaxUploadBytes op RotationOne.Server. " + text, conflict: true);
                if (!response.IsSuccessStatusCode)
                    throw new RemoteFastSyncUploadException1529($"Fast Sync mislukt ({(int)response.StatusCode}). {text}", transient: (int)response.StatusCode >= 500);

                var dto = JsonSerializer.Deserialize<RemoteUploadResponse1505>(text, JsonOptions());
                if (!string.IsNullOrWhiteSpace(dto?.Revision))
                {
                    _revision = dto.Revision!;
                    try { File.WriteAllText(CachedProjectRevisionPath, _revision); } catch { }
                }
                return;
            }
            catch (RemoteFastSyncUploadException1529) { throw; }
            catch (HttpRequestException ex) when (attempt == 1 && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(600, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException ex) when (attempt == 1 && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(600, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new RemoteFastSyncUploadException1529("Rotation One Server is tijdelijk niet bereikbaar; de lokale wijzigingen blijven veilig en worden opnieuw geprobeerd.", transient: true, inner: ex);
            }
            catch (IOException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new RemoteFastSyncUploadException1529("De Fast Sync-upload werd onderbroken; de lokale wijzigingen blijven veilig en worden opnieuw geprobeerd.", transient: true, inner: ex);
            }
        }
    }

    // 1.5.29 FAST PLAYLIST LANE: verstuur alleen de geplande playlists. De server
    // maakt dit onmiddellijk zichtbaar voor Playout One; de volledige .vmp volgt apart.
    // Return false betekent: server is ouder en kent deze endpoint niet.
    public static async Task<bool> UploadPlaylistSnapshotGzip1529Async(string gzipPath, DateTime savedUtc, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!_hasEditLock) throw new RemoteFastSyncUploadException1529($"Dit project is alleen-lezen. Actieve editor: {_lockOwner} op {_lockClientName}.", conflict: true);
        if (!File.Exists(gzipPath)) throw new FileNotFoundException("Playlist fast-sync pakket ontbreekt.", gzipPath);

        var info = new FileInfo(gzipPath);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            try
            {
                await using var input = new FileStream(gzipPath, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                using var content = new StreamContent(input, 128 * 1024);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
                content.Headers.ContentLength = info.Length;
                using var request = new HttpRequestMessage(HttpMethod.Put, "api/project/playlists-fast-sync") { Content = content };
                request.Headers.ExpectContinue = false; // klein pakket: meteen sturen is sneller
                request.Headers.TryAddWithoutValidation("X-RotationOne-FastPlaylist", "1.5.29");
                request.Headers.TryAddWithoutValidation("X-RotationOne-SavedUtc", savedUtc.ToUniversalTime().ToString("O"));

                using var response = await _http!.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed) return false;
                if (response.StatusCode == HttpStatusCode.Conflict)
                    throw new RemoteFastSyncUploadException1529("Playlist fast-sync geweigerd om een schrijfconflict te voorkomen. " + text, conflict: true);
                if ((int)response.StatusCode == 423)
                    throw new RemoteFastSyncUploadException1529("Serverplanning is bezig; playlist fast-sync probeert automatisch opnieuw.", transient: true);
                if ((int)response.StatusCode == 413)
                    throw new RemoteFastSyncUploadException1529("Playlist fast-sync is onverwacht te groot en werd door de server geweigerd. " + text, conflict: true);
                if (!response.IsSuccessStatusCode)
                    throw new RemoteFastSyncUploadException1529($"Playlist fast-sync mislukt ({(int)response.StatusCode}). {text}", transient: (int)response.StatusCode >= 500);
                return true;
            }
            catch (RemoteFastSyncUploadException1529) { throw; }
            catch (HttpRequestException ex) when (attempt == 1 && !cancellationToken.IsCancellationRequested)
            { await Task.Delay(350, cancellationToken).ConfigureAwait(false); }
            catch (IOException ex) when (attempt == 1 && !cancellationToken.IsCancellationRequested)
            { await Task.Delay(350, cancellationToken).ConfigureAwait(false); }
            catch (HttpRequestException ex)
            { throw new RemoteFastSyncUploadException1529("Rotation One Server is tijdelijk niet bereikbaar; playlistwijzigingen blijven lokaal en worden opnieuw geprobeerd.", transient: true, inner: ex); }
            catch (IOException ex) when (!cancellationToken.IsCancellationRequested)
            { throw new RemoteFastSyncUploadException1529("Playlist fast-sync werd onderbroken; wijzigingen blijven lokaal en worden opnieuw geprobeerd.", transient: true, inner: ex); }
        }
        return true;
    }

    public static async Task<bool> HeartbeatAsync(CancellationToken cancellationToken = default)
    {
        if (!IsRemoteSession || !_hasEditLock) return false;
        try
        {
            using var response = await _http!.PostAsync("api/project/lock/heartbeat", new StringContent("", Encoding.UTF8, "application/json"), cancellationToken).ConfigureAwait(false);
            if (response.IsSuccessStatusCode) return true;
            _hasEditLock = false;
            return false;
        }
        catch { return false; }
    }

    public static async Task ReleaseAsync()
    {
        if (!IsRemoteSession) return;
        try
        {
            // 1.5.22: afsluiten mag nooit secondenlang blijven hangen op een trage/weggevallen server.
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            if (_hasEditLock) await _http!.PostAsync("api/project/lock/release", new StringContent("", Encoding.UTF8, "application/json"), cts.Token).ConfigureAwait(false);
            await _http!.PostAsync("api/auth/logout", new StringContent("", Encoding.UTF8, "application/json"), cts.Token).ConfigureAwait(false);
        }
        catch { }
        finally
        {
            _hasEditLock = false;
            _token = "";
            _serverUploadAudioRoot = "";
            _serverTrafficRoot = "";
            _serverExportRoot = "";
            _serverPlayoutPathRoot = "";
            _serverPlayoutPathMappings = new();
            _serverMairListDatabasePath = "";
            _serverMairListReadOnly = true;
            _serverUseOriginalMairListPathsDirectly = true;
        }
    }

    /// <summary>1.5.43 – stream serveraudio rechtstreeks naar een door de gebruiker gekozen lokale exportmap.</summary>
    public static async Task DownloadAudioToFile1543Async(string serverPath, string destinationPath, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (string.IsNullOrWhiteSpace(serverPath)) throw new ArgumentException("Serverpad ontbreekt.", nameof(serverPath));
        if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("Doelpad ontbreekt.", nameof(destinationPath));
        var folder = Path.GetDirectoryName(destinationPath);
        if (string.IsNullOrWhiteSpace(folder)) throw new InvalidOperationException("Ongeldige exportmap.");
        Directory.CreateDirectory(folder);
        if (File.Exists(destinationPath)) throw new IOException("Doelbestand bestaat al: " + destinationPath);

        var temp = destinationPath + ".rotationone-download";
        try
        {
            using var response = await _http!.GetAsync("api/audio?path=" + Uri.EscapeDataString(serverPath), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException("Audio-download mislukt: " + await SafeReadAsync(response, cancellationToken).ConfigureAwait(false));
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan))
                await input.CopyToAsync(output, 1024 * 256, cancellationToken).ConfigureAwait(false);
            File.Move(temp, destinationPath, false);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    public static async Task<string> GetAuditionAudioPathAsync(string serverPath, CancellationToken cancellationToken = default)
    {
        if (!IsRemoteSession) return serverPath;
        if (string.IsNullOrWhiteSpace(serverPath)) return "";

        var extension = Path.GetExtension(serverPath);
        if (string.IsNullOrWhiteSpace(extension) || extension.Length > 10) extension = ".audio";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serverPath.ToUpperInvariant())));
        var local = Path.Combine(AudioCacheFolder, hash + extension.ToLowerInvariant());
        var metaPath = local + ".meta";

        long remoteTicks = 0;
        long remoteLength = 0;
        try
        {
            using var infoResponse = await _http!.GetAsync("api/audio/info?path=" + Uri.EscapeDataString(serverPath), cancellationToken).ConfigureAwait(false);
            if (!infoResponse.IsSuccessStatusCode) throw new InvalidOperationException(await SafeReadAsync(infoResponse, cancellationToken).ConfigureAwait(false));
            var info = JsonSerializer.Deserialize<RemoteAudioInfo1505>(await infoResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false), JsonOptions());
            remoteTicks = info?.LastWriteUtcTicks ?? 0;
            remoteLength = info?.Length ?? 0;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Audio is niet bereikbaar op Rotation One Server. Controleer AllowedAudioRoots in serverconfig.json. " + ex.Message, ex);
        }

        if (File.Exists(local) && File.Exists(metaPath))
        {
            try
            {
                var meta = JsonSerializer.Deserialize<RemoteAudioCacheMeta1505>(File.ReadAllText(metaPath), JsonOptions());
                if (meta is not null && meta.LastWriteUtcTicks == remoteTicks && meta.Length == remoteLength && new FileInfo(local).Length == remoteLength)
                    return local;
            }
            catch { }
        }

        var temp = local + ".tmp";
        using (var response = await _http!.GetAsync("api/audio?path=" + Uri.EscapeDataString(serverPath), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Audio-download mislukt: " + await SafeReadAsync(response, cancellationToken).ConfigureAwait(false));
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = File.Create(temp);
            await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        }
        File.Move(temp, local, true);
        File.WriteAllText(metaPath, JsonSerializer.Serialize(new RemoteAudioCacheMeta1505 { ServerPath = serverPath, LastWriteUtcTicks = remoteTicks, Length = remoteLength }));
        return local;
    }

    public static string GetAuditionAudioPath(string serverPath)
        => GetAuditionAudioPathAsync(serverPath).GetAwaiter().GetResult();


    public static async Task<string> GetRemoteDatabasePathAsync(string serverPath, CancellationToken cancellationToken = default)
    {
        if (!IsRemoteSession) return serverPath;
        if (string.IsNullOrWhiteSpace(serverPath)) return "";

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(serverPath.ToUpperInvariant())));
        var local = Path.Combine(DatabaseCacheFolder, hash + ".mldb");
        var metaPath = local + ".meta";
        long remoteTicks;
        long remoteLength;

        using (var infoResponse = await _http!.GetAsync("api/database/info?path=" + Uri.EscapeDataString(serverPath), cancellationToken).ConfigureAwait(false))
        {
            if (!infoResponse.IsSuccessStatusCode)
                throw new InvalidOperationException("mAirList-database is niet bereikbaar op de server. Controleer AllowedDatabaseRoots in serverconfig.json. " + await SafeReadAsync(infoResponse, cancellationToken).ConfigureAwait(false));
            var info = JsonSerializer.Deserialize<RemoteDatabaseInfo1505>(await infoResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false), JsonOptions());
            remoteTicks = info?.LastWriteUtcTicks ?? 0;
            remoteLength = info?.Length ?? 0;
        }

        if (File.Exists(local) && File.Exists(metaPath))
        {
            try
            {
                var meta = JsonSerializer.Deserialize<RemoteDatabaseCacheMeta1505>(File.ReadAllText(metaPath), JsonOptions());
                if (meta is not null && meta.LastWriteUtcTicks == remoteTicks && meta.Length == remoteLength && new FileInfo(local).Length == remoteLength)
                    return local;
            }
            catch { }
        }

        var temp = local + ".tmp";
        using (var response = await _http!.GetAsync("api/database?path=" + Uri.EscapeDataString(serverPath), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Database-download mislukt: " + await SafeReadAsync(response, cancellationToken).ConfigureAwait(false));
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = File.Create(temp);
            await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        }
        File.Move(temp, local, true);
        File.WriteAllText(metaPath, JsonSerializer.Serialize(new RemoteDatabaseCacheMeta1505 { ServerPath = serverPath, LastWriteUtcTicks = remoteTicks, Length = remoteLength }));
        return local;
    }


    public static async Task<ServerMediaConfiguration1506> GetMediaConfigurationAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/media/config", cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Server-media-instellingen konden niet worden geladen: " + text);
        return JsonSerializer.Deserialize<ServerMediaConfiguration1506>(text, JsonOptions()) ?? new ServerMediaConfiguration1506();
    }

    public static async Task SaveMediaConfigurationAsync(ServerMediaConfiguration1506 configuration, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var body = JsonSerializer.Serialize(configuration);
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/media/config")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        using var response = await _http!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Server-media-instellingen konden niet worden opgeslagen. Alleen een administrator of gebruiker met SETTINGS-recht mag dit wijzigen. " + text);
    }

    public static async Task<ServerMediaCheckResponse1506> CheckMediaPathsAsync(IEnumerable<string> paths, bool rebuildIndex, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var list = paths.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        var body = JsonSerializer.Serialize(new { paths = list, rebuildIndex });
        using var response = await _http!.PostAsync("api/media/check", new StringContent(body, Encoding.UTF8, "application/json"), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Media Check op de server is mislukt: " + text);
        return JsonSerializer.Deserialize<ServerMediaCheckResponse1506>(text, JsonOptions()) ?? new ServerMediaCheckResponse1506();
    }

    public static async Task<string> RebuildMediaIndexAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.PostAsync("api/media/index/rebuild", new StringContent("{}", Encoding.UTF8, "application/json"), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Server-media-index kon niet worden opgebouwd: " + text);
        return text;
    }


    public static async Task RefreshStorageInfoAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/storage/info", cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Serveropslag-informatie kon niet worden geladen: " + text);
        var dto = JsonSerializer.Deserialize<RemoteStorageInfo1507>(text, JsonOptions()) ?? new RemoteStorageInfo1507();
        _serverUploadAudioRoot = dto.UploadAudioRoot ?? "";
        _serverTrafficRoot = dto.TrafficRoot ?? "";
        _serverExportRoot = dto.ExportRoot ?? "";
        _serverPlayoutPathRoot = string.IsNullOrWhiteSpace(dto.PlayoutPathRoot) ? _serverExportRoot : dto.PlayoutPathRoot!;
        _serverPlayoutPathMappings = dto.PlayoutPathMappings ?? new List<RemotePlayoutPathMapping1510>();
        _serverMairListDatabasePath = dto.ServerMairListDatabasePath ?? "";
        _serverMairListReadOnly = dto.ServerMairListReadOnly;
        _serverUseOriginalMairListPathsDirectly = dto.UseOriginalMairListPathsDirectly;
        _serverMaxUploadBytes = dto.MaxUploadBytes > 0 ? dto.MaxUploadBytes : _serverMaxUploadBytes;
    }

    public static async Task<string> UploadAudioFileAsync(string localPath, string? subfolder = null, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!File.Exists(localPath)) throw new FileNotFoundException("Audiobestand niet gevonden.", localPath);
        await using var input = File.Open(localPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var content = new StreamContent(input);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var url = "api/upload/audio?fileName=" + Uri.EscapeDataString(Path.GetFileName(localPath))
            + "&subfolder=" + Uri.EscapeDataString(string.IsNullOrWhiteSpace(subfolder) ? "Uploads" : subfolder);
        using var response = await _http!.PostAsync(url, content, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Audio-upload mislukt ({(int)response.StatusCode}): {text}");
        var dto = JsonSerializer.Deserialize<RemoteUploadFileResponse1507>(text, JsonOptions());
        if (string.IsNullOrWhiteSpace(dto?.ServerPath)) throw new InvalidOperationException("Server gaf na audio-upload geen serverpad terug.");
        return dto.ServerPath!;
    }

    public static async Task UploadSidecarMmdAsync(string serverAudioPath, string localMmdPath, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!File.Exists(localMmdPath)) throw new FileNotFoundException("MMD-sidecar ontbreekt.", localMmdPath);
        await using var input = File.Open(localMmdPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var content = new StreamContent(input);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        using var response = await _http!.PostAsync("api/media/sidecar?audioPath=" + Uri.EscapeDataString(serverAudioPath), content, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("MMD kon niet naar de server worden gepubliceerd: " + text);
    }

    public static async Task<string> UploadTrafficFileAsync(string localPath, string station, string kind, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!File.Exists(localPath)) throw new FileNotFoundException("TPI-bestand niet gevonden.", localPath);
        await using var input = File.Open(localPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var content = new StreamContent(input);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        var url = "api/traffic/upload?station=" + Uri.EscapeDataString(station)
            + "&kind=" + Uri.EscapeDataString(kind)
            + "&fileName=" + Uri.EscapeDataString(Path.GetFileName(localPath));
        using var response = await _http!.PostAsync(url, content, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Traffic-upload mislukt: " + text);
        var dto = JsonSerializer.Deserialize<RemoteUploadFileResponse1507>(text, JsonOptions());
        return dto?.ServerPath ?? "";
    }

    public static async Task<string> DownloadTrafficFolderAsync(string station, string kind, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var safeStation = SanitizeLocalSegment1507(station);
        var safeKind = SanitizeLocalSegment1507(kind);
        var folder = Path.Combine(TrafficCacheFolder, safeKind, safeStation);
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.EnumerateFiles(folder, "*.tpi", SearchOption.TopDirectoryOnly))
        {
            try { File.Delete(old); } catch { }
        }

        var listUrl = "api/traffic/list?station=" + Uri.EscapeDataString(station) + "&kind=" + Uri.EscapeDataString(kind);
        using var listResponse = await _http!.GetAsync(listUrl, cancellationToken).ConfigureAwait(false);
        var listText = await listResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!listResponse.IsSuccessStatusCode) throw new InvalidOperationException("Servertraffic kon niet worden opgevraagd: " + listText);
        var files = JsonSerializer.Deserialize<List<RemoteServerFile1507>>(listText, JsonOptions()) ?? new List<RemoteServerFile1507>();
        foreach (var row in files)
        {
            if (string.IsNullOrWhiteSpace(row.Name)) continue;
            var url = "api/traffic/file?station=" + Uri.EscapeDataString(station) + "&kind=" + Uri.EscapeDataString(kind) + "&fileName=" + Uri.EscapeDataString(row.Name);
            using var response = await _http!.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) continue;
            var target = Path.Combine(folder, Path.GetFileName(row.Name));
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = File.Create(target);
            await source.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
        }
        return folder;
    }

    public static async Task<int> PublishExportTreeAsync(string localRoot, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (!Directory.Exists(localRoot)) return 0;
        var files = Directory.EnumerateFiles(localRoot, "*", SearchOption.AllDirectories).ToList();
        var expected = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var count = 0;
        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(localRoot, file).Replace('/', '\\');
            var length = new FileInfo(file).Length;
            await using var input = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var content = new StreamContent(input);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var response = await _http!.PostAsync("api/export/upload?relativePath=" + Uri.EscapeDataString(relative), content, cancellationToken).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"Serverexport mislukt bij {relative}: {text}");
            expected[relative] = length;
            count++;
        }

        // 1.5.30: 'klaar' means physically present on Rotation One Server, not merely that
        // every HTTP upload returned. Verify the server-side tree and exact file lengths.
        using var verify = await _http!.GetAsync("api/export/list", cancellationToken).ConfigureAwait(false);
        verify.EnsureSuccessStatusCode();
        var rows = await verify.Content.ReadFromJsonAsync<List<RemoteExportFile1530>>(cancellationToken: cancellationToken).ConfigureAwait(false) ?? [];
        var actual = rows.ToDictionary(x => (x.RelativePath ?? "").Replace('/', '\\'), x => x.Length, StringComparer.OrdinalIgnoreCase);
        var missing = expected.Where(x => !actual.TryGetValue(x.Key, out var len) || len != x.Value).Select(x => x.Key).Take(10).ToArray();
        if (missing.Length > 0)
            throw new IOException("Export-upload antwoordde OK, maar fysieke servercontrole faalde voor: " + string.Join(", ", missing));
        return count;
    }

    public static string MapLocalExportPathToServer(string path)
    {
        if (!IsRemoteSession || string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(_serverExportRoot)) return path;
        try
        {
            var localRoot = Path.GetFullPath(ExportStagingFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var full = Path.GetFullPath(path);
            if (!full.Equals(localRoot, StringComparison.OrdinalIgnoreCase) && !full.StartsWith(localRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return path;
            var relative = Path.GetRelativePath(localRoot, full).Replace('/', '\\');
            // 1.5.30: this helper maps LOCAL STAGING -> PHYSICAL SERVER EXPORT ROOT only.
            // TPI path translation to the playout-visible root happens exactly once in
            // MapServerPathToPlayoutPath. Mixing both responsibilities produced invalid TPI paths.
            return _serverExportRoot.TrimEnd('\\', '/') + "\\" + relative;
        }
        catch { return path; }
    }

    /// <summary>
    /// Zet een fysiek serverpad om naar het pad dat de playout-machine moet zien.
    /// Een thuisclient of laptop heeft daardoor nooit invloed op paden in de TPI/M3U.
    /// </summary>
    public static string MapServerPathToPlayoutPath(string path)
    {
        if (!IsRemoteSession || string.IsNullOrWhiteSpace(path)) return path;
        try
        {
            // ExportRoot heeft een eigen expliciet PlayoutPathRoot.
            if (!string.IsNullOrWhiteSpace(_serverExportRoot) && !string.IsNullOrWhiteSpace(_serverPlayoutPathRoot))
            {
                var source = _serverExportRoot.TrimEnd('\\', '/');
                if (path.Equals(source, StringComparison.OrdinalIgnoreCase) || path.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase))
                {
                    var rest = path.Length == source.Length ? "" : path[(source.Length + 1)..];
                    return _serverPlayoutPathRoot.TrimEnd('\\', '/') + (string.IsNullOrWhiteSpace(rest) ? "" : "\\" + rest);
                }
            }

            foreach (var mapping in _serverPlayoutPathMappings.Where(x => x.Enabled && !string.IsNullOrWhiteSpace(x.ServerRoot) && !string.IsNullOrWhiteSpace(x.PlayoutRoot)))
            {
                var source = mapping.ServerRoot!.Trim().Trim('"').TrimEnd('\\', '/');
                if (!path.Equals(source, StringComparison.OrdinalIgnoreCase) && !path.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                var rest = path.Length == source.Length ? "" : path[(source.Length + 1)..];
                return mapping.PlayoutRoot!.Trim().Trim('"').TrimEnd('\\', '/') + (string.IsNullOrWhiteSpace(rest) ? "" : "\\" + rest);
            }
        }
        catch { }
        return path;
    }

    static string SanitizeLocalSegment1507(string value)
    {
        var result = string.IsNullOrWhiteSpace(value) ? "Station" : value.Trim();
        foreach (var c in Path.GetInvalidFileNameChars()) result = result.Replace(c, '_');
        return result.Replace("..", "_");
    }

    public static async Task<List<UserAccount>> GetServerUsersAsync(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/admin/users", cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Servergebruikers konden niet worden geladen: " + text);
        var rows = JsonSerializer.Deserialize<List<RemoteServerUser1505>>(text, JsonOptions()) ?? new List<RemoteServerUser1505>();
        var result = new List<UserAccount>();
        foreach (var row in rows)
        {
            result.Add(new UserAccount
            {
                UserName = row.UserName ?? "",
                DisplayName = row.DisplayName ?? row.UserName ?? "",
                Enabled = row.Enabled,
                IsAdministrator = row.IsAdministrator,
                Permissions = row.Permissions ?? new List<string>()
            });
        }
        return result;
    }

    public static async Task<(int Imported, int Skipped, int Invalid)> ImportHashedUsersAsync(IEnumerable<UserAccount> localUsers, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var rows = (localUsers ?? Enumerable.Empty<UserAccount>())
            .Where(x => !string.IsNullOrWhiteSpace(x.UserName) && !string.IsNullOrWhiteSpace(x.PasswordHash) && !string.IsNullOrWhiteSpace(x.PasswordSalt))
            .Select(x => new
            {
                userName = x.UserName,
                displayName = x.DisplayName,
                passwordHash = x.PasswordHash,
                passwordSalt = x.PasswordSalt,
                isAdministrator = x.IsAdministrator,
                enabled = x.Enabled,
                permissions = x.Permissions
            }).ToList();
        if (rows.Count == 0) return (0, 0, 0);
        using var response = await _http!.PostAsync("api/admin/users/import-hashes", JsonContent(rows), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Lokale gebruikers konden niet naar de server worden gemigreerd: " + text);
        var result = JsonSerializer.Deserialize<RemoteUserImportResult1507>(text, JsonOptions()) ?? new RemoteUserImportResult1507();
        return (result.Imported, result.Skipped, result.Invalid);
    }

    public static async Task SaveServerUserAsync(UserAccount user, string? password, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var body = JsonSerializer.Serialize(new
        {
            userName = user.UserName,
            displayName = user.DisplayName,
            password = string.IsNullOrWhiteSpace(password) ? null : password,
            isAdministrator = user.IsAdministrator,
            enabled = user.Enabled,
            permissions = user.Permissions
        });
        using var response = await _http!.PostAsync("api/admin/users", new StringContent(body, Encoding.UTF8, "application/json"), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Servergebruiker kon niet worden opgeslagen: " + text);
    }

    public static async Task DeleteServerUserAsync(string userName, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.DeleteAsync("api/admin/users/" + Uri.EscapeDataString(userName), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Servergebruiker kon niet worden verwijderd: " + text);
    }

    public static async Task<ServerPlanningJob1516> EnqueuePlanningJob1516Async(ServerPlanningJobRequest1516 request, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.PostAsync("api/planning/jobs", JsonContent(request), cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Serverplanning kon niet worden gestart: " + text);
        return JsonSerializer.Deserialize<ServerPlanningJob1516>(text, JsonOptions()) ?? throw new InvalidOperationException("De server gaf geen geldige planning-job terug.");
    }

    public static async Task<ServerPlanningJob1516?> GetPlanningJob1516Async(string id, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/planning/jobs/" + Uri.EscapeDataString(id), cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Planningstatus kon niet worden gelezen: " + text);
        return JsonSerializer.Deserialize<ServerPlanningJob1516>(text, JsonOptions());
    }

    public static async Task<ServerProjectState1534?> GetProjectState1534Async(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/project/state", cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        return JsonSerializer.Deserialize<ServerProjectState1534>(text, JsonOptions());
    }

    public static async Task<ServerPlanningRefresh1519> GetPlanningRefresh1519Async(string id, CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/planning/jobs/" + Uri.EscapeDataString(id) + "/refresh", cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Compacte playlistrefresh kon niet worden gelezen: " + text);
        return JsonSerializer.Deserialize<ServerPlanningRefresh1519>(text, JsonOptions()) ?? new ServerPlanningRefresh1519();
    }

    public static async Task<List<ServerPlanningJob1516>> GetPlanningJobs1516Async(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        using var response = await _http!.GetAsync("api/planning/jobs", cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Planningqueue kon niet worden gelezen: " + text);
        return JsonSerializer.Deserialize<List<ServerPlanningJob1516>>(text, JsonOptions()) ?? new List<ServerPlanningJob1516>();
    }


    public static async Task<ClientUpdateStatus1536?> GetCurrentUpdate1536Async(CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        var query =
            "api/updates/current?clientVersion=" + Uri.EscapeDataString(ClientVersion1536) +
            "&machine=" + Uri.EscapeDataString(Environment.MachineName) +
            "&clientKind=" + Uri.EscapeDataString(ClientKind1536);
        using var response = await _http!.GetAsync(query, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return JsonSerializer.Deserialize<ClientUpdateStatus1536>(text, JsonOptions());
    }

    public static async Task SendUpdateHeartbeat1536Async(CancellationToken cancellationToken = default)
    {
        if (!IsRemoteSession || _http is null) return;
        try
        {
            using var response = await _http.PostAsync("api/updates/clients/heartbeat", JsonContent(new
            {
                version = ClientVersion1536,
                machine = Environment.MachineName,
                clientKind = ClientKind1536,
                processId = Environment.ProcessId,
                sessionId = Environment.ProcessId.ToString()
            }), cancellationToken).ConfigureAwait(false);
        }
        catch { /* Heartbeat mag het gewone clientwerk nooit blokkeren. */ }
    }

    public static async Task DownloadUpdatePackage1536Async(
        ClientUpdateStatus1536 update,
        string destination,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        EnsureRemote();
        if (update is null || !update.UpdateAvailable || string.IsNullOrWhiteSpace(update.LatestVersion))
            throw new InvalidOperationException("Er is geen geldige update om te downloaden.");

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + ".downloading";
        try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }

        using var response = await _http!.GetAsync(
            "api/updates/package/" + Uri.EscapeDataString(update.LatestVersion),
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Update downloaden mislukt: " + await SafeReadAsync(response, cancellationToken).ConfigureAwait(false));

        var expectedLength = response.Content.Headers.ContentLength ?? update.SizeBytes;
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, useAsync: true);
        var buffer = new byte[1024 * 256];
        long total = 0;
        while (true)
        {
            var read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read <= 0) break;
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            total += read;
            if (expectedLength > 0) progress?.Report(Math.Clamp(total / (double)expectedLength, 0, 1));
        }
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        File.Move(temporary, destination, true);
        progress?.Report(1);
    }

    public static async Task<(bool Ok, string Message)> TestServerAsync(string serverAddress, CancellationToken cancellationToken = default)
    {
        try
        {
            var client = CreateClient(NormalizeServerAddress(serverAddress));
            using var response = await client.GetAsync("api/health", cancellationToken).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? (true, "Server bereikbaar: " + text) : (false, $"Server antwoordde met {(int)response.StatusCode}: {text}");
        }
        catch (Exception ex) { return (false, "Server niet bereikbaar: " + ex.Message); }
    }

    static HttpClient CreateClient(string normalized)
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        };
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri(normalized.EndsWith("/", StringComparison.Ordinal) ? normalized : normalized + "/"),
            Timeout = TimeSpan.FromMinutes(20)
        };
        return client;
    }

    static void ApplyAuthorizationHeader()
    {
        if (_http is null) return;
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(_token) ? null : new AuthenticationHeaderValue("Bearer", _token);
    }

    static StringContent JsonContent(object value) => new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");
    static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true };
    static string NormalizeServerAddress(string value)
    {
        var result = (value ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(result)) result = "http://127.0.0.1:5500";
        if (!result.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !result.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) result = "http://" + result;
        return result;
    }
    static void EnsureRemote()
    {
        if (!IsRemoteSession || _http is null) throw new InvalidOperationException("Geen actieve Rotation One Server-verbinding.");
    }
    static string ReadRevision(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("X-RotationOne-Revision", out var values))
            foreach (var value in values) if (!string.IsNullOrWhiteSpace(value)) return value.Trim('"');
        return response.Headers.ETag?.Tag?.Trim('"') ?? "";
    }
    static async Task<string> SafeReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        try
        {
            var text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            return text.Length > 800 ? text[..800] : text;
        }
        catch { return response.ReasonPhrase ?? ""; }
    }

    sealed class RemoteLoginResponse1505
    {
        public string? Token { get; set; }
        public string? UserName { get; set; }
        public string? DisplayName { get; set; }
        public bool IsAdministrator { get; set; }
        public List<string>? Permissions { get; set; }
    }
    sealed class RemoteLockResponse1505
    {
        public bool Acquired { get; set; }
        public bool ReadOnly { get; set; }
        public string? Owner { get; set; }
        public string? ClientName { get; set; }
    }
    sealed class RemoteUploadResponse1505 { public bool Ok { get; set; } public string? Revision { get; set; } }


    sealed class RemoteUserImportResult1507 { public int Imported { get; set; } public int Skipped { get; set; } public int Invalid { get; set; } }

    sealed class RemoteServerUser1505
    {
        public string? UserName { get; set; }
        public string? DisplayName { get; set; }
        public bool Enabled { get; set; }
        public bool IsAdministrator { get; set; }
        public List<string>? Permissions { get; set; }
    }
    sealed class RemoteDatabaseInfo1505 { public bool Exists { get; set; } public long Length { get; set; } public long LastWriteUtcTicks { get; set; } }
    sealed class RemoteDatabaseCacheMeta1505 { public string ServerPath { get; set; } = ""; public long LastWriteUtcTicks { get; set; } public long Length { get; set; } }
    sealed class RemoteAudioInfo1505 { public bool Exists { get; set; } public long Length { get; set; } public long LastWriteUtcTicks { get; set; } public string? Extension { get; set; } }
    sealed class RemoteAudioCacheMeta1505 { public string ServerPath { get; set; } = ""; public long LastWriteUtcTicks { get; set; } public long Length { get; set; } }
}


public sealed class ClientUpdateStatus1536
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

public sealed class RemoteClientSettings1505
{
    public bool UseServer { get; set; } = true;
    public string ServerAddress { get; set; } = "http://127.0.0.1:5500";
}

public sealed class RemoteStorageInfo1507
{
    public string? UploadAudioRoot { get; set; }
    public string? TrafficRoot { get; set; }
    public string? ExportRoot { get; set; }
    public string? PlayoutPathRoot { get; set; }
    public List<RemotePlayoutPathMapping1510>? PlayoutPathMappings { get; set; }
    public int ApiPort { get; set; }
    public int WebPort { get; set; }
    public long MaxUploadBytes { get; set; }
    public string? ServerMairListDatabasePath { get; set; }
    public bool ServerMairListReadOnly { get; set; } = true;
    public bool UseOriginalMairListPathsDirectly { get; set; } = true;
}

public sealed class RemoteExportFile1530
{
    public string? RelativePath { get; set; }
    public long Length { get; set; }
    public DateTime LastWriteUtc { get; set; }
}

public sealed class RemotePlayoutPathMapping1510
{
    public bool Enabled { get; set; } = true;
    public string? ServerRoot { get; set; }
    public string? PlayoutRoot { get; set; }
    public string? Description { get; set; }
}

public sealed class RemoteProjectInfo1510
{
    public bool Exists { get; set; }
    public string? Revision { get; set; }
    public long Length { get; set; }
}

public sealed class RemoteUploadFileResponse1507
{
    public bool Ok { get; set; }
    public string? ServerPath { get; set; }
    public string? FileName { get; set; }
}

public sealed class RemoteServerFile1507
{
    public string Name { get; set; } = "";
    public long Length { get; set; }
    public DateTime LastWriteUtc { get; set; }
}

public sealed record RemoteLoginResult1505(bool Success, string Message, UserAccount? User);
public sealed record RemoteLockResult1505(bool Acquired, bool ReadOnly, string Owner, string ClientName, string Message);

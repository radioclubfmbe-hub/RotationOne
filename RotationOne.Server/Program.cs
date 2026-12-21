using Microsoft.AspNetCore.ResponseCompression;
using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.SignalR;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.IO.Compression;
using VersuzMusicPlanner.Services;

var executingVersion1544 = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
var serverVersion1544 = executingVersion1544 is null ? "0.0.0" : $"{executingVersion1544.Major}.{executingVersion1544.Minor}.{Math.Max(0, executingVersion1544.Build)}";

var baseDir = AppContext.BaseDirectory;
var configPath = Path.Combine(baseDir, "serverconfig.json");
var config = ServerConfig.Load(configPath);
config.EnsureStorageDefaults();
config.Save(configPath);
Directory.CreateDirectory(config.DataFolder);
Directory.CreateDirectory(config.BackupFolder);
Directory.CreateDirectory(config.UploadAudioRoot);
Directory.CreateDirectory(config.TrafficRoot);
Directory.CreateDirectory(config.ExportRoot);
Directory.CreateDirectory(config.UpdateRoot);
var projectDir = Path.GetDirectoryName(config.ProjectPath);
if (!string.IsNullOrWhiteSpace(projectDir)) Directory.CreateDirectory(projectDir);

var users = new ServerUserStore(Path.Combine(config.DataFolder, "users.json"));
var tokens = new TokenStore(TimeSpan.FromHours(Math.Max(1, config.TokenLifetimeHours)));
var projectLock = new ProjectEditLock(TimeSpan.FromSeconds(Math.Max(30, config.LockTimeoutSeconds)));
var mediaResolver = new ServerMediaResolver1506(config);
var revisionCache = new ProjectRevisionCache1510();
var webPlaylistStore1516 = new WebPlaylistStore1516(config.ProjectPath, config.DataFolder, config.BackupFolder);
var hubCatalog1540 = new HubCatalogApi1540(config, webPlaylistStore1516);
var planningQueue1516 = new ServerPlanningQueue1516(config, webPlaylistStore1516);
var playoutStatuses1520 = new PlayoutStatusRegistry1520();
var scheduleGeneration1529 = new ScheduleGeneration1529(config.ProjectPath);
var fastPlaylistOverlay1529 = new FastPlaylistOverlay1529(config.DataFolder, config.ProjectPath);
var playoutIntegration1520 = new RotationPlayoutIntegration1520(webPlaylistStore1516, mediaResolver, config, playoutStatuses1520, planningQueue1516, scheduleGeneration1529, fastPlaylistOverlay1529);
var updates1536 = new UpdateDistribution1536(config);

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = Math.Max(1, config.MaxUploadBytes));
// 1.5.32: API/clientverkeer en de browseromgeving hebben bewust een aparte poort.
builder.WebHost.UseUrls($"http://{config.BindAddress}:{config.Port};http://{config.BindAddress}:{config.WebPort}");
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "application/json", "text/plain", "text/html" });
});
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddSignalR(options =>
{
    options.KeepAliveInterval = TimeSpan.FromSeconds(10);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(30);
});
builder.Services.AddSingleton(config);
builder.Services.AddSingleton(playoutStatuses1520);
builder.Services.AddSingleton(webPlaylistStore1516);
builder.Services.AddSingleton(hubCatalog1540);
builder.Services.AddSingleton(scheduleGeneration1529);
builder.Services.AddSingleton(fastPlaylistOverlay1529);
builder.Services.AddSingleton(playoutIntegration1520);
builder.Services.AddSingleton(updates1536);
builder.Services.AddHostedService<RotationProjectWatch1520>();

var app = builder.Build();

// 1.5.32: een planningjob die op de server zelf klaar is moet Playout One ook
// onmiddellijk wakker maken. Dit is onafhankelijk van remote client saves.
planningQueue1516.JobCompleted += job =>
{
    _ = Task.Run(async () =>
    {
        try
        {
            // 1.5.35: een eventueel nieuwere remote fast-playlist overlay blijft bestaan.
            // De serverplanner publiceert alleen zijn geselecteerde playlisturen.
            webPlaylistStore1516.InvalidateProjectCache1529();
            revisionCache.Invalidate();
            var observed = scheduleGeneration1529.ObserveProject(force: true);
            var hub = app.Services.GetRequiredService<IHubContext<PlayoutHub1520>>();
            var payload = new
            {
                stationId = string.IsNullOrWhiteSpace(job.Station) ? "*" : job.Station,
                generation = observed.Generation,
                projectRevision = observed.ProjectRevision,
                reason = "server planning completed",
                planningJobId = job.Id,
                utc = DateTimeOffset.UtcNow
            };
            await hub.Clients.All.SendAsync("ScheduleRevisionChanged", payload);
            await hub.Clients.All.SendAsync("SchedulePublished", payload);
        }
        catch (Exception ex) { app.Logger.LogWarning(ex, "Could not notify Playout One after server planning job {JobId}.", job.Id); }
    });
};

app.UseResponseCompression();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-RotationOne-Server"] = serverVersion1544;
    var localPort = ctx.Connection.LocalPort;
    var apiPath = ctx.Request.Path.StartsWithSegments("/api");
    var webPath = ctx.Request.Path.StartsWithSegments("/web");

    // Houd de API en webomgeving logisch gescheiden, ook al leven ze in hetzelfde serverproces.
    if (localPort == config.WebPort && apiPath)
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    if (localPort == config.Port && webPath)
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    if (localPort == config.WebPort && !config.WebUiEnabled)
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    var integrationPath1520 = ctx.Request.Path.StartsWithSegments("/api/v1") || ctx.Request.Path.StartsWithSegments("/hubs/playout");
    var publicIntegrationHealth1520 = string.Equals(ctx.Request.Path.Value, "/api/v1/health", StringComparison.OrdinalIgnoreCase);
    if (integrationPath1520 && !publicIntegrationHealth1520)
    {
        var auth1537 = AuthorizeIntegration1537(ctx, config);
        if (!auth1537.Authenticated)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { error = "Rotation One integration API key ontbreekt, is ongeldig of is ingetrokken." });
            return;
        }
        if (!auth1537.Authorized)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = $"API-key '{auth1537.KeyName}' heeft geen recht voor '{auth1537.RequiredPermission}'." });
            return;
        }
        // 1.5.43: alleen voor auditlogging; nooit terugsturen als geheim.
        ctx.Items["IntegrationKeyName"] = auth1537.KeyName;
    }
    await next();
});

app.MapGet("/", (HttpContext ctx) =>
{
    if (ctx.Connection.LocalPort == config.WebPort)
        return config.WebUiEnabled ? Results.Content(WebDashboardHtml1510(serverVersion1544), "text/html; charset=utf-8") : Results.NotFound();
    return Results.Content($"Rotation One Server {serverVersion1544} is actief op API-poort {config.Port}.\nWebomgeving: poort {config.WebPort}.\nGebruik /api/v1/health voor status.", "text/plain");
});

// 1.5.32 – native Rotation One <-> Playout One API. TPI/MMD blijven daarnaast beschikbaar.
app.MapGet("/api/v1/health", () => Results.Ok(new { ok = true, product = "Rotation One", version = serverVersion1544, utc = DateTimeOffset.UtcNow, scheduleDays = config.IntegrationScheduleDays }));
app.MapGet("/api/v1/integration/capabilities", (HttpContext ctx) => Results.Ok(new
{
    product = "Rotation One",
    version = serverVersion1544,
    apiVersion = 1,
    apiBaseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}",
    realtimeHub = "/hubs/playout",
    scheduleDaysDefault = Math.Clamp(config.IntegrationScheduleDays, 1, 14),
    supportsRealtimeSignalR = true,
    supportsOfflineScheduleCache = true,
    supportsAssetPrefetch = true,
    supportsPlaybackHeartbeat = true,
    supportsScheduleGeneration = true,
    supportsPlanningPriority = true,
    supportsPlanningAutoRetry = true,
    planningPriorityEndpoint = "/api/v1/planning/priority",
    supportsFastPlaylistLane = true,
    supportsMusicFolders = true,
    supportsMusicSongs = true,
    supportsCharts = true,
    supportsChartEditions = true,
    supportsChartWrite = true,
    supportsCombinedRevisions = true,
    scheduleRevisionEndpoint = "/api/v1/stations/{stationId}/schedule/revision",
    combinedRevisionEndpoint = "/api/v1/stations/{stationId}/revisions",
    musicFoldersEndpoint = "/api/v1/stations/{stationId}/music/folders",
    musicFolderSongsEndpoint = "/api/v1/stations/{stationId}/music/folders/{folderId}/songs",
    musicSongEndpoint = "/api/v1/stations/{stationId}/music/songs/{songId}",
    chartsEndpoint = "/api/v1/stations/{stationId}/charts",
    chartRevisionEndpoint = "/api/v1/stations/{stationId}/charts/revision",
    chartEditionsEndpoint = "/api/v1/stations/{stationId}/charts/{chartId}/editions",
    chartEditionEndpoint = "/api/v1/stations/{stationId}/charts/{chartId}/editions/{editionId}",
    fastPlaylistUpload = "/api/project/playlists-fast-sync",
    stationDiscovery = "/api/v1/stations"
}));
app.MapGet("/api/v1/stations", () => Results.Ok(playoutIntegration1520.Stations().Select(x => new
{
    id = x,
    name = x,
    playoutReady = true,
    scheduleDays = Math.Clamp(config.IntegrationScheduleDays, 1, 14)
})));
app.MapGet("/api/v1/stations/{stationId}/revisions", (string stationId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var domain = hubCatalog1540.GetRevisions(station);
    return Results.Ok(new
    {
        stationId = station,
        schedule = playoutIntegration1520.GetRevisionToken1540(station),
        music = domain.Music,
        charts = domain.Charts,
        project = domain.Project,
        generatedUtc = domain.GeneratedUtc
    });
});
app.MapGet("/api/v1/stations/{stationId}/music/folders", (string stationId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    return Results.Ok(hubCatalog1540.GetMusicFolders(station));
});
app.MapGet("/api/v1/stations/{stationId}/music/folders/{folderId}/songs", (string stationId, string folderId, int? limit) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var result = hubCatalog1540.GetMusicFolderSongs(station, folderId, limit ?? 5000);
    if (result is HubNotFound1540 missing) return Results.NotFound(new { error = missing.Error });
    return Results.Ok(result);
});
app.MapGet("/api/v1/stations/{stationId}/music/songs/{songId:long}", (string stationId, long songId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var result = hubCatalog1540.GetMusicSong(station, songId);
    if (result is HubNotFound1540 missing) return Results.NotFound(new { error = missing.Error });
    return Results.Ok(result);
});
app.MapGet("/api/v1/stations/{stationId}/charts", (string stationId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    return Results.Ok(hubCatalog1540.GetCharts(station));
});
app.MapGet("/api/v1/stations/{stationId}/charts/revision", (string stationId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    return Results.Ok(hubCatalog1540.GetChartRevision(station));
});
app.MapGet("/api/v1/stations/{stationId}/charts/{chartId}/editions", (string stationId, string chartId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var result = hubCatalog1540.GetChartEditions(station, chartId);
    if (result is HubNotFound1540 missing) return Results.NotFound(new { error = missing.Error });
    return Results.Ok(result);
});
app.MapGet("/api/v1/stations/{stationId}/charts/{chartId}/editions/{editionId}", (string stationId, string chartId, string editionId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var result = hubCatalog1540.GetChartEdition(station, chartId, editionId);
    if (result is HubNotFound1540 missing) return Results.NotFound(new { error = missing.Error });
    return Results.Ok(result);
});
app.MapPut("/api/v1/stations/{stationId}/charts/{chartId}/editions/{editionId}", async (HttpContext ctx, string stationId, string chartId, string editionId, HubChartEditionWriteRequest1540 request, IHubContext<PlayoutHub1520> hub) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var keyName = ctx.Items["IntegrationKeyName"]?.ToString() ?? "Integration API";
    var userHint = ctx.Request.Headers["X-VLACORA-User"].FirstOrDefault();
    var editor = string.IsNullOrWhiteSpace(userHint) ? keyName : $"{userHint} via {keyName}";
    var result = await hubCatalog1540.UpdateChartEditionAsync(station, chartId, editionId, request, editor, ctx.RequestAborted);
    if (!result.Ok)
    {
        if (result.HasConflict) return Results.Conflict(new { error = result.Message, revision = result.Revision });
        return Results.Json(new { error = result.Message, revision = result.Revision }, statusCode: result.StatusCode);
    }
    await hub.Clients.All.SendAsync("ChartRevisionChanged", new { stationId = station, chartId, editionId, revision = result.Revision, utc = DateTimeOffset.UtcNow });
    await hub.Clients.All.SendAsync("IntegrationDomainChanged", new { stationId = station, domain = "charts", revision = result.Revision, utc = DateTimeOffset.UtcNow });
    return Results.Ok(new { ok = true, stationId = station, chartId, editionId, revision = result.Revision, entryCount = result.EntryCount, message = result.Message });
});
app.MapGet("/api/v1/stations/{stationId}/playout-config", (HttpContext ctx, string stationId) =>
{
    var station = playoutIntegration1520.Stations().FirstOrDefault(x => x.Equals(stationId, StringComparison.OrdinalIgnoreCase));
    if (string.IsNullOrWhiteSpace(station)) return Results.NotFound(new { error = $"Station '{stationId}' bestaat niet in het actieve Rotation One-project." });
    var baseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
    return Results.Ok(new
    {
        stationId = station,
        stationName = station,
        apiBaseUrl = baseUrl,
        realtimeHub = baseUrl + "/hubs/playout",
        realtimeSignalR = true,
        offlineCacheDays = Math.Clamp(config.IntegrationScheduleDays, 1, 14),
        audioPrefetchRecommendedHours = 12,
        heartbeatSeconds = 10,
        heartbeatTimeoutSeconds = config.PlayoutHeartbeatTimeoutSeconds,
        sourceOfTruth = "Rotation One Server",
        legacyTpiMmdStillSupported = true
    });
});
app.MapGet("/api/v1/stations/{stationId}/schedule", async (HttpContext ctx, string stationId, DateTimeOffset? from, DateTimeOffset? to) =>
{
    // 1.5.43 producer-first: tijdens een actieve/zojuist gequeue-de planning mag een
    // oude Playout One client niet alsnog een dure 7-daagse render afdwingen. De lichte
    // /schedule/revision blijft wel beschikbaar, zodat monitoring en playback gezond blijven.
    if (config.DeferHeavyScheduleReadsDuringPlanning && planningQueue1516.PlanningPriorityActive1541)
    {
        ctx.Response.Headers["Retry-After"] = "10";
        return (IResult)Results.Json(new
        {
            error = "Rotation One planning heeft tijdelijk voorrang. Gebruik /schedule/revision en probeer de zware schedule-read later opnieuw.",
            planningPriority = true,
            currentJobId = planningQueue1516.CurrentJobId,
            retryAfterSeconds = 10,
            utc = DateTimeOffset.UtcNow
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    var f = (from ?? DateTimeOffset.UtcNow.AddHours(-1)).ToUniversalTime();
    var t = (to ?? f.AddDays(Math.Clamp(config.IntegrationScheduleDays, 1, 14))).ToUniversalTime();
    var schedule = await playoutIntegration1520.GetScheduleSerialized1541Async(stationId, f, t, ctx.RequestAborted);
    return Results.Ok(schedule);
});
app.MapGet("/api/v1/stations/{stationId}/schedule/revision", (string stationId) => Results.Ok(playoutIntegration1520.GetRevision(stationId)));
app.MapGet("/api/v1/planning/priority", () => Results.Ok(new
{
    active = planningQueue1516.PlanningPriorityActive1541,
    running = planningQueue1516.IsBusy,
    currentJobId = planningQueue1516.CurrentJobId,
    queued = planningQueue1516.QueuedCount1541,
    retryWait = planningQueue1516.RetryWaitCount1541,
    policy = "producer-first; heavy schedule reads deferred; publish retries; automatic planner retry",
    utc = DateTimeOffset.UtcNow
}));
app.MapGet("/api/v1/stations/{stationId}/schedule/coverage", (string stationId) =>
{
    if (config.DeferHeavyScheduleReadsDuringPlanning && planningQueue1516.PlanningPriorityActive1541)
        return Results.Ok(playoutIntegration1520.GetCoveragePlanningPriority1541(stationId));
    return Results.Ok(playoutIntegration1520.GetCoverage(stationId));
});
app.MapGet("/api/v1/stations/{stationId}/schedule/diagnostics", (string stationId) =>
{
    var revision = playoutIntegration1520.GetRevision(stationId);
    return Results.Ok(new
    {
        stationId, serverVersion = serverVersion1544, projectPath = config.ProjectPath, projectExists = File.Exists(config.ProjectPath),
        projectLength = File.Exists(config.ProjectPath) ? new FileInfo(config.ProjectPath).Length : 0,
        revision, integrationScheduleDays = Math.Clamp(config.IntegrationScheduleDays, 1, 14),
        playoutIntegrationEnabled = config.PlayoutIntegrationEnabled,
        planningPriority = planningQueue1516.PlanningPriorityActive1541,
        planningJobId = planningQueue1516.CurrentJobId,
        queuedPlanningJobs = planningQueue1516.QueuedCount1541,
        retryWaitPlanningJobs = planningQueue1516.RetryWaitCount1541,
        utc = DateTimeOffset.UtcNow
    });
});
app.MapGet("/api/v1/assets/{assetId}", (string assetId) => playoutIntegration1520.GetAsset(assetId) is { } info ? Results.Ok(info) : Results.NotFound());
// 1.5.35: Playout One may ask Rotation One to resolve a logical/original audio path
// against the *current* AllowedAudioRoots. This is deliberately separate from the
// cached schedule so a newly added server audio root is usable immediately.
// 1.5.46: lightweight late-binding resolver for dynamic external items (news, recorded
// shows, DJ files, etc.). The server resolves the *current* configured folder/pattern
// for the exact scheduled item without rendering the complete multi-day schedule.
app.MapGet("/api/v1/stations/{stationId}/external-items/{itemId}/resolve",
    (string stationId, string itemId, DateTimeOffset sourceHourUtc) =>
        Results.Ok(playoutIntegration1520.ResolveExternalItem1545(stationId, itemId, sourceHourUtc)));
app.MapGet("/api/v1/media/resolve", (string path) => Results.Ok(playoutIntegration1520.ResolveMedia1533(path)));
app.MapGet("/api/v1/assets/{assetId}/content", (string assetId) =>
{
    if (!playoutIntegration1520.TryGetAssetPath(assetId, out var path) || !File.Exists(path)) return Results.NotFound();
    return Results.File(path, PlayoutAssetRegistry1520.ContentType(path), enableRangeProcessing: true, lastModified: new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero));
});
app.MapPost("/api/v1/playout/heartbeat", async (PlayoutHeartbeat1520 heartbeat, IHubContext<PlayoutHub1520> hub) =>
{
    playoutStatuses1520.Update(heartbeat);
    await hub.Clients.All.SendAsync("PlayoutStatusChanged", heartbeat);
    return Results.Ok(new { accepted = true, utc = DateTimeOffset.UtcNow });
});
app.MapPost("/api/v1/playout/item-started", (PlayoutPlaybackEvent1520 evt) => { playoutStatuses1520.AddEvent(evt); return Results.Ok(new { accepted = true }); });
app.MapPost("/api/v1/playout/item-finished", (PlayoutPlaybackEvent1520 evt) => { playoutStatuses1520.AddEvent(evt); return Results.Ok(new { accepted = true }); });
app.MapPost("/api/v1/playout/item-failed", async (PlayoutPlaybackEvent1520 evt, IHubContext<PlayoutHub1520> hub) =>
{
    playoutStatuses1520.AddEvent(evt);
    await hub.Clients.All.SendAsync("PlayoutItemFailed", evt);
    return Results.Ok(new { accepted = true });
});
app.MapPost("/api/v1/integration/notify-schedule-changed/{stationId}", async (string stationId, IHubContext<PlayoutHub1520> hub) =>
{
    webPlaylistStore1516.InvalidateProjectCache1529();
    var observed = scheduleGeneration1529.ObserveProject(force: true);
    var payload = new { stationId, generation = observed.Generation, projectRevision = observed.ProjectRevision, reason = "explicit schedule notification", utc = DateTimeOffset.UtcNow };
    await hub.Clients.Group(PlayoutHub1520.Group(stationId)).SendAsync("SchedulePublished", payload);
    await hub.Clients.Group(PlayoutHub1520.Group(stationId)).SendAsync("ForceFullSync", payload);
    return Results.Ok(new { ok = true, generation = observed.Generation, projectRevision = observed.ProjectRevision });
});
app.MapGet("/api/v1/control-center", () => Results.Ok(
    planningQueue1516.PlanningPriorityActive1541
        ? playoutIntegration1520.GetControlCenterPlanningPriority1541()
        : playoutIntegration1520.GetControlCenter()));
app.MapHub<PlayoutHub1520>("/hubs/playout");
app.MapHub<UpdateHub1536>("/hubs/updates");

app.MapPost("/web/api/login", (HttpContext ctx, LoginRequest request) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    var user = users.Authenticate(request.UserName, request.Password);
    if (user is null) return Results.Unauthorized();
    var token = tokens.Create(user.UserName);
    return Results.Ok(new LoginResponse(token, user.UserName, user.DisplayName, user.IsAdministrator, user.Permissions));
});

app.MapGet("/web/api/status", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    var projectExists = File.Exists(config.ProjectPath);
    return Results.Ok(new
    {
        product = "Rotation One Server",
        version = serverVersion1544,
        machine = Environment.MachineName,
        user = user!.DisplayName,
        apiPort = config.Port,
        webPort = config.WebPort,
        projectExists,
        projectFile = Path.GetFileName(config.ProjectPath),
        projectSize = projectExists ? new FileInfo(config.ProjectPath).Length : 0,
        exportRoot = user.IsAdministrator ? config.ExportRoot : "",
        playoutPathRoot = user.IsAdministrator ? config.PlayoutPathRoot : "",
        projectRevision = projectExists ? webPlaylistStore1516.ProjectStamp1529() : "",
        planningBusy = planningQueue1516.IsBusy,
        planningJob = planningQueue1516.CurrentJobId,
        currentPlanningJob = string.IsNullOrWhiteSpace(planningQueue1516.CurrentJobId) ? null : planningQueue1516.Get(planningQueue1516.CurrentJobId),
        recentPlanningJobs = planningQueue1516.List(12),
        activeSessions = tokens.ActiveSessionCount,
        activeUsers = tokens.ActiveUserCount,
        lockInfo = projectLock.GetInfo()
    });
});


// 1.5.38 – updatebeheer in de browser. Alleen administrators mogen publiceren
// of een maintenance-melding uitsturen; alle andere webfuncties blijven ongewijzigd.
app.MapGet("/web/api/updates/status", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    return Results.Ok(updates1536.Overview());
});

app.MapPut("/web/api/updates/publish", async (
    HttpContext ctx,
    string version,
    string? minimumClientVersion,
    bool? mandatory,
    string? releaseNotes,
    string? fileName,
    IHubContext<UpdateHub1536> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    try
    {
        var effectiveName = string.IsNullOrWhiteSpace(fileName) ? $"RotationOne_Update_{version}.exe" : fileName!;
        var release = await updates1536.PublishAsync(
            ctx.Request.Body,
            version,
            minimumClientVersion ?? "0.0.0",
            mandatory ?? false,
            releaseNotes ?? "",
            effectiveName,
            ctx.RequestAborted);
        await hub.Clients.All.SendAsync("UpdateAvailable", new
        {
            type = "UpdateAvailable",
            version = release.Version,
            minimumClientVersion = release.MinimumClientVersion,
            mandatory = release.Mandatory,
            releaseNotes = release.ReleaseNotes,
            publishedUtc = release.PublishedUtc
        }, ctx.RequestAborted);
        return Results.Ok(new { ok = true, release, notified = true });
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapPost("/web/api/updates/announce", async (HttpContext ctx, IHubContext<UpdateHub1536> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    var release = updates1536.CurrentRelease();
    if (release is null) return Results.NotFound(new { error = "Er is geen actieve clientrelease." });
    await hub.Clients.All.SendAsync("UpdateAvailable", new
    {
        type = "UpdateAvailable",
        version = release.Version,
        minimumClientVersion = release.MinimumClientVersion,
        mandatory = release.Mandatory,
        releaseNotes = release.ReleaseNotes,
        publishedUtc = release.PublishedUtc
    }, ctx.RequestAborted);
    return Results.Ok(new { ok = true, notified = true });
});

app.MapPost("/web/api/updates/disable", async (HttpContext ctx, IHubContext<UpdateHub1536> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    if (!updates1536.DisableCurrentRelease()) return Results.NotFound(new { error = "Er is geen release om in te trekken." });
    await hub.Clients.All.SendAsync("UpdateWithdrawn", new { type = "UpdateWithdrawn", utc = DateTimeOffset.UtcNow }, ctx.RequestAborted);
    return Results.Ok(new { ok = true });
});

app.MapPost("/web/api/updates/maintenance", async (HttpContext ctx, ServerMaintenanceRequest1536 request, IHubContext<UpdateHub1536> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    var minutes = Math.Clamp(request.Minutes, 0, 120);
    var restartUtc = DateTimeOffset.UtcNow.AddMinutes(minutes);
    await hub.Clients.All.SendAsync("ServerMaintenance", new
    {
        message = string.IsNullOrWhiteSpace(request.Message) ? "Rotation One Server wordt bijgewerkt. Sla je wijzigingen op." : request.Message.Trim(),
        minutes,
        restartUtc,
        request.MandatoryDisconnect
    }, ctx.RequestAborted);
    return Results.Ok(new { ok = true, restartUtc });
});

app.MapGet("/web/api/control-center", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    return Results.Ok(planningQueue1516.PlanningPriorityActive1541
        ? playoutIntegration1520.GetControlCenterPlanningPriority1541()
        : playoutIntegration1520.GetControlCenter());
});

app.MapGet("/web/api/planning/jobs", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    return Results.Ok(planningQueue1516.List(50));
});

app.MapGet("/web/api/project-state", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var revision = File.Exists(config.ProjectPath) ? webPlaylistStore1516.ProjectStamp1529() : "";
    var current = string.IsNullOrWhiteSpace(planningQueue1516.CurrentJobId)
        ? planningQueue1516.List(50).FirstOrDefault(x => x.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase) || x.Status.Equals("RetryWait", StringComparison.OrdinalIgnoreCase))
        : planningQueue1516.Get(planningQueue1516.CurrentJobId);
    return Results.Ok(new
    {
        revision,
        planningBusy = planningQueue1516.PlanningPriorityActive1541,
        planningPriority = planningQueue1516.PlanningPriorityActive1541,
        currentPlanningJob = current,
        queuedPlanningJobs = planningQueue1516.QueuedCount1541,
        retryWaitPlanningJobs = planningQueue1516.RetryWaitCount1541,
        defaultPlaylistVersions = webPlaylistStore1516.GetPlanningVariants1535(),
        activeSessions = tokens.ActiveSessionCount, activeUsers = tokens.ActiveUserCount, utc = DateTimeOffset.UtcNow
    });
});

app.MapPost("/web/api/planning/jobs", (HttpContext ctx, ServerPlanningJobRequest1516 request) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "TEMPLATES", "RULES & SEPARATION" }, out var user)) return Results.Unauthorized();
    var job = planningQueue1516.Enqueue(request, user!.UserName);
    return Results.Accepted($"/web/api/planning/jobs/{job.Id}", job);
});

// 1.5.35: online advertising refresh always runs on RotationOne.Server.
// The browser never reads a local TPI/audio path: TrafficRoot + AllowedAudioRoots are authoritative.
app.MapPost("/web/api/traffic/refresh", async (HttpContext ctx, WebTrafficRefreshRequest1535 request, IHubContext<PlayoutHub1520> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryArea(ctx, tokens, users, "ADVERTISING", out var user)) return Results.Unauthorized();
    try
    {
        if (string.IsNullOrWhiteSpace(request.Station)) return Results.BadRequest(new { message = "Kies een station." });
        var start = request.StartDate.Date;
        var end = request.EndDate.Date;
        if (end < start) (start, end) = (end, start);
        var folder = Path.Combine(config.TrafficRoot, "Advert", SafePathSegment(request.Station));
        Directory.CreateDirectory(folder);
        string ResolveTrafficAudio1535(string originalPath)
        {
            var resolved = mediaResolver.Resolve(originalPath);
            if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath) || !File.Exists(resolved.ResolvedPath))
                throw new FileNotFoundException(resolved.Detail, originalPath);
            return resolved.ResolvedPath;
        }
        var sync = TrafficSyncService.SyncAdvertisingPeriod(start, end, folder, request.Station, ResolveTrafficAudio1535);
        var result = webPlaylistStore1516.RefreshAdvertising1535(request, sync.Items, sync.Files, sync.Warnings, folder, user!.DisplayName);
        if (!result.Ok) return Results.BadRequest(result);

        fastPlaylistOverlay1529.Clear("web TPI advertising refresh committed");
        webPlaylistStore1516.InvalidateProjectCache1529();
        revisionCache.Invalidate();
        var observed = scheduleGeneration1529.ObserveProject(force: true);
        var payload = new
        {
            stationId = request.Station,
            generation = observed.Generation,
            projectRevision = observed.ProjectRevision,
            reason = "web TPI advertising refresh",
            startDate = start,
            endDate = end,
            blocksReplaced = result.BlocksReplaced,
            spotsInserted = result.SpotsInserted,
            utc = DateTimeOffset.UtcNow
        };
        await hub.Clients.All.SendAsync("SchedulePublished", payload, ctx.RequestAborted);
        await hub.Clients.All.SendAsync("TrafficChanged", payload, ctx.RequestAborted);
        return Results.Ok(result);
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapDelete("/web/api/planning/jobs/{id}", (HttpContext ctx, string id) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "SETTINGS" }, out _)) return Results.Unauthorized();
    return planningQueue1516.Cancel(id) ? Results.Ok(new { ok = true }) : Results.Conflict(new { ok = false });
});

app.MapPost("/web/api/logout", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAuth(ctx, tokens, users, out _, out var token)) return Results.Unauthorized();
    tokens.Remove(token);
    return Results.Ok(new { ok = true });
});

// 1.5.32 Web Client: playlists bekijken/bewerken zonder het volledige .vmp naar de browser te sturen.
app.MapGet("/web/api/playlists/stations", (HttpContext ctx) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "DJ STUDIO", "MIX EDITOR" }, out _)) return Results.Unauthorized();
    try { return Results.Ok(webPlaylistStore1516.GetStations()); }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

// 1.5.32 – volledige templatebewerking vanuit de browser.
app.MapGet("/web/api/templates", (HttpContext ctx, string? station) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryArea(ctx, tokens, users, "TEMPLATES", out _)) return Results.Unauthorized();
    try { return Results.Ok(webPlaylistStore1516.GetTemplates(station)); }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapPut("/web/api/templates", async (HttpContext ctx, WebTemplateSaveRequest1522 request, IHubContext<PlayoutHub1520> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryArea(ctx, tokens, users, "TEMPLATES", out var user)) return Results.Unauthorized();
    try
    {
        var result = webPlaylistStore1516.SaveTemplate(request, user!.DisplayName);
        if (result.HasConflict) return Results.Conflict(result);
        if (!result.Ok) return Results.BadRequest(result);
        revisionCache.Invalidate();
        await hub.Clients.All.SendAsync("StationConfigurationChanged", new { stationId = "*", reason = "Template saved online", utc = DateTimeOffset.UtcNow });
        return Results.Ok(result);
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

// 1.5.32 – complete dagen of een willekeurige continue periode verwijderen.
app.MapPost("/web/api/playlists/delete-range", async (HttpContext ctx, WebPlaylistDeleteRangeRequest1522 request, IHubContext<PlayoutHub1520> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryArea(ctx, tokens, users, "PLAYLISTS", out var user)) return Results.Unauthorized();
    try
    {
        var result = webPlaylistStore1516.DeleteRange(request, user!.DisplayName);
        if (result.HasConflict) return Results.Conflict(result);
        if (!result.Ok) return Results.BadRequest(result);
        if (result.RemovedHours > 0)
        {
            fastPlaylistOverlay1529.Clear("web playlist range delete committed");
            webPlaylistStore1516.InvalidateProjectCache1529();
            revisionCache.Invalidate();
            var observed = scheduleGeneration1529.ObserveProject(force: true);
            var payload = new { stationId = request.Station, generation = observed.Generation, projectRevision = observed.ProjectRevision, reason = "Playlist period deleted online", utc = DateTimeOffset.UtcNow };
            await hub.Clients.All.SendAsync("ScheduleItemDeleted", payload, ctx.RequestAborted);
            await hub.Clients.All.SendAsync("SchedulePublished", payload, ctx.RequestAborted);
            await hub.Clients.All.SendAsync("ForceFullSync", payload, ctx.RequestAborted);
        }
        return Results.Ok(result);
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapPost("/web/api/playout/force-sync", async (HttpContext ctx, ForcePlayoutSyncRequest1522 request, IHubContext<PlayoutHub1520> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "SETTINGS" }, out var user)) return Results.Unauthorized();
    var station = string.IsNullOrWhiteSpace(request.StationId) ? "*" : request.StationId.Trim();
    var observed = scheduleGeneration1529.ObserveProject(force: true);
    var payload = new { stationId = station, generation = observed.Generation, projectRevision = observed.ProjectRevision, reason = $"Forced by {user!.DisplayName}", utc = DateTimeOffset.UtcNow };
    if (station == "*") await hub.Clients.All.SendAsync("ForceFullSync", payload);
    else await hub.Clients.Group(PlayoutHub1520.Group(station)).SendAsync("ForceFullSync", payload);
    return Results.Ok(new { ok = true, stationId = station, sentUtc = DateTimeOffset.UtcNow, message = station == "*" ? "Volledige sync naar alle verbonden Playout One-zenders gevraagd." : $"Volledige sync naar {station} gevraagd." });
});

app.MapGet("/web/api/playlists/hour", (HttpContext ctx, string station, DateTime date, int hour) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "DJ STUDIO", "MIX EDITOR" }, out _)) return Results.Unauthorized();
    try { return Results.Ok(webPlaylistStore1516.GetHour(station, date, hour)); }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

// 1.5.32: stream serveraudio naar de browser voor de volledige Web Mix / Segue Editor.
// De browser ziet nooit het fysieke C:\-pad; bereikbaarheid en padvertaling blijven serververantwoordelijkheid.
app.MapGet("/web/api/playlists/audio", (HttpContext ctx, string station, DateTime date, int hour, int index) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "MIX EDITOR", "PLAYLISTS", "DJ STUDIO" }, out _)) return Results.Unauthorized();
    try
    {
        var stored = webPlaylistStore1516.GetAudioPath(station, date, hour, index);
        if (string.IsNullOrWhiteSpace(stored)) return Results.NotFound(new { message = "Geen audiobestand bij dit playlistitem." });
        var resolved = mediaResolver.Resolve(stored);
        if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath) || !File.Exists(resolved.ResolvedPath))
            return Results.NotFound(new { message = resolved.Detail, status = resolved.Status });
        return Results.File(resolved.ResolvedPath, ContentTypeForAudio1519(resolved.ResolvedPath), enableRangeProcessing: true);
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapGet("/web/api/library/search", (HttpContext ctx, string? q, string? type, int? limit) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "DATABASE", "DJ STUDIO" }, out _)) return Results.Unauthorized();
    try { return Results.Ok(webPlaylistStore1516.SearchLibrary(q ?? "", type, limit ?? 40)); }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapPost("/web/api/playlists/edit", async (HttpContext ctx, WebPlaylistEditRequest1516 request, IHubContext<PlayoutHub1520> hub) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryArea(ctx, tokens, users, "PLAYLISTS", out var user)) return Results.Unauthorized();
    if (string.Equals(request.Action, "mix", StringComparison.OrdinalIgnoreCase)
        && !user!.IsAdministrator && !user.Permissions.Contains("MIX EDITOR", StringComparer.OrdinalIgnoreCase))
        return Results.Json(new { ok = false, message = "Geen recht voor de Web Mix Editor." }, statusCode: StatusCodes.Status403Forbidden);
    try
    {
        var result = webPlaylistStore1516.Edit(request, user!.DisplayName);
        if (result.HasConflict) return Results.Conflict(result);
        if (!result.Ok) return Results.BadRequest(result);
        fastPlaylistOverlay1529.Clear("web playlist edit committed");
        webPlaylistStore1516.InvalidateProjectCache1529();
        revisionCache.Invalidate();
        var observed = scheduleGeneration1529.ObserveProject(force: true);
        var eventName = string.Equals(request.Action, "mix", StringComparison.OrdinalIgnoreCase) ? "MixpointsChanged"
            : string.Equals(request.Action, "delete", StringComparison.OrdinalIgnoreCase) ? "ScheduleItemDeleted" : "ScheduleItemChanged";
        var payload = new { stationId = request.Station, generation = observed.Generation, projectRevision = observed.ProjectRevision, reason = "web playlist " + request.Action, utc = DateTimeOffset.UtcNow };
        await hub.Clients.All.SendAsync(eventName, payload, ctx.RequestAborted);
        await hub.Clients.All.SendAsync("SchedulePublished", payload, ctx.RequestAborted);
        return Results.Ok(result);
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapGet("/web/api/playlists/history", (HttpContext ctx, string station, DateTime date, int hour, int? limit) =>
{
    if (!config.WebUiEnabled || ctx.Connection.LocalPort != config.WebPort) return Results.NotFound();
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "DJ STUDIO" }, out _)) return Results.Unauthorized();
    try { return Results.Ok(webPlaylistStore1516.History(station, date, hour, limit ?? 25)); }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapGet("/api/health", () => Results.Ok(new
{
    ok = true,
    product = "Rotation One Server",
    version = serverVersion1544,
    machine = Environment.MachineName,
    port = config.Port,
    webPort = config.WebPort,
    webUiEnabled = config.WebUiEnabled,
    playoutPathRoot = config.PlayoutPathRoot,
    projectConfigured = !string.IsNullOrWhiteSpace(config.ProjectPath),
    projectExists = File.Exists(config.ProjectPath),
    projectPath = config.ProjectPath,
    audioRoots = config.AllowedAudioRoots?.Count ?? 0,
    audioPathMappings = config.AudioPathMappings?.Count(x => x.Enabled) ?? 0,
    fileNameRecoveryEnabled = config.FileNameRecoveryEnabled,
    uploadAudioRoot = config.UploadAudioRoot,
    trafficRoot = config.TrafficRoot,
    exportRoot = config.ExportRoot,
    maxUploadBytes = config.MaxUploadBytes,
    serverMairListDatabasePath = config.ServerMairListDatabasePath,
    serverMairListDatabaseExists = !string.IsNullOrWhiteSpace(config.ServerMairListDatabasePath) && File.Exists(config.ServerMairListDatabasePath),
    useOriginalMairListPathsDirectly = config.UseOriginalMairListPathsDirectly,
    lockInfo = projectLock.GetInfo(),
    clientUpdatesEnabled = config.ClientUpdatesEnabled,
    updateRoot = config.UpdateRoot,
    activeClientRelease = updates1536.CurrentRelease()?.Version ?? ""
}));

app.MapPost("/api/auth/login", (LoginRequest request) =>
{
    var user = users.Authenticate(request.UserName, request.Password);
    if (user is null) return Results.Unauthorized();
    var token = tokens.Create(user.UserName);
    return Results.Ok(new LoginResponse(token, user.UserName, user.DisplayName, user.IsAdministrator, user.Permissions));
});

app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    tokens.Remove(token);
    projectLock.Release(user!.UserName, token);
    return Results.Ok(new { ok = true });
});

// 1.5.32: alle zware planning loopt als serverjob. Remote clients en web sturen alleen opdrachten;
// RotationOne.Server start de verborgen Server Client worker op dezelfde Windows Server.
app.MapPost("/api/planning/jobs", (HttpContext ctx, ServerPlanningJobRequest1516 request) =>
{
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "TEMPLATES", "RULES & SEPARATION" }, out var user)) return Results.Unauthorized();
    var job = planningQueue1516.Enqueue(request, user!.UserName);
    return Results.Accepted($"/api/planning/jobs/{job.Id}", job);
});

app.MapGet("/api/planning/jobs", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    return Results.Ok(planningQueue1516.List());
});

app.MapGet("/api/project/state", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var revision = File.Exists(config.ProjectPath) ? webPlaylistStore1516.ProjectStamp1529() : "";
    var current = string.IsNullOrWhiteSpace(planningQueue1516.CurrentJobId) ? null : planningQueue1516.Get(planningQueue1516.CurrentJobId);
    return Results.Ok(new { revision, planningBusy = current is not null, currentPlanningJob = current, defaultPlaylistVersions = webPlaylistStore1516.GetPlanningVariants1535(), activeSessions = tokens.ActiveSessionCount, activeUsers = tokens.ActiveUserCount, utc = DateTimeOffset.UtcNow });
});

app.MapGet("/api/planning/jobs/{id}", (HttpContext ctx, string id) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var job = planningQueue1516.Get(id);
    return job is null ? Results.NotFound() : Results.Ok(job);
});

app.MapGet("/api/planning/jobs/{id}/refresh", (HttpContext ctx, string id) =>
{
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "DJ STUDIO" }, out _)) return Results.Unauthorized();
    var job = planningQueue1516.Get(id);
    if (job is null) return Results.NotFound();
    if (!job.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase))
        return Results.Conflict(new { ok = false, message = "Planningjob is nog niet klaar." });
    try { return Results.Ok(webPlaylistStore1516.GetPlanningRefresh(job)); }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapDelete("/api/planning/jobs/{id}", (HttpContext ctx, string id) =>
{
    if (!TryAreaEither(ctx, tokens, users, new[] { "PLAYLISTS", "SETTINGS" }, out _)) return Results.Unauthorized();
    return planningQueue1516.Cancel(id) ? Results.Ok(new { ok = true }) : Results.Conflict(new { ok = false, message = "Job is niet annuleerbaar of bestaat niet." });
});

app.MapGet("/api/project/info", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var exists = File.Exists(config.ProjectPath);
    return Results.Ok(new
    {
        exists,
        fileName = Path.GetFileName(config.ProjectPath),
        revision = exists ? revisionCache.Get(config.ProjectPath) : "",
        lastWriteUtc = exists ? File.GetLastWriteTimeUtc(config.ProjectPath) : (DateTime?)null,
        length = exists ? new FileInfo(config.ProjectPath).Length : 0,
        projectStamp = exists ? webPlaylistStore1516.ProjectStamp1529() : "",
        planningBusy = planningQueue1516.IsBusy,
        currentPlanningJob = string.IsNullOrWhiteSpace(planningQueue1516.CurrentJobId) ? null : planningQueue1516.Get(planningQueue1516.CurrentJobId),
        lockInfo = projectLock.GetInfo()
    });
});

app.MapPost("/api/project/lock/acquire", (HttpContext ctx, LockRequest request) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    var result = projectLock.Acquire(user!.UserName, token, request.ClientName ?? "Onbekende client");
    return Results.Ok(result);
});

app.MapPost("/api/project/lock/heartbeat", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    var ok = projectLock.Heartbeat(user!.UserName, token);
    return ok ? Results.Ok(projectLock.GetInfo()) : Results.Conflict(projectLock.GetInfo());
});

app.MapPost("/api/project/lock/release", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    projectLock.Release(user!.UserName, token);
    return Results.Ok(projectLock.GetInfo());
});

app.MapGet("/api/project/download", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    if (!File.Exists(config.ProjectPath)) return Results.NotFound(new { message = "Het centrale .vmp-project bestaat nog niet. Stel ProjectPath in serverconfig.json in of kopieer daar eerst een project naartoe." });
    var revision = revisionCache.Get(config.ProjectPath);
    ctx.Response.Headers["ETag"] = $"\"{revision}\"";
    ctx.Response.Headers["X-RotationOne-Revision"] = revision;
    return Results.File(config.ProjectPath, "application/json", Path.GetFileName(config.ProjectPath), enableRangeProcessing: false);
});

app.MapPut("/api/project/upload", async (HttpContext ctx, IHubContext<PlayoutHub1520> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    if (!projectLock.IsOwner(user!.UserName, token)) return Results.Conflict(new { message = "Deze client heeft geen schrijflock. Een andere Rotation One-client bewerkt het project." });

    var suppliedRevision = ctx.Request.Headers["X-RotationOne-Base-Revision"].FirstOrDefault() ?? "";
    var currentRevision = File.Exists(config.ProjectPath) ? revisionCache.Get(config.ProjectPath) : "";
    if (!string.IsNullOrWhiteSpace(currentRevision) && !string.IsNullOrWhiteSpace(suppliedRevision) && !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(currentRevision), Encoding.ASCII.GetBytes(suppliedRevision)))
        return Results.Conflict(new { message = "Het centrale project is intussen gewijzigd. Download eerst de nieuwste versie.", currentRevision });

    // 1.5.32: géén verborgen 256 MB-grens meer. Dezelfde MaxUploadBytes-configuratie
    // geldt nu voor Kestrel én voor de projectendpoint. De body wordt begrensd gestreamd
    // naar disk zodat de server de upload niet volledig in RAM hoeft te bufferen.
    if (ctx.Request.ContentLength.HasValue && ctx.Request.ContentLength.Value > config.MaxUploadBytes)
        return Results.Json(new { message = $"Projectbestand is groter dan de ingestelde serverlimiet van {config.MaxUploadBytes / 1024d / 1024d:0.0} MB.", maxUploadBytes = config.MaxUploadBytes }, statusCode: StatusCodes.Status413PayloadTooLarge);

    var temp = config.ProjectPath + ".upload.tmp";
    TryDelete(temp);
    var write = await CopyRequestBodyToFileAsync(ctx, temp, config.MaxUploadBytes);
    if (!write.Ok)
    {
        TryDelete(temp);
        var tooLarge = write.Message.Contains("groter", StringComparison.OrdinalIgnoreCase) || write.Message.Contains("limiet", StringComparison.OrdinalIgnoreCase);
        return Results.Json(new { message = write.Message, maxUploadBytes = config.MaxUploadBytes }, statusCode: tooLarge ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status400BadRequest);
    }

    ProjectValidationProbe1528? uploadedProbe1529 = null;
    try
    {
        // 1.5.32: valideer rechtstreeks vanaf FileStream ZONDER een volledige JsonDocument-DOM
        // van honderden MB in RAM op te bouwen. Onbekende secties worden syntactisch gelezen
        // en overgeslagen; SaveFormatVersion bewijst dat dit een Rotation One-project is.
        await using var validationStream = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan);
        uploadedProbe1529 = await JsonSerializer.DeserializeAsync<ProjectValidationProbe1528>(validationStream, cancellationToken: ctx.RequestAborted);
        if (uploadedProbe1529 is null || string.IsNullOrWhiteSpace(uploadedProbe1529.SaveFormatVersion))
            throw new InvalidDataException("SaveFormatVersion ontbreekt in het geüploade Rotation One-project.");
    }
    catch (Exception ex)
    {
        TryDelete(temp);
        return Results.BadRequest(new { message = "Upload is geen geldig Rotation One JSON-project.", detail = ex.Message });
    }

    var safety1529 = ValidateProjectReplacementSafety1529(config.ProjectPath, temp);
    if (!safety1529.Ok)
    {
        TryDelete(temp);
        return Results.Conflict(new { message = safety1529.Message, currentSongs = safety1529.CurrentSongs, newSongs = safety1529.NewSongs, currentStations = safety1529.CurrentStations, newStations = safety1529.NewStations });
    }

    // 1.5.35: de relatief trage upload/validatie gebeurt buiten de mutatiegate. Alleen de
    // definitieve commit is atomair met webedits en planner snapshot/publish. Controleer de
    // base revision NA het wachten opnieuw: een client mag nooit een nieuwere webwijziging
    // overschrijven omdat zijn upload eerder gestart is.
    bool fullProjectOwnsSchedule1529;
    await webPlaylistStore1516.MutationGate1534.WaitAsync(ctx.RequestAborted);
    try
    {
        revisionCache.Invalidate();
        var latestRevision1534 = File.Exists(config.ProjectPath) ? revisionCache.Get(config.ProjectPath) : "";
        if (!string.IsNullOrWhiteSpace(latestRevision1534) && !string.IsNullOrWhiteSpace(suppliedRevision)
            && !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(latestRevision1534), Encoding.ASCII.GetBytes(suppliedRevision)))
        {
            TryDelete(temp);
            return Results.Conflict(new { message = "Het centrale project is tijdens deze upload gewijzigd. Download eerst de nieuwste versie; jouw oudere project is NIET opgeslagen.", currentRevision = latestRevision1534 });
        }

        if (File.Exists(config.ProjectPath)) CreateBackup(config, config.ProjectPath);
        File.Move(temp, config.ProjectPath, true);
        // Een tragere volledige save mag een NIEUWERE playlist-fast-sync niet terugdraaien.
        // Alleen een .vmp met SavedUtc >= overlay.SavedUtc neemt de planning weer over.
        fullProjectOwnsSchedule1529 = fastPlaylistOverlay1529.ClearIfFullProjectAtLeast(uploadedProbe1529?.SavedUtc ?? default, "full project upload committed");
        webPlaylistStore1516.InvalidateProjectCache1529();
        revisionCache.Invalidate();
    }
    finally { webPlaylistStore1516.MutationGate1534.Release(); }

    var scheduleChange1529 = scheduleGeneration1529.ObserveProject(force: true);
    projectLock.Heartbeat(user.UserName, token);
    var revision = revisionCache.Get(config.ProjectPath);
    var schedulePayload1529 = new { stationId = "*", generation = scheduleChange1529.Generation, projectRevision = scheduleChange1529.ProjectRevision, reason = "remote project upload", utc = DateTimeOffset.UtcNow };
    await hub.Clients.All.SendAsync("SchedulePublished", schedulePayload1529, ctx.RequestAborted);
    await hub.Clients.All.SendAsync("ForceFullSync", schedulePayload1529, ctx.RequestAborted);
    return Results.Ok(new { ok = true, revision, scheduleGeneration = scheduleChange1529.Generation, playoutNotified = true, savedUtc = DateTime.UtcNow, fullProjectOwnsSchedule = fullProjectOwnsSchedule1529, fastPlaylistOverlayActive = fastPlaylistOverlay1529.IsActive });
});

// 1.5.32 – Fast Sync transport. Het projectformaat blijft exact hetzelfde .vmp JSON;
// alleen de HTTP-body is gzip. De server decomprimeert begrensd naar een tempbestand,
// valideert, maakt een backup en vervangt daarna atomair het centrale project.
app.MapPut("/api/project/upload-gzip", async (HttpContext ctx, IHubContext<PlayoutHub1520> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    if (!projectLock.IsOwner(user!.UserName, token)) return Results.Conflict(new { message = "Deze client heeft geen schrijflock. Een andere Rotation One-client bewerkt het project." });

    var suppliedRevision = ctx.Request.Headers["X-RotationOne-Base-Revision"].FirstOrDefault() ?? "";
    var currentRevision = File.Exists(config.ProjectPath) ? revisionCache.Get(config.ProjectPath) : "";
    if (!string.IsNullOrWhiteSpace(currentRevision) && !string.IsNullOrWhiteSpace(suppliedRevision)
        && !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(currentRevision), Encoding.ASCII.GetBytes(suppliedRevision)))
        return Results.Conflict(new { message = "Het centrale project is intussen gewijzigd. Download eerst de nieuwste versie.", currentRevision });

    if (long.TryParse(ctx.Request.Headers["X-RotationOne-Uncompressed-Length"].FirstOrDefault(), out var advertisedLength)
        && advertisedLength > config.MaxUploadBytes)
        return Results.Json(new { message = $"Projectbestand is groter dan de ingestelde serverlimiet van {config.MaxUploadBytes / 1024d / 1024d:0.0} MB.", maxUploadBytes = config.MaxUploadBytes }, statusCode: StatusCodes.Status413PayloadTooLarge);

    var temp = config.ProjectPath + ".fastsync.tmp";
    TryDelete(temp);
    try
    {
        await using var gzip = new GZipStream(ctx.Request.Body, CompressionMode.Decompress, leaveOpen: true);
        await using var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = new byte[1024 * 256];
        long written = 0;
        while (true)
        {
            var read = await gzip.ReadAsync(buffer.AsMemory(0, buffer.Length), ctx.RequestAborted);
            if (read <= 0) break;
            written += read;
            if (written > config.MaxUploadBytes)
                throw new ProjectTooLarge1529Exception($"Uitgepakt project is groter dan MaxUploadBytes ({config.MaxUploadBytes / 1024d / 1024d:0.0} MB).");
            await output.WriteAsync(buffer.AsMemory(0, read), ctx.RequestAborted);
        }
        await output.FlushAsync(ctx.RequestAborted);
        output.Flush(true);
    }
    catch (ProjectTooLarge1529Exception ex)
    {
        TryDelete(temp);
        return Results.Json(new { message = ex.Message, maxUploadBytes = config.MaxUploadBytes }, statusCode: StatusCodes.Status413PayloadTooLarge);
    }
    catch (Exception ex)
    {
        TryDelete(temp);
        return Results.BadRequest(new { message = "Fast Sync-pakket kon niet worden uitgepakt.", detail = ex.Message });
    }

    if (!File.Exists(temp) || new FileInfo(temp).Length <= 2)
    {
        TryDelete(temp);
        return Results.BadRequest(new { message = "Fast Sync leverde geen geldig projectbestand op." });
    }

    ProjectValidationProbe1528? fastSyncProbe1529 = null;
    try
    {
        await using var validationStream = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256, FileOptions.Asynchronous | FileOptions.SequentialScan);
        fastSyncProbe1529 = await JsonSerializer.DeserializeAsync<ProjectValidationProbe1528>(validationStream, cancellationToken: ctx.RequestAborted);
        if (fastSyncProbe1529 is null || string.IsNullOrWhiteSpace(fastSyncProbe1529.SaveFormatVersion))
            throw new InvalidDataException("SaveFormatVersion ontbreekt in het Fast Sync-project.");
    }
    catch (Exception ex)
    {
        TryDelete(temp);
        return Results.BadRequest(new { message = "Fast Sync bevat geen geldig Rotation One JSON-project.", detail = ex.Message });
    }

    // Bescherm tegen de regressie waarbij een lege clientstate een goed centraal .vmp overschreef.
    var safety = ValidateProjectReplacementSafety1529(config.ProjectPath, temp);
    if (!safety.Ok)
    {
        TryDelete(temp);
        return Results.Conflict(new
        {
            message = safety.Message,
            currentSongs = safety.CurrentSongs,
            newSongs = safety.NewSongs,
            currentStations = safety.CurrentStations,
            newStations = safety.NewStations
        });
    }

    bool fullFastSyncOwnsSchedule1529;
    await webPlaylistStore1516.MutationGate1534.WaitAsync(ctx.RequestAborted);
    try
    {
        revisionCache.Invalidate();
        var latestRevision1534 = File.Exists(config.ProjectPath) ? revisionCache.Get(config.ProjectPath) : "";
        if (!string.IsNullOrWhiteSpace(latestRevision1534) && !string.IsNullOrWhiteSpace(suppliedRevision)
            && !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(latestRevision1534), Encoding.ASCII.GetBytes(suppliedRevision)))
        {
            TryDelete(temp);
            return Results.Conflict(new { message = "Het centrale project is tijdens Fast Sync gewijzigd. Download eerst de nieuwste versie; jouw oudere project is NIET opgeslagen.", currentRevision = latestRevision1534 });
        }

        if (File.Exists(config.ProjectPath)) CreateBackup(config, config.ProjectPath);
        File.Move(temp, config.ProjectPath, true);
        fullFastSyncOwnsSchedule1529 = fastPlaylistOverlay1529.ClearIfFullProjectAtLeast(fastSyncProbe1529?.SavedUtc ?? default, "full fast-sync project committed");
        webPlaylistStore1516.InvalidateProjectCache1529();
        revisionCache.Invalidate();
    }
    finally { webPlaylistStore1516.MutationGate1534.Release(); }

    var scheduleChange1529 = scheduleGeneration1529.ObserveProject(force: true);
    projectLock.Heartbeat(user.UserName, token);
    var revision = revisionCache.Get(config.ProjectPath);
    var schedulePayload1529 = new { stationId = "*", generation = scheduleChange1529.Generation, projectRevision = scheduleChange1529.ProjectRevision, reason = "remote fast sync", utc = DateTimeOffset.UtcNow };
    await hub.Clients.All.SendAsync("SchedulePublished", schedulePayload1529, ctx.RequestAborted);
    await hub.Clients.All.SendAsync("ForceFullSync", schedulePayload1529, ctx.RequestAborted);
    return Results.Ok(new { ok = true, fastSync = true, revision, scheduleGeneration = scheduleChange1529.Generation, playoutNotified = true, savedUtc = DateTime.UtcNow, fullProjectOwnsSchedule = fullFastSyncOwnsSchedule1529, fastPlaylistOverlayActive = fastPlaylistOverlay1529.IsActive });
});

// 1.5.32 – FAST PLAYLIST LANE. De client stuurt alleen PlannedPlaylists gzip (~1-2 MB
// bij een groot project). Deze overlay is onmiddellijk zichtbaar via /api/v1/.../schedule;
// de volledige .vmp-save mag daarna rustig op de achtergrond volgen.
app.MapPut("/api/project/playlists-fast-sync", async (HttpContext ctx, IHubContext<PlayoutHub1520> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out var token)) return Results.Unauthorized();
    if (!projectLock.IsOwner(user!.UserName, token)) return Results.Conflict(new { message = "Deze client heeft geen schrijflock. Een andere Rotation One-client bewerkt het project." });

    // De payload is veel kleiner dan een volledig project, maar blijft begrensd tegen fouten.
    const long maxCompressedBytes1529 = 64L * 1024L * 1024L;
    if (ctx.Request.ContentLength.HasValue && ctx.Request.ContentLength.Value > maxCompressedBytes1529)
        return Results.Json(new { message = "Playlist fast-sync pakket is onverwacht groot." }, statusCode: StatusCodes.Status413PayloadTooLarge);

    FastPlaylistSnapshot1529? snapshot;
    try
    {
        await using var gzip = new GZipStream(ctx.Request.Body, CompressionMode.Decompress, leaveOpen: true);
        snapshot = await JsonSerializer.DeserializeAsync<FastPlaylistSnapshot1529>(gzip,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, ctx.RequestAborted);
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = "Playlist fast-sync kon niet worden gelezen.", detail = ex.Message });
    }

    if (snapshot is null) return Results.BadRequest(new { message = "Playlist fast-sync is leeg." });
    snapshot.PlannedPlaylists ??= [];
    var stationCount = snapshot.PlannedPlaylists.Count(x => !string.IsNullOrWhiteSpace(x.Station));
    var hourCount = snapshot.PlannedPlaylists.Sum(x => x.Days?.Sum(d => d.Hours?.Count ?? 0) ?? 0);
    var itemCount = snapshot.PlannedPlaylists.Sum(x => x.Days?.Sum(d => d.Hours?.Sum(h => h.Items?.Count ?? 0) ?? 0) ?? 0);
    if (stationCount > 500 || hourCount > 24 * 366 * 50 || itemCount > 1_000_000)
        return Results.BadRequest(new { message = "Playlist fast-sync bevat onrealistische aantallen en is voor veiligheid geweigerd.", stationCount, hourCount, itemCount });

    var applied = fastPlaylistOverlay1529.Apply(snapshot);
    var observed = scheduleGeneration1529.ObserveProject(force: true);
    projectLock.Heartbeat(user.UserName, token);
    var payload = new
    {
        stationId = "*", generation = observed.Generation, projectRevision = observed.ProjectRevision,
        fastPlaylistRevision = applied.Revision, savedUtc = applied.SavedUtc,
        stationCount = applied.StationCount, hourCount = applied.HourCount, itemCount = applied.ItemCount,
        reason = "remote playlist fast sync", utc = DateTimeOffset.UtcNow
    };
    // Broadcast naar ALL: iedere Playout-instance controleert vervolgens alleen zijn eigen
    // stationrevision. Dit is robuust, ook als een stationmapping net gewijzigd werd.
    await hub.Clients.All.SendAsync("PlaylistFastSyncApplied", payload, ctx.RequestAborted);
    await hub.Clients.All.SendAsync("ScheduleRevisionChanged", payload, ctx.RequestAborted);
    await hub.Clients.All.SendAsync("SchedulePublished", payload, ctx.RequestAborted);
    return Results.Ok(new { ok = true, generation = observed.Generation, projectRevision = observed.ProjectRevision, applied.Revision, applied.SavedUtc, applied.StationCount, applied.HourCount, applied.ItemCount });
});

app.MapGet("/api/media/config", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    return Results.Ok(new
    {
        allowedAudioRoots = config.AllowedAudioRoots ?? [],
        pathMappings = config.AudioPathMappings ?? [],
        fileNameRecoveryEnabled = config.FileNameRecoveryEnabled
    });
});

app.MapPut("/api/media/config", async (HttpContext ctx, MediaConfigRequest1506 request) =>
{
    if (!TryServerSettingsManager(ctx, tokens, users, out _)) return Results.Unauthorized();

    var roots = (request.AllowedAudioRoots ?? [])
        .Select(x => NormalizeFullPath(x))
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    var mappings = (request.PathMappings ?? [])
        .Where(x => x is not null && !string.IsNullOrWhiteSpace(x.SourceRoot) && !string.IsNullOrWhiteSpace(x.ServerRoot))
        .Select(x => new ServerAudioPathMappingConfig1506
        {
            Enabled = x.Enabled,
            SourceRoot = x.SourceRoot.Trim().Trim('"'),
            ServerRoot = NormalizeFullPath(x.ServerRoot),
            Description = x.Description?.Trim() ?? ""
        })
        .Where(x => !string.IsNullOrWhiteSpace(x.ServerRoot))
        .ToList();

    foreach (var mappedRoot in mappings.Where(x => x.Enabled).Select(x => x.ServerRoot))
        if (!roots.Contains(mappedRoot, StringComparer.OrdinalIgnoreCase)) roots.Add(mappedRoot);

    if (roots.Count == 0)
        return Results.BadRequest(new { message = "Stel minstens één server-audiomap in." });

    config.AllowedAudioRoots = roots;
    config.AudioPathMappings = mappings;
    config.FileNameRecoveryEnabled = request.FileNameRecoveryEnabled;
    config.Save(configPath);
    mediaResolver.ReloadConfiguration();
    playoutIntegration1520.InvalidateMediaConfiguration1533("server media configuration saved");
    await Task.CompletedTask;
    return Results.Ok(new { ok = true, allowedAudioRoots = roots, mappings = mappings.Count });
});

app.MapPost("/api/media/index/rebuild", (HttpContext ctx) =>
{
    if (!TryServerSettingsManager(ctx, tokens, users, out _)) return Results.Unauthorized();
    var result = mediaResolver.RebuildIndex();
    playoutIntegration1520.InvalidateMediaConfiguration1533("server media index rebuilt");
    return Results.Ok(result);
});

app.MapPost("/api/media/check", (HttpContext ctx, MediaCheckRequest1506 request) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var paths = (request.Paths ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Take(50000).ToList();
    if (request.RebuildIndex) mediaResolver.RebuildIndex();
    var results = paths.Select(mediaResolver.Resolve).ToList();
    return Results.Ok(new
    {
        total = results.Count,
        found = results.Count(x => x.Found),
        exact = results.Count(x => x.Status == "Exact"),
        mapped = results.Count(x => x.Status == "Mapped"),
        rootRelative = results.Count(x => x.Status == "RootRelative"),
        suffixRecovered = results.Count(x => x.Status == "SuffixRecovered"),
        extensionRecovered = results.Count(x => x.Status == "ExtensionRecovered"),
        recovered = results.Count(x => x.Status == "Recovered"),
        ambiguous = results.Count(x => x.Status == "Ambiguous"),
        missing = results.Count(x => !x.Found && x.Status != "Ambiguous"),
        results
    });
});

app.MapGet("/api/audio", (HttpContext ctx, string path) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var resolved = mediaResolver.Resolve(path);
    if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath))
        return Results.NotFound(new { message = resolved.Detail, status = resolved.Status, originalPath = path });

    var full = resolved.ResolvedPath;
    var ext = Path.GetExtension(full).ToLowerInvariant();
    var mime = ext switch
    {
        ".mp3" => "audio/mpeg",
        ".wav" => "audio/wav",
        ".flac" => "audio/flac",
        ".m4a" => "audio/mp4",
        ".aac" => "audio/aac",
        ".ogg" => "audio/ogg",
        ".wma" => "audio/x-ms-wma",
        _ => "application/octet-stream"
    };
    ctx.Response.Headers["X-RotationOne-Audio-LastWriteUtc"] = File.GetLastWriteTimeUtc(full).Ticks.ToString();
    ctx.Response.Headers["X-RotationOne-Audio-Resolved-Path"] = Uri.EscapeDataString(full);
    return Results.File(full, mime, enableRangeProcessing: true);
});

app.MapGet("/api/audio/info", (HttpContext ctx, string path) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var resolved = mediaResolver.Resolve(path);
    if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath)) return Results.NotFound(new { message = resolved.Detail, status = resolved.Status });
    var info = new FileInfo(resolved.ResolvedPath);
    return Results.Ok(new
    {
        exists = true,
        info.Length,
        lastWriteUtcTicks = info.LastWriteTimeUtc.Ticks,
        extension = info.Extension,
        resolvedPath = resolved.ResolvedPath,
        resolutionStatus = resolved.Status
    });
});


app.MapGet("/api/database", (HttpContext ctx, string path) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var full = NormalizeFullPath(path);
    if (string.IsNullOrWhiteSpace(full) || !File.Exists(full)) return Results.NotFound(new { message = "mAirList-database bestaat niet op de server." });
    if (!IsAllowedDatabasePath(config, full)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    ctx.Response.Headers["X-RotationOne-Database-LastWriteUtc"] = File.GetLastWriteTimeUtc(full).Ticks.ToString();
    return Results.File(full, "application/octet-stream", enableRangeProcessing: false);
});

app.MapGet("/api/database/info", (HttpContext ctx, string path) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var full = NormalizeFullPath(path);
    if (string.IsNullOrWhiteSpace(full) || !File.Exists(full)) return Results.NotFound();
    if (!IsAllowedDatabasePath(config, full)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    var info = new FileInfo(full);
    return Results.Ok(new { exists = true, info.Length, lastWriteUtcTicks = info.LastWriteTimeUtc.Ticks });
});


app.MapGet("/api/storage/info", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    return Results.Ok(new
    {
        uploadAudioRoot = config.UploadAudioRoot,
        trafficRoot = config.TrafficRoot,
        exportRoot = config.ExportRoot,
        playoutPathRoot = config.PlayoutPathRoot,
        playoutPathMappings = config.PlayoutPathMappings ?? [],
        apiPort = config.Port,
        webPort = config.WebPort,
        maxUploadBytes = config.MaxUploadBytes,
        serverMairListDatabasePath = config.ServerMairListDatabasePath,
        serverMairListReadOnly = config.ServerMairListReadOnly,
        useOriginalMairListPathsDirectly = config.UseOriginalMairListPathsDirectly
    });
});

app.MapPost("/api/upload/audio", async (HttpContext ctx, string fileName, string? subfolder) =>
{
    if (!TryArea(ctx, tokens, users, "DATABASE", out _)) return Results.Unauthorized();
    var safeName = SafeFileName(fileName);
    var ext = Path.GetExtension(safeName);
    if (!IsAudioExtension(ext)) return Results.BadRequest(new { message = "Dit bestandstype is niet toegestaan als audio." });
    var relativeFolder = SafeRelativePath(subfolder ?? "Uploads");
    var folder = CombineInsideRoot(config.UploadAudioRoot, relativeFolder);
    if (string.IsNullOrWhiteSpace(folder)) return Results.BadRequest(new { message = "Ongeldige uploadmap." });
    Directory.CreateDirectory(folder);
    var destination = EnsureUniqueDestination(Path.Combine(folder, safeName));
    var write = await CopyRequestBodyToFileAsync(ctx, destination, config.MaxUploadBytes);
    if (!write.Ok) { TryDelete(destination); return Results.BadRequest(new { message = write.Message }); }
    mediaResolver.ReloadConfiguration();
    return Results.Ok(new { ok = true, serverPath = destination, length = new FileInfo(destination).Length });
});

app.MapPost("/api/media/sidecar", async (HttpContext ctx, string audioPath) =>
{
    if (!TryAreaEither(ctx, tokens, users, ["DATABASE", "MIX EDITOR", "PLAYLISTS"], out _)) return Results.Unauthorized();
    var resolved = mediaResolver.Resolve(audioPath);
    if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath)) return Results.NotFound(new { message = "Audiobestand is niet op de server gevonden." });
    var destination = resolved.ResolvedPath + ".mmd";
    var write = await CopyRequestBodyToFileAsync(ctx, destination, Math.Min(config.MaxUploadBytes, 16L * 1024L * 1024L));
    if (!write.Ok) { TryDelete(destination); return Results.BadRequest(new { message = write.Message }); }
    return Results.Ok(new { ok = true, serverPath = destination });
});

app.MapPost("/api/traffic/refresh", async (HttpContext ctx, WebTrafficRefreshRequest1535 request, IHubContext<PlayoutHub1520> hub) =>
{
    if (!TryArea(ctx, tokens, users, "ADVERTISING", out var user)) return Results.Unauthorized();
    try
    {
        if (string.IsNullOrWhiteSpace(request.Station)) return Results.BadRequest(new { message = "Kies een station." });
        var start = request.StartDate.Date;
        var end = request.EndDate.Date;
        if (end < start) (start, end) = (end, start);
        var folder = Path.Combine(config.TrafficRoot, "Advert", SafePathSegment(request.Station));
        Directory.CreateDirectory(folder);
        string ResolveTrafficAudio1535(string originalPath)
        {
            var resolved = mediaResolver.Resolve(originalPath);
            if (!resolved.Found || string.IsNullOrWhiteSpace(resolved.ResolvedPath) || !File.Exists(resolved.ResolvedPath))
                throw new FileNotFoundException(resolved.Detail, originalPath);
            return resolved.ResolvedPath;
        }
        var sync = TrafficSyncService.SyncAdvertisingPeriod(start, end, folder, request.Station, ResolveTrafficAudio1535);
        var result = webPlaylistStore1516.RefreshAdvertising1535(request, sync.Items, sync.Files, sync.Warnings, folder, user!.DisplayName);
        if (!result.Ok) return Results.BadRequest(result);
        fastPlaylistOverlay1529.Clear("API TPI advertising refresh committed");
        webPlaylistStore1516.InvalidateProjectCache1529();
        revisionCache.Invalidate();
        var observed = scheduleGeneration1529.ObserveProject(force: true);
        var payload = new { stationId = request.Station, generation = observed.Generation, projectRevision = observed.ProjectRevision, reason = "API TPI advertising refresh", startDate = start, endDate = end, utc = DateTimeOffset.UtcNow };
        await hub.Clients.All.SendAsync("SchedulePublished", payload, ctx.RequestAborted);
        await hub.Clients.All.SendAsync("TrafficChanged", payload, ctx.RequestAborted);
        return Results.Ok(result);
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapPost("/api/traffic/upload", async (HttpContext ctx, string station, string kind, string fileName) =>
{
    if (!TryArea(ctx, tokens, users, "ADVERTISING", out _)) return Results.Unauthorized();
    var safeKind = NormalizeTrafficKind(kind);
    if (safeKind is null) return Results.BadRequest(new { message = "kind moet Advert of Regional zijn." });
    var safeStation = SafePathSegment(station);
    var safeName = SafeFileName(fileName);
    if (!Path.GetExtension(safeName).Equals(".tpi", StringComparison.OrdinalIgnoreCase)) return Results.BadRequest(new { message = "Alleen .tpi-bestanden zijn toegestaan." });
    var folder = Path.Combine(config.TrafficRoot, safeKind, safeStation);
    Directory.CreateDirectory(folder);
    var destination = Path.Combine(folder, safeName);
    var write = await CopyRequestBodyToFileAsync(ctx, destination, Math.Min(config.MaxUploadBytes, 128L * 1024L * 1024L));
    if (!write.Ok) { TryDelete(destination); return Results.BadRequest(new { message = write.Message }); }
    return Results.Ok(new { ok = true, serverPath = destination, fileName = safeName });
});

app.MapGet("/api/traffic/list", (HttpContext ctx, string station, string kind) =>
{
    if (!TryArea(ctx, tokens, users, "ADVERTISING", out _)) return Results.Unauthorized();
    var safeKind = NormalizeTrafficKind(kind);
    if (safeKind is null) return Results.BadRequest(new { message = "kind moet Advert of Regional zijn." });
    var folder = Path.Combine(config.TrafficRoot, safeKind, SafePathSegment(station));
    if (!Directory.Exists(folder)) return Results.Ok(Array.Empty<object>());
    var rows = Directory.EnumerateFiles(folder, "*.tpi", SearchOption.TopDirectoryOnly)
        .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
        .Select(x => new { name = Path.GetFileName(x), length = new FileInfo(x).Length, lastWriteUtc = File.GetLastWriteTimeUtc(x) })
        .ToArray();
    return Results.Ok(rows);
});

app.MapGet("/api/traffic/file", (HttpContext ctx, string station, string kind, string fileName) =>
{
    if (!TryArea(ctx, tokens, users, "ADVERTISING", out _)) return Results.Unauthorized();
    var safeKind = NormalizeTrafficKind(kind);
    if (safeKind is null) return Results.BadRequest(new { message = "kind moet Advert of Regional zijn." });
    var full = Path.Combine(config.TrafficRoot, safeKind, SafePathSegment(station), SafeFileName(fileName));
    if (!File.Exists(full)) return Results.NotFound();
    return Results.File(full, "text/plain", Path.GetFileName(full), enableRangeProcessing: false);
});

app.MapPost("/api/export/upload", async (HttpContext ctx, string relativePath) =>
{
    if (!TryArea(ctx, tokens, users, "PLAYLISTS", out _)) return Results.Unauthorized();
    var safeRelative = SafeRelativePath(relativePath);
    if (string.IsNullOrWhiteSpace(safeRelative)) return Results.BadRequest(new { message = "Ongeldig relatief exportpad." });
    var destination = CombineInsideRoot(config.ExportRoot, safeRelative);
    if (string.IsNullOrWhiteSpace(destination)) return Results.BadRequest(new { message = "Exportpad valt buiten de server-exportmap." });
    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
    var write = await CopyRequestBodyToFileAsync(ctx, destination, config.MaxUploadBytes);
    if (!write.Ok) { TryDelete(destination); return Results.BadRequest(new { message = write.Message }); }
    return Results.Ok(new { ok = true, serverPath = destination, relativePath = safeRelative });
});

app.MapGet("/api/export/list", (HttpContext ctx, string? prefix) =>
{
    if (!TryArea(ctx, tokens, users, "PLAYLISTS", out _)) return Results.Unauthorized();
    var safePrefix = SafeRelativePath(prefix ?? "");
    var folder = string.IsNullOrWhiteSpace(safePrefix) ? config.ExportRoot : CombineInsideRoot(config.ExportRoot, safePrefix);
    if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return Results.Ok(Array.Empty<object>());
    var rows = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Take(5000)
        .Select(x => new { relativePath = Path.GetRelativePath(config.ExportRoot, x), length = new FileInfo(x).Length, lastWriteUtc = File.GetLastWriteTimeUtc(x) })
        .ToArray();
    return Results.Ok(rows);
});


// 1.5.38 – centrale clientupdates. Elke ingelogde client meldt versie/pc en ontvangt
// zowel een directe statuscheck als realtime UpdateAvailable via SignalR.
app.MapGet("/api/updates/current", (HttpContext ctx, string? clientVersion, string? machine, string? clientKind) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    return Results.Ok(updates1536.Status(clientVersion, machine, clientKind));
});

app.MapPost("/api/updates/clients/heartbeat", (HttpContext ctx, ClientUpdateHeartbeat1536 heartbeat) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    return Results.Ok(updates1536.RegisterClient(user!.UserName, heartbeat));
});

app.MapGet("/api/updates/package/{version}", (HttpContext ctx, string version) =>
{
    if (!TryAuth(ctx, tokens, users, out _, out _)) return Results.Unauthorized();
    var release = updates1536.CurrentRelease();
    if (release is null || !release.Enabled || !string.Equals(release.Version, version, StringComparison.OrdinalIgnoreCase))
        return Results.NotFound(new { error = "Deze updateversie is niet meer actief." });
    var path = updates1536.PackagePath(release);
    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        return Results.NotFound(new { error = "Het updatepakket staat niet op de server." });
    ctx.Response.Headers["X-RotationOne-Update-SHA256"] = release.Sha256;
    ctx.Response.Headers["X-RotationOne-Update-Version"] = release.Version;
    return Results.File(path, "application/octet-stream", release.PackageFileName, enableRangeProcessing: true);
});

app.MapGet("/api/admin/updates/status", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    return Results.Ok(updates1536.Overview());
});

app.MapGet("/api/admin/updates/clients", (HttpContext ctx) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    return Results.Ok(updates1536.Clients());
});

// Raw EXE upload: gemakkelijk vanuit de releasebuilder/PowerShell zonder multipart-afhankelijkheden.
app.MapPut("/api/admin/updates/publish", async (
    HttpContext ctx,
    string version,
    string? minimumClientVersion,
    bool? mandatory,
    string? releaseNotes,
    string? fileName,
    IHubContext<UpdateHub1536> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    try
    {
        var effectiveName = string.IsNullOrWhiteSpace(fileName) ? $"RotationOne_Update_{version}.exe" : fileName!;
        var release = await updates1536.PublishAsync(
            ctx.Request.Body,
            version,
            minimumClientVersion ?? "0.0.0",
            mandatory ?? false,
            releaseNotes ?? "",
            effectiveName,
            ctx.RequestAborted);
        var payload = new
        {
            type = "UpdateAvailable",
            version = release.Version,
            minimumClientVersion = release.MinimumClientVersion,
            mandatory = release.Mandatory,
            releaseNotes = release.ReleaseNotes,
            publishedUtc = release.PublishedUtc
        };
        await hub.Clients.All.SendAsync("UpdateAvailable", payload, ctx.RequestAborted);
        return Results.Ok(new { ok = true, release, notified = true });
    }
    catch (Exception ex) { return Results.Problem(ex.Message); }
});

app.MapPost("/api/admin/updates/announce", async (HttpContext ctx, IHubContext<UpdateHub1536> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    var release = updates1536.CurrentRelease();
    if (release is null) return Results.NotFound(new { error = "Er is geen actieve clientrelease." });
    await hub.Clients.All.SendAsync("UpdateAvailable", new
    {
        type = "UpdateAvailable",
        version = release.Version,
        minimumClientVersion = release.MinimumClientVersion,
        mandatory = release.Mandatory,
        releaseNotes = release.ReleaseNotes,
        publishedUtc = release.PublishedUtc
    }, ctx.RequestAborted);
    return Results.Ok(new { ok = true, notified = true, release.Version });
});

app.MapPost("/api/admin/updates/disable", async (HttpContext ctx, IHubContext<UpdateHub1536> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    if (!updates1536.DisableCurrentRelease()) return Results.NotFound(new { error = "Er is geen release om in te trekken." });
    await hub.Clients.All.SendAsync("UpdateWithdrawn", new { type = "UpdateWithdrawn", utc = DateTimeOffset.UtcNow }, ctx.RequestAborted);
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/admin/updates/maintenance", async (HttpContext ctx, ServerMaintenanceRequest1536 request, IHubContext<UpdateHub1536> hub) =>
{
    if (!TryAuth(ctx, tokens, users, out var user, out _)) return Results.Unauthorized();
    if (user?.IsAdministrator != true) return Results.Forbid();
    var minutes = Math.Clamp(request.Minutes, 0, 120);
    var restartUtc = DateTimeOffset.UtcNow.AddMinutes(minutes);
    await hub.Clients.All.SendAsync("ServerMaintenance", new
    {
        message = string.IsNullOrWhiteSpace(request.Message) ? "Rotation One Server wordt bijgewerkt. Sla je wijzigingen op." : request.Message.Trim(),
        minutes,
        restartUtc,
        request.MandatoryDisconnect
    }, ctx.RequestAborted);
    return Results.Ok(new { ok = true, restartUtc });
});

app.MapGet("/api/admin/users", (HttpContext ctx) =>
{
    if (!TryUserManager(ctx, tokens, users, out _)) return Results.Unauthorized();
    return Results.Ok(users.GetPublicUsers());
});

app.MapPost("/api/admin/users", (HttpContext ctx, CreateUserRequest request) =>
{
    if (!TryUserManager(ctx, tokens, users, out _)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(request.UserName)) return Results.BadRequest(new { message = "Gebruikersnaam ontbreekt." });
    var result = users.Upsert(request);
    if (!result.Ok) return Results.BadRequest(new { message = result.Message });
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/admin/users/import-hashes", (HttpContext ctx, List<ImportHashedUserRequest1507>? request) =>
{
    if (!TryAuth(ctx, tokens, users, out var admin, out _) || admin is null || !admin.IsAdministrator) return Results.Unauthorized();
    var result = users.ImportHashed(request ?? []);
    return Results.Ok(new { ok = true, imported = result.Imported, skipped = result.Skipped, invalid = result.Invalid });
});

app.MapDelete("/api/admin/users/{userName}", (HttpContext ctx, string userName) =>
{
    if (!TryUserManager(ctx, tokens, users, out var admin)) return Results.Unauthorized();
    if (admin!.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase)) return Results.BadRequest(new { message = "Je kunt de actieve administrator niet zelf verwijderen." });
    if (!users.Delete(userName)) return Results.NotFound(new { message = "Gebruiker niet gevonden." });
    return Results.Ok(new { ok = true });
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine("============================================================");
    Console.WriteLine($" ROTATION ONE SERVER {serverVersion1544}");
    Console.WriteLine($" API/client:  http://{config.BindAddress}:{config.Port}");
    Console.WriteLine($" Webomgeving: http://{config.BindAddress}:{config.WebPort}");
    Console.WriteLine($" Project:     {config.ProjectPath}");
    Console.WriteLine($" Data:        {config.DataFolder}");
    Console.WriteLine($" Audio roots: {(config.AllowedAudioRoots ?? []).Count}");
    Console.WriteLine($" Padmappings: {(config.AudioPathMappings ?? []).Count(x => x.Enabled)}");
    Console.WriteLine($" Bestandsnaamherstel: {(config.FileNameRecoveryEnabled ? "aan" : "uit")}");
    Console.WriteLine($" Audio uploads: {config.UploadAudioRoot}");
    Console.WriteLine($" Traffic/TPI:    {config.TrafficRoot}");
    Console.WriteLine($" Export fysiek:  {config.ExportRoot}");
    Console.WriteLine($" Playout paden:  {config.PlayoutPathRoot}");
    Console.WriteLine(" Eerste login indien users.json nieuw is: admin / admin");
    Console.WriteLine("============================================================");
});

app.Lifetime.ApplicationStopping.Register(() => planningQueue1516.Dispose());
app.Run();

static bool TryAuth(HttpContext ctx, TokenStore tokens, ServerUserStore users, out ServerUser? user, out string token)
{
    user = null;
    token = "";
    var header = ctx.Request.Headers["Authorization"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return false;
    token = header[7..].Trim();
    var userName = tokens.Resolve(token);
    if (string.IsNullOrWhiteSpace(userName)) return false;
    user = users.FindEnabled(userName);
    return user is not null;
}

static bool TryUserManager(HttpContext ctx, TokenStore tokens, ServerUserStore users, out ServerUser? user)
{
    var ok = TryAuth(ctx, tokens, users, out user, out _);
    return ok && (user!.IsAdministrator || user.Permissions.Contains("GEBRUIKERS", StringComparer.OrdinalIgnoreCase));
}

static bool TryServerSettingsManager(HttpContext ctx, TokenStore tokens, ServerUserStore users, out ServerUser? user)
{
    var ok = TryAuth(ctx, tokens, users, out user, out _);
    return ok && (user!.IsAdministrator
        || user.Permissions.Contains("SETTINGS", StringComparer.OrdinalIgnoreCase)
        || user.Permissions.Contains("GEBRUIKERS", StringComparer.OrdinalIgnoreCase));
}


static bool TryArea(HttpContext ctx, TokenStore tokens, ServerUserStore users, string area, out ServerUser? user)
{
    var ok = TryAuth(ctx, tokens, users, out user, out _);
    return ok && (user!.IsAdministrator || user.Permissions.Contains(area, StringComparer.OrdinalIgnoreCase));
}

static bool TryAreaEither(HttpContext ctx, TokenStore tokens, ServerUserStore users, IEnumerable<string> areas, out ServerUser? user)
{
    var ok = TryAuth(ctx, tokens, users, out user, out _);
    var authenticatedUser = user;
    if (!ok || authenticatedUser is null) return false;
    return authenticatedUser.IsAdministrator
        || areas.Any(a => authenticatedUser.Permissions.Contains(a, StringComparer.OrdinalIgnoreCase));
}

static bool IsAudioExtension(string? extension)
{
    var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma" };
    return !string.IsNullOrWhiteSpace(extension) && allowed.Contains(extension);
}

static string SafeFileName(string? raw)
{
    var name = Path.GetFileName((raw ?? "file").Trim().Trim('"'));
    foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
    return string.IsNullOrWhiteSpace(name) ? "file" : name;
}

static string SafePathSegment(string? raw)
{
    var value = (raw ?? "Station").Trim();
    foreach (var c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
    value = value.Replace("..", "_").Trim('.', ' ');
    return string.IsNullOrWhiteSpace(value) ? "Station" : value;
}

static string SafeRelativePath(string? raw)
{
    var value = (raw ?? "").Trim().Trim('"').Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
    if (string.IsNullOrWhiteSpace(value)) return "";
    var parts = value.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => x != "." && x != "..")
        .Select(SafePathSegment)
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .ToArray();
    return parts.Length == 0 ? "" : Path.Combine(parts);
}

static string CombineInsideRoot(string root, string relative)
{
    try
    {
        var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var target = Path.GetFullPath(Path.Combine(rootFull, relative));
        if (!target.Equals(rootFull, StringComparison.OrdinalIgnoreCase) && !target.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return "";
        return target;
    }
    catch { return ""; }
}

static string EnsureUniqueDestination(string path)
{
    if (!File.Exists(path)) return path;
    var folder = Path.GetDirectoryName(path)!;
    var stem = Path.GetFileNameWithoutExtension(path);
    var ext = Path.GetExtension(path);
    var n = 2;
    string next;
    do next = Path.Combine(folder, $"{stem} ({n++}){ext}"); while (File.Exists(next));
    return next;
}

static async Task<(bool Ok, string Message)> CopyRequestBodyToFileAsync(HttpContext ctx, string destination, long maxBytes)
{
    try
    {
        if (ctx.Request.ContentLength.HasValue && ctx.Request.ContentLength.Value > maxBytes) return (false, $"Bestand is groter dan de serverlimiet van {maxBytes} bytes.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temp = destination + ".uploading";
        TryDelete(temp);
        long total = 0;
        var buffer = new byte[1024 * 256];
        await using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true))
        {
            while (true)
            {
                var read = await ctx.Request.Body.ReadAsync(buffer.AsMemory(0, buffer.Length), ctx.RequestAborted);
                if (read <= 0) break;
                total += read;
                if (total > maxBytes) { TryDelete(temp); return (false, "Upload is groter dan de ingestelde serverlimiet."); }
                await output.WriteAsync(buffer.AsMemory(0, read), ctx.RequestAborted);
            }
            await output.FlushAsync(ctx.RequestAborted);
        }
        if (total <= 0) { TryDelete(temp); return (false, "Upload bevat geen gegevens."); }
        File.Move(temp, destination, true);
        return (true, "");
    }
    catch (Exception ex) { return (false, ex.Message); }
}

static string? NormalizeTrafficKind(string? kind)
{
    if (string.Equals(kind, "Advert", StringComparison.OrdinalIgnoreCase) || string.Equals(kind, "Advertising", StringComparison.OrdinalIgnoreCase)) return "Advert";
    if (string.Equals(kind, "Regional", StringComparison.OrdinalIgnoreCase) || string.Equals(kind, "Regional playout", StringComparison.OrdinalIgnoreCase)) return "Regional";
    return null;
}

static ProjectReplacementSafety1529 ValidateProjectReplacementSafety1529(string currentPath, string newPath)
{
    var current = ReadProjectSafetyCounts1529(currentPath);
    var incoming = ReadProjectSafetyCounts1529(newPath);

    // Oude projecten zonder cachetellers blijven ondersteund. De blokkade is alleen actief
    // wanneer beide snapshots betrouwbare tellers bevatten.
    if (current.Songs > 100 && incoming.Songs >= 0)
    {
        if (incoming.Songs == 0)
            return new(false, $"VEILIGHEIDSSTOP: het centrale project bevat {current.Songs:N0} songs maar de nieuwe remote save 0. Het bestaande .vmp is NIET overschreven.", current.Songs, incoming.Songs, current.Stations, incoming.Stations);
        if (incoming.Songs < current.Songs * 0.20)
            return new(false, $"VEILIGHEIDSSTOP: de remote save zou het aantal songs verlagen van {current.Songs:N0} naar {incoming.Songs:N0}. Gebruik de Server Client voor een bewuste grote database-reset.", current.Songs, incoming.Songs, current.Stations, incoming.Stations);
    }
    if (current.Stations > 0 && incoming.Stations == 0)
        return new(false, $"VEILIGHEIDSSTOP: het centrale project bevat {current.Stations} zender(s), maar de nieuwe remote save geen enkele. Het bestaande .vmp is NIET overschreven.", current.Songs, incoming.Songs, current.Stations, incoming.Stations);

    return new(true, "OK", current.Songs, incoming.Songs, current.Stations, incoming.Stations);
}

static ProjectSafetyCounts1529 ReadProjectSafetyCounts1529(string path)
{
    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return new(-1, -1);
    try
    {
        // Settings staat voor de grote Songs-array in alle Rotation One 1.x SaveModels.
        // Maximaal 128 KB lezen is dus genoeg en vermijdt een extra parse van 200-300 MB.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var length = (int)Math.Min(128 * 1024, stream.Length);
        var buffer = new byte[length];
        var read = stream.Read(buffer, 0, buffer.Length);
        var text = Encoding.UTF8.GetString(buffer, 0, read);
        return new(ExtractProjectCount1529(text, "DatabaseCacheSongCount"), ExtractProjectCount1529(text, "DatabaseCacheStationCount"));
    }
    catch { return new(-1, -1); }
}

static int ExtractProjectCount1529(string text, string property)
{
    var key = "\"" + property + "\":";
    var p = text.IndexOf(key, StringComparison.OrdinalIgnoreCase);
    if (p < 0) return -1;
    p += key.Length;
    while (p < text.Length && char.IsWhiteSpace(text[p])) p++;
    var start = p;
    while (p < text.Length && char.IsDigit(text[p])) p++;
    return p > start && int.TryParse(text[start..p], out var value) ? value : -1;
}

static void CreateBackup(ServerConfig config, string projectPath)
{
    Directory.CreateDirectory(config.BackupFolder);
    var name = Path.GetFileNameWithoutExtension(projectPath);
    var backup = Path.Combine(config.BackupFolder, $"{name}_{DateTime.Now:yyyyMMdd_HHmmss}.vmp");
    File.Copy(projectPath, backup, true);
    foreach (var old in Directory.EnumerateFiles(config.BackupFolder, $"{name}_*.vmp").OrderByDescending(File.GetLastWriteTimeUtc).Skip(40))
        TryDelete(old);
}

static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }

static string NormalizeFullPath(string path)
{
    try { return Path.GetFullPath(path.Trim().Trim('"')); } catch { return ""; }
}

static bool IsAllowedAudioPath(ServerConfig config, string fullPath)
{
    var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma" };
    if (!extensions.Contains(Path.GetExtension(fullPath))) return false;
    foreach (var rootRaw in config.AllowedAudioRoots ?? [])
    {
        var root = NormalizeFullPath(rootRaw).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(root)) continue;
        if (fullPath.Equals(root, StringComparison.OrdinalIgnoreCase) || fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true;
    }
    return false;
}


static IntegrationAuthorizationResult1537 AuthorizeIntegration1537(HttpContext ctx, ServerConfig config)
{
    if (!config.PlayoutIntegrationEnabled)
        return new(false, false, "", "integration-disabled");

    var requiredPermission = RequiredIntegrationPermission1537(ctx);
    if (ctx.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote) && config.IntegrationAllowLoopbackWithoutKey)
        return new(true, true, "localhost", requiredPermission);

    var supplied = ctx.Request.Headers["X-RotationOne-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(supplied) && ctx.Request.Headers["Authorization"].FirstOrDefault() is { } auth && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) supplied = auth[7..].Trim();
    if (string.IsNullOrWhiteSpace(supplied)) supplied = ctx.Request.Query["access_token"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(supplied)) return new(false, false, "", requiredPermission);

    foreach (var key in config.IntegrationApiKeys ?? [])
    {
        if (!key.Enabled || string.IsNullOrWhiteSpace(key.Key) || !SecureSecretEquals1537(supplied, key.Key)) continue;
        return new(true, key.Allows(requiredPermission), string.IsNullOrWhiteSpace(key.Name) ? key.Id : key.Name, requiredPermission);
    }
    return new(false, false, "", requiredPermission);
}

static string RequiredIntegrationPermission1537(HttpContext ctx)
{
    var path = ctx.Request.Path.Value ?? "";
    if (ctx.Request.Path.StartsWithSegments("/hubs/playout")) return "Realtime";
    if (HttpMethods.IsGet(ctx.Request.Method))
    {
        if (path.Contains("/schedule", StringComparison.OrdinalIgnoreCase)) return "ReadSchedules";
        if (path.Contains("/music/", StringComparison.OrdinalIgnoreCase)) return "ReadMusic";
        if (path.Contains("/charts", StringComparison.OrdinalIgnoreCase)) return "ReadCharts";
        if (path.Contains("/assets", StringComparison.OrdinalIgnoreCase) || path.Contains("/media/", StringComparison.OrdinalIgnoreCase)) return "ReadMedia";
        if (path.Contains("/stations", StringComparison.OrdinalIgnoreCase)) return "ReadStations";
        return "ReadStatus";
    }
    if (path.Contains("/charts", StringComparison.OrdinalIgnoreCase)) return "WriteCharts";
    if (path.Contains("/playout/", StringComparison.OrdinalIgnoreCase)) return "WritePlayoutStatus";
    return "WriteSchedules";
}

static bool SecureSecretEquals1537(string supplied, string configured)
{
    var a = Encoding.UTF8.GetBytes(supplied);
    var b = Encoding.UTF8.GetBytes(configured);
    return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
}

static string ContentTypeForAudio1519(string path) => Path.GetExtension(path).ToLowerInvariant() switch
{
    ".mp3" => "audio/mpeg",
    ".wav" => "audio/wav",
    ".flac" => "audio/flac",
    ".m4a" => "audio/mp4",
    ".aac" => "audio/aac",
    ".ogg" => "audio/ogg",
    ".wma" => "audio/x-ms-wma",
    _ => "application/octet-stream"
};

static bool IsAllowedDatabasePath(ServerConfig config, string fullPath)
{
    if (!Path.GetExtension(fullPath).Equals(".mldb", StringComparison.OrdinalIgnoreCase)) return false;
    foreach (var rootRaw in config.AllowedDatabaseRoots ?? [])
    {
        var root = NormalizeFullPath(rootRaw).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(root)) continue;
        if (fullPath.Equals(root, StringComparison.OrdinalIgnoreCase) || fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true;
    }
    return false;
}

static string WebDashboardHtml1510(string version1544)
{
    var htmlPath = Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html");
    if (!File.Exists(htmlPath))
        htmlPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "index.html");
    return File.ReadAllText(htmlPath).Replace("__ROTATION_ONE_VERSION__", version1544);
}

readonly record struct IntegrationAuthorizationResult1537(bool Authenticated, bool Authorized, string KeyName, string RequiredPermission);

sealed class ProjectRevisionCache1510
{
    readonly object _sync = new();
    string _path = "";
    long _length = -1;
    DateTime _lastWriteUtc = DateTime.MinValue;
    string _hash = "";

    public void Invalidate()
    {
        lock (_sync)
        {
            _path = "";
            _length = -1;
            _lastWriteUtc = DateTime.MinValue;
            _hash = "";
        }
    }

    public string Get(string path)
    {
        var info = new FileInfo(path);
        lock (_sync)
        {
            if (string.Equals(_path, info.FullName, StringComparison.OrdinalIgnoreCase)
                && _length == info.Length && _lastWriteUtc == info.LastWriteTimeUtc && !string.IsNullOrWhiteSpace(_hash))
                return _hash;
            using var sha = SHA256.Create();
            using var stream = File.Open(info.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            _hash = Convert.ToHexString(sha.ComputeHash(stream));
            _path = info.FullName; _length = info.Length; _lastWriteUtc = info.LastWriteTimeUtc;
            return _hash;
        }
    }
}

readonly record struct ProjectSafetyCounts1529(int Songs, int Stations);
readonly record struct ProjectReplacementSafety1529(bool Ok, string Message, int CurrentSongs, int NewSongs, int CurrentStations, int NewStations);
sealed class ProjectTooLarge1529Exception : IOException { public ProjectTooLarge1529Exception(string message) : base(message) { } }

sealed class ProjectValidationProbe1528
{
    public string SaveFormatVersion { get; set; } = "";
    public DateTime SavedUtc { get; set; }
}

sealed class DirectAudioRootProject1528
{
    public List<DirectAudioRootSong1528> Songs { get; set; } = [];
}

sealed class DirectAudioRootSong1528
{
    public string FileName { get; set; } = "";
    public string ServerFileName { get; set; } = "";
}

sealed class ServerConfig
{
    public int Port { get; set; } = 5500;
    public int WebPort { get; set; } = 5501;
    public bool WebUiEnabled { get; set; } = true;
    public string BindAddress { get; set; } = "0.0.0.0";
    public string ProjectPath { get; set; } = @"C:\Rotation One\Data\RotationOneProject.vmp";
    public string DataFolder { get; set; } = @"C:\Rotation One\ServerData";
    public string BackupFolder { get; set; } = @"C:\Rotation One\ServerData\Backups";
    public List<string> AllowedAudioRoots { get; set; } = [@"C:\Rotation One\Music"];
    public List<ServerAudioPathMappingConfig1506> AudioPathMappings { get; set; } = [];
    public bool FileNameRecoveryEnabled { get; set; } = true;
    public List<string> AllowedDatabaseRoots { get; set; } = [@"C:\Rotation One\Data"];
    // 1.5.32 – lokale instellingen van de fysieke server-pc. Omdat mAirList op dezelfde
    // server kan draaien, mag Rotation One rechtstreeks dezelfde .mldb en audiobestanden gebruiken.
    public string ServerMairListDatabasePath { get; set; } = "";
    public bool ServerMairListReadOnly { get; set; } = true;
    public bool UseOriginalMairListPathsDirectly { get; set; } = true;
    public int LockTimeoutSeconds { get; set; } = 600;
    public int TokenLifetimeHours { get; set; } = 12;
    public string UploadAudioRoot { get; set; } = @"C:\Rotation One\Music\Uploads";
    public string TrafficRoot { get; set; } = @"C:\Rotation One\Traffic";
    public string ExportRoot { get; set; } = @"C:\Rotation One\Export";
    // Fysieke ExportRoot en het pad dat Playout One in TPI/M3U moet zien zijn bewust gescheiden.
    public string PlayoutPathRoot { get; set; } = @"C:\Rotation One\Export";
    public List<PlayoutPathMappingConfig1510> PlayoutPathMappings { get; set; } = [];
    public long MaxUploadBytes { get; set; } = 2L * 1024L * 1024L * 1024L;
    // 1.5.38 – meerdere afzonderlijke integration API keys met eigen rechten.
    public bool PlayoutIntegrationEnabled { get; set; } = true;
    public bool IntegrationAllowLoopbackWithoutKey { get; set; } = true;
    // Alleen nog voor migratie uit <= 1.5.36. Na EnsureStorageDefaults wordt dit veld leeggemaakt.
    public string IntegrationApiKey { get; set; } = "";
    public List<IntegrationApiKeyConfig1537> IntegrationApiKeys { get; set; } = [];
    public int IntegrationScheduleDays { get; set; } = 7;
    // 1.5.43 – planner is producer; zware schedule renders zijn consumerwerk en wachten.
    public bool DeferHeavyScheduleReadsDuringPlanning { get; set; } = true;
    public bool PlanningAutoRetryEnabled { get; set; } = true;
    // 0 = onbeperkt voor retrybare/resourcefouten; permanente configuratiefouten falen direct.
    public int PlanningMaxAutomaticRetries { get; set; } = 0;
    public int PlanningRetryInitialSeconds { get; set; } = 30;
    public int PlanningRetryMaxSeconds { get; set; } = 300;
    // 1.5.47: multi-station weekplanning mag over geïsoleerde plannerprocessen lopen.
    // 2 is bewust de veilige standaard: duidelijke versnelling zonder eerdere OOM-problemen
    // opnieuw uit te lokken. 1 schakelt parallelle stationplanning uit; maximum is 4.
    public int ParallelPlanningStations { get; set; } = 2;
    public int PlayoutHeartbeatTimeoutSeconds { get; set; } = 35;
    public int ExternalItemLockMinutes { get; set; } = 30;
    // 1.5.38 – centrale distributie van Rotation One clientupdates.
    public bool ClientUpdatesEnabled { get; set; } = true;
    public string UpdateRoot { get; set; } = "";

    public void EnsureStorageDefaults()
    {
        if (Port <= 0) Port = 5500;
        if (WebPort <= 0 || WebPort == Port) WebPort = Port + 1;
        if (string.IsNullOrWhiteSpace(UploadAudioRoot)) UploadAudioRoot = @"C:\Rotation One\Music\Uploads";
        if (string.IsNullOrWhiteSpace(TrafficRoot)) TrafficRoot = @"C:\Rotation One\Traffic";
        if (string.IsNullOrWhiteSpace(ExportRoot)) ExportRoot = @"C:\Rotation One\Export";
        if (string.IsNullOrWhiteSpace(PlayoutPathRoot)) PlayoutPathRoot = ExportRoot;
        PlayoutPathMappings ??= [];
        if (MaxUploadBytes < 16L * 1024L * 1024L) MaxUploadBytes = 2L * 1024L * 1024L * 1024L;
        IntegrationScheduleDays = Math.Clamp(IntegrationScheduleDays, 1, 14);
        PlanningMaxAutomaticRetries = Math.Clamp(PlanningMaxAutomaticRetries, 0, 1000);
        PlanningRetryInitialSeconds = Math.Clamp(PlanningRetryInitialSeconds, 5, 3600);
        PlanningRetryMaxSeconds = Math.Clamp(PlanningRetryMaxSeconds, PlanningRetryInitialSeconds, 3600);
        ParallelPlanningStations = Math.Clamp(ParallelPlanningStations, 1, 4);
        PlayoutHeartbeatTimeoutSeconds = Math.Clamp(PlayoutHeartbeatTimeoutSeconds, 10, 300);
        ExternalItemLockMinutes = Math.Clamp(ExternalItemLockMinutes, 1, 180);
        if (string.IsNullOrWhiteSpace(UpdateRoot)) UpdateRoot = Path.Combine(DataFolder, "Updates");

        // 1.5.38: migreer de vroegere ene IntegrationApiKey éénmalig naar de beheerde keylijst.
        IntegrationApiKeys ??= [];
        if (IntegrationApiKeys.Count == 0)
        {
            var migratedSecret = string.IsNullOrWhiteSpace(IntegrationApiKey)
                ? "ro1_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant()
                : IntegrationApiKey.Trim();
            IntegrationApiKeys.Add(IntegrationApiKeyConfig1537.CreateLegacyAccess("Standaard / legacy", migratedSecret));
        }
        IntegrationApiKey = "";
        foreach (var key in IntegrationApiKeys)
            key.Normalize();

        AllowedAudioRoots ??= [];
        AllowedDatabaseRoots ??= [];
        if (!string.IsNullOrWhiteSpace(ServerMairListDatabasePath))
        {
            try
            {
                var dbDir = Path.GetDirectoryName(Path.GetFullPath(ServerMairListDatabasePath));
                if (!string.IsNullOrWhiteSpace(dbDir) && !AllowedDatabaseRoots.Contains(dbDir, StringComparer.OrdinalIgnoreCase))
                    AllowedDatabaseRoots.Add(dbDir);
            }
            catch { }
        }
        EnsureAllowedAudioRoot(UploadAudioRoot);
        // Export-assets (songs, hooks, placeholders) moeten ook door de server gevonden worden.
        EnsureAllowedAudioRoot(ExportRoot);
        if (UseOriginalMairListPathsDirectly) EnsureDirectProjectAudioRoots(ProjectPath);

        void EnsureDirectProjectAudioRoots(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath) || !File.Exists(projectPath)) return;
            try
            {
                // 1.5.32: alleen de twee audiopadvelden van Songs materialiseren. De overige
                // 200-300+ MB projectsecties worden door System.Text.Json overgeslagen.
                using var input = new FileStream(projectPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1024 * 256, FileOptions.SequentialScan);
                var projectIndex = JsonSerializer.Deserialize<DirectAudioRootProject1528>(input, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (projectIndex is null) return;
                var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var song in projectIndex.Songs ?? [])
                {
                    foreach (var candidate in new[] { song.FileName, song.ServerFileName })
                    {
                        var root = DeriveGeneralAudioRoot(candidate);
                        if (!string.IsNullOrWhiteSpace(root) && Directory.Exists(root)) roots.Add(root);
                    }
                }
                foreach (var root in roots) EnsureAllowedAudioRoot(root);
            }
            catch { /* Automatische detectie mag serverstart nooit blokkeren. */ }
        }

        static string DeriveGeneralAudioRoot(string? filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath) || !Path.IsPathRooted(filePath)) return "";
                var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
                if (string.IsNullOrWhiteSpace(dir)) return "";
                var pathRoot = Path.GetPathRoot(dir) ?? "";
                var rest = dir[pathRoot.Length..].Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var parts = rest.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return dir;
                var take = 1;
                if (parts[0].Equals("Users", StringComparison.OrdinalIgnoreCase) && parts.Length >= 3) take = 3;
                var result = pathRoot;
                for (var i = 0; i < Math.Min(take, parts.Length); i++) result = Path.Combine(result, parts[i]);
                return result.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch { return ""; }
        }

        void EnsureAllowedAudioRoot(string value)
        {
            var key = (value ?? "").Trim().Trim('"').TrimEnd('\\', '/');
            if (string.IsNullOrWhiteSpace(key)) return;
            if (!AllowedAudioRoots.Any(x => string.Equals((x ?? "").Trim().Trim('"').TrimEnd('\\', '/'), key, StringComparison.OrdinalIgnoreCase)))
                AllowedAudioRoots.Add(value);
        }
    }

    public void Save(string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static ServerConfig Load(string path)
    {
        if (!File.Exists(path))
        {
            var cfg = new ServerConfig();
            File.WriteAllText(path, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
            return cfg;
        }
        return JsonSerializer.Deserialize<ServerConfig>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new ServerConfig();
    }
}

sealed class IntegrationApiKeyConfig1537
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Integration";
    public string Key { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool ReadStatus { get; set; } = true;
    public bool ReadStations { get; set; } = true;
    public bool ReadSchedules { get; set; } = true;
    public bool ReadMedia { get; set; } = true;
    public bool ReadMusic { get; set; } = true;
    public bool ReadCharts { get; set; } = true;
    public bool WriteCharts { get; set; } = false;
    public bool WritePlayoutStatus { get; set; } = true;
    public bool WriteSchedules { get; set; } = true;
    public bool Realtime { get; set; } = true;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public static IntegrationApiKeyConfig1537 CreateLegacyAccess(string name, string secret) => new()
    {
        Name = name,
        Key = secret,
        Enabled = true,
        ReadStatus = true,
        ReadStations = true,
        ReadSchedules = true,
        ReadMedia = true,
        ReadMusic = true,
        ReadCharts = true,
        WriteCharts = false,
        WritePlayoutStatus = true,
        WriteSchedules = true,
        Realtime = true
    };

    public static IntegrationApiKeyConfig1537 CreateFullAccess(string name, string secret) => new()
    {
        Name = name,
        Key = secret,
        Enabled = true,
        ReadStatus = true,
        ReadStations = true,
        ReadSchedules = true,
        ReadMedia = true,
        ReadMusic = true,
        ReadCharts = true,
        WriteCharts = true,
        WritePlayoutStatus = true,
        WriteSchedules = true,
        Realtime = true
    };

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
        Name = string.IsNullOrWhiteSpace(Name) ? "Integration" : Name.Trim();
        Key = (Key ?? "").Trim();
        if (string.IsNullOrWhiteSpace(Key))
            Key = "ro1_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        if (CreatedUtc == default) CreatedUtc = DateTimeOffset.UtcNow;
    }

    public bool Allows(string permission) => permission switch
    {
        "ReadStatus" => ReadStatus,
        "ReadStations" => ReadStations,
        "ReadSchedules" => ReadSchedules,
        "ReadMedia" => ReadMedia,
        "ReadMusic" => ReadMusic,
        "ReadCharts" => ReadCharts,
        "WriteCharts" => WriteCharts,
        "WritePlayoutStatus" => WritePlayoutStatus,
        "WriteSchedules" => WriteSchedules,
        "Realtime" => Realtime,
        _ => false
    };
}

sealed class ServerAudioPathMappingConfig1506
{
    public bool Enabled { get; set; } = true;
    public string SourceRoot { get; set; } = "";
    public string ServerRoot { get; set; } = "";
    public string Description { get; set; } = "";
}

sealed class PlayoutPathMappingConfig1510
{
    public bool Enabled { get; set; } = true;
    public string ServerRoot { get; set; } = "";
    public string PlayoutRoot { get; set; } = "";
    public string Description { get; set; } = "";
}

sealed class MediaConfigRequest1506
{
    public List<string>? AllowedAudioRoots { get; set; }
    public List<ServerAudioPathMappingConfig1506>? PathMappings { get; set; }
    public bool FileNameRecoveryEnabled { get; set; } = true;
}

sealed class MediaCheckRequest1506
{
    public List<string>? Paths { get; set; }
    public bool RebuildIndex { get; set; }
}

sealed class MediaResolution1506
{
    public string OriginalPath { get; set; } = "";
    public string ResolvedPath { get; set; } = "";
    public string Status { get; set; } = "Missing";
    public string Detail { get; set; } = "";
    public bool Found { get; set; }
    public int Matches { get; set; }
}

sealed class ServerMediaResolver1506
{
    readonly ServerConfig _config;
    readonly object _sync = new();
    Dictionary<string, List<string>> _fileNameIndex = new(StringComparer.OrdinalIgnoreCase);
    bool _indexReady;

    static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma"
    };

    public ServerMediaResolver1506(ServerConfig config) => _config = config;

    public void ReloadConfiguration()
    {
        lock (_sync)
        {
            _fileNameIndex = new(StringComparer.OrdinalIgnoreCase);
            _indexReady = false;
        }
    }

    public object RebuildIndex()
    {
        var started = DateTime.UtcNow;
        var next = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var scannedRoots = 0;
        var files = 0;
        var errors = 0;

        foreach (var rawRoot in _config.AllowedAudioRoots ?? [])
        {
            var root = NormalizeRoot(rawRoot);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            scannedRoots++;
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
                {
                    try
                    {
                        if (!AudioExtensions.Contains(Path.GetExtension(file))) continue;
                        var name = Path.GetFileName(file);
                        if (!next.TryGetValue(name, out var rows)) next[name] = rows = new List<string>();
                        rows.Add(file);
                        files++;
                    }
                    catch { errors++; }
                }
            }
            catch { errors++; }
        }

        lock (_sync)
        {
            _fileNameIndex = next;
            _indexReady = true;
        }

        return new
        {
            ok = true,
            scannedRoots,
            files,
            uniqueFileNames = next.Count,
            duplicateFileNames = next.Count(x => x.Value.Count > 1),
            errors,
            elapsedMs = (long)(DateTime.UtcNow - started).TotalMilliseconds
        };
    }

    public MediaResolution1506 Resolve(string? original)
    {
        var raw = (original ?? "").Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(raw))
            return Missing(raw, "Geen audiopad opgeslagen bij dit item.");

        var exact = NormalizeCandidate(raw);
        if (IsUsable(exact))
            return Found(raw, exact, "Exact", "Het opgeslagen pad bestaat rechtstreeks op de server.");

        foreach (var mapping in (_config.AudioPathMappings ?? []).Where(x => x.Enabled))
        {
            if (!TryMap(raw, mapping, out var mapped)) continue;
            if (IsUsable(mapped))
                return Found(raw, mapped, "Mapped", $"Pad vertaald via '{mapping.SourceRoot}' → '{mapping.ServerRoot}'.");
        }

        // 1.5.35: AllowedAudioRoots are not merely a security allow-list. They are the
        // authoritative physical search roots for server playout audio. First preserve
        // the relative path (NIEUW\song.mp3 -> <root>\NIEUW\song.mp3), then try a
        // unique suffix of an old absolute path (G:\...\RADIOCNO\jingles\x.wav ->
        // C:\RADIOCNO\jingles\x.wav). Missing extensions are recovered too.
        var rootedRecovery = ResolveInsideAllowedRoots1533(raw);
        if (rootedRecovery is not null) return rootedRecovery;

        if (!_config.FileNameRecoveryEnabled)
            return Missing(raw, "Bestand niet gevonden; zoeken op bestandsnaam staat uit.");

        var name = Path.GetFileName(raw.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(name))
            return Missing(raw, "Bestandsnaam kon niet uit het opgeslagen pad worden gehaald.");

        EnsureIndex();
        List<string> matches;
        lock (_sync)
            matches = _fileNameIndex.TryGetValue(name, out var rows) ? rows.Where(IsUsable).Distinct(StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();

        if (matches.Count == 1)
            return new MediaResolution1506
            {
                OriginalPath = raw,
                ResolvedPath = matches[0],
                Status = "Recovered",
                Detail = "Automatisch teruggevonden op de server op basis van de unieke bestandsnaam.",
                Found = true,
                Matches = 1
            };

        if (matches.Count > 1)
            return new MediaResolution1506
            {
                OriginalPath = raw,
                Status = "Ambiguous",
                Detail = $"Er zijn {matches.Count} serverbestanden met dezelfde bestandsnaam. Voeg een padvertaling toe om dit eenduidig te maken.",
                Found = false,
                Matches = matches.Count
            };

        return Missing(raw, "Niet gevonden in de ingestelde server-audiomappen.");
    }

    MediaResolution1506? ResolveInsideAllowedRoots1533(string raw)
    {
        try
        {
            var normalizedInput = raw.Trim().Trim('"').Replace('/', '\\');
            var segments = normalizedInput.Split('\\', StringSplitOptions.RemoveEmptyEntries)
                .Where(x => x != "." && x != ".." && !x.EndsWith(":"))
                .ToArray();
            if (segments.Length == 0) return null;

            var roots = (_config.AllowedAudioRoots ?? [])
                .Select(NormalizeRoot)
                .Where(x => !string.IsNullOrWhiteSpace(x) && Directory.Exists(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (roots.Length == 0) return null;

            IEnumerable<string> WithExtensions(string candidate)
            {
                if (!string.IsNullOrWhiteSpace(Path.GetExtension(candidate))) return [candidate];
                return AudioExtensions.Select(ext => candidate + ext);
            }

            // A relative source path is authoritative: honor the configured root order.
            if (!Path.IsPathRooted(normalizedInput))
            {
                foreach (var root in roots)
                {
                    foreach (var candidate in WithExtensions(Path.Combine(root, normalizedInput)))
                        if (IsUsable(candidate))
                            return Found(raw, Path.GetFullPath(candidate),
                                string.IsNullOrWhiteSpace(Path.GetExtension(normalizedInput)) ? "ExtensionRecovered" : "RootRelative",
                                $"Relatief audiopad gevonden onder serverroot '{root}'.");
                }
            }

            // Old drive letters / shares: preserve as much of the trailing folder structure
            // as possible. Longest suffix wins; an ambiguous suffix is not guessed.
            var maxTail = Math.Min(6, segments.Length);
            for (var tailCount = maxTail; tailCount >= 1; tailCount--)
            {
                var tail = Path.Combine(segments[^tailCount..]);
                var matches = new List<string>();
                foreach (var root in roots)
                    foreach (var candidate in WithExtensions(Path.Combine(root, tail)))
                        if (IsUsable(candidate)) matches.Add(Path.GetFullPath(candidate));

                matches = matches.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (matches.Count == 1)
                    return Found(raw, matches[0],
                        string.IsNullOrWhiteSpace(Path.GetExtension(normalizedInput)) ? "ExtensionRecovered" : "SuffixRecovered",
                        $"Audiobestand gevonden onder AllowedAudioRoots via padstaart '{tail}'.");
                if (matches.Count > 1)
                    return new MediaResolution1506
                    {
                        OriginalPath = raw,
                        Status = "Ambiguous",
                        Detail = $"Er zijn {matches.Count} serverbestanden die passen op padstaart '{tail}'. Voeg een padvertaling toe om dit eenduidig te maken.",
                        Found = false,
                        Matches = matches.Count
                    };
            }
        }
        catch { }
        return null;
    }

    void EnsureIndex()
    {
        lock (_sync) if (_indexReady) return;
        RebuildIndex();
    }

    bool IsUsable(string path)
        => !string.IsNullOrWhiteSpace(path)
           && AudioExtensions.Contains(Path.GetExtension(path))
           && File.Exists(path)
           && IsInsideAllowedRoot(path);

    bool IsInsideAllowedRoot(string path)
    {
        var full = NormalizeCandidate(path);
        foreach (var rootRaw in _config.AllowedAudioRoots ?? [])
        {
            var root = NormalizeRoot(rootRaw);
            if (string.IsNullOrWhiteSpace(root)) continue;
            if (full.Equals(root, StringComparison.OrdinalIgnoreCase)
                || full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static string NormalizeCandidate(string path)
    {
        try { return Path.GetFullPath(path.Trim().Trim('"')); }
        catch { return path.Trim().Trim('"'); }
    }

    static string NormalizeRoot(string path)
        => NormalizeCandidate(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    static bool TryMap(string original, ServerAudioPathMappingConfig1506 mapping, out string mapped)
    {
        mapped = "";
        var source = (mapping.SourceRoot ?? "").Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
        var input = original.Trim().Trim('"').Replace('/', '\\');
        if (string.IsNullOrWhiteSpace(source) || !input.StartsWith(source, StringComparison.OrdinalIgnoreCase)) return false;
        if (input.Length > source.Length && input[source.Length] != '\\') return false;
        var relative = input.Length == source.Length ? "" : input[(source.Length + 1)..];
        try
        {
            mapped = Path.GetFullPath(Path.Combine(mapping.ServerRoot, relative));
            return true;
        }
        catch { return false; }
    }

    static MediaResolution1506 Found(string original, string resolved, string status, string detail)
        => new() { OriginalPath = original, ResolvedPath = resolved, Status = status, Detail = detail, Found = true, Matches = 1 };

    static MediaResolution1506 Missing(string original, string detail)
        => new() { OriginalPath = original, Status = "Missing", Detail = detail, Found = false, Matches = 0 };
}

sealed class ServerUser
{
    public string UserName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool IsAdministrator { get; set; }
    public List<string> Permissions { get; set; } = [];
}

sealed class ServerUserStore
{
    readonly string _path;
    readonly object _sync = new();
    public ServerUserStore(string path)
    {
        _path = path;
        EnsureFile();
    }
    void EnsureFile()
    {
        lock (_sync)
        {
            if (File.Exists(_path)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var admin = Create("admin", "Administrator", "admin", true, []);
            File.WriteAllText(_path, JsonSerializer.Serialize(new[] { admin }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
    List<ServerUser> Load()
    {
        lock (_sync)
        {
            EnsureFile();
            return JsonSerializer.Deserialize<List<ServerUser>>(File.ReadAllText(_path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
    }
    void Save(List<ServerUser> users)
    {
        lock (_sync) File.WriteAllText(_path, JsonSerializer.Serialize(users, new JsonSerializerOptions { WriteIndented = true }));
    }
    public ServerUser? FindEnabled(string userName) => Load().FirstOrDefault(x => x.Enabled && x.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase));
    public ServerUser? Authenticate(string userName, string password)
    {
        var user = FindEnabled(userName.Trim());
        if (user is null) return null;
        try
        {
            var salt = Convert.FromBase64String(user.PasswordSalt);
            var actual = Convert.FromBase64String(Hash(password, salt));
            var expected = Convert.FromBase64String(user.PasswordHash);
            return CryptographicOperations.FixedTimeEquals(actual, expected) ? user : null;
        }
        catch { return null; }
    }
    public object GetPublicUsers() => Load().Select(x => new { x.UserName, x.DisplayName, x.Enabled, x.IsAdministrator, x.Permissions });
    public (bool Ok, string Message) Upsert(CreateUserRequest request)
    {
        var list = Load();
        var name = request.UserName.Trim();
        var old = list.FirstOrDefault(x => x.UserName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (old is null)
        {
            if (string.IsNullOrWhiteSpace(request.Password)) return (false, "Voor een nieuwe gebruiker is een wachtwoord verplicht.");
            var fresh = Create(name, string.IsNullOrWhiteSpace(request.DisplayName) ? name : request.DisplayName.Trim(), request.Password!, request.IsAdministrator, request.Permissions ?? []);
            fresh.Enabled = request.Enabled;
            list.Add(fresh);
        }
        else
        {
            old.DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? name : request.DisplayName.Trim();
            old.Enabled = request.Enabled;
            old.IsAdministrator = request.IsAdministrator;
            old.Permissions = (request.Permissions ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                var salt = RandomNumberGenerator.GetBytes(16);
                old.PasswordSalt = Convert.ToBase64String(salt);
                old.PasswordHash = Hash(request.Password!, salt);
            }
        }
        Save(list);
        return (true, "");
    }
    public (int Imported, int Skipped, int Invalid) ImportHashed(IEnumerable<ImportHashedUserRequest1507> rows)
    {
        var list = Load();
        var imported = 0;
        var skipped = 0;
        var invalid = 0;
        foreach (var row in rows ?? [])
        {
            var name = (row.UserName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name)
                || string.IsNullOrWhiteSpace(row.PasswordHash)
                || string.IsNullOrWhiteSpace(row.PasswordSalt))
            {
                invalid++;
                continue;
            }
            if (list.Any(x => x.UserName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                continue;
            }
            try
            {
                _ = Convert.FromBase64String(row.PasswordHash);
                _ = Convert.FromBase64String(row.PasswordSalt);
            }
            catch
            {
                invalid++;
                continue;
            }
            list.Add(new ServerUser
            {
                UserName = name,
                DisplayName = string.IsNullOrWhiteSpace(row.DisplayName) ? name : row.DisplayName.Trim(),
                PasswordHash = row.PasswordHash.Trim(),
                PasswordSalt = row.PasswordSalt.Trim(),
                Enabled = row.Enabled,
                IsAdministrator = row.IsAdministrator,
                Permissions = (row.Permissions ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            });
            imported++;
        }
        if (imported > 0) Save(list);
        return (imported, skipped, invalid);
    }

    public bool Delete(string userName)
    {
        var list = Load();
        var removed = list.RemoveAll(x => x.UserName.Equals(userName.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed) Save(list);
        return removed;
    }
    static ServerUser Create(string name, string display, string password, bool admin, IEnumerable<string> permissions)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return new ServerUser { UserName = name, DisplayName = display, PasswordSalt = Convert.ToBase64String(salt), PasswordHash = Hash(password, salt), Enabled = true, IsAdministrator = admin, Permissions = permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToList() };
    }
    static string Hash(string password, byte[] salt) => Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, 120_000, HashAlgorithmName.SHA256, 32));
}

sealed class TokenStore
{
    readonly ConcurrentDictionary<string, TokenRecord> _tokens = new();
    readonly TimeSpan _lifetime;
    public TokenStore(TimeSpan lifetime) => _lifetime = lifetime;
    public string Create(string userName)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _tokens[token] = new TokenRecord(userName, DateTime.UtcNow.Add(_lifetime));
        return token;
    }
    public string? Resolve(string token)
    {
        if (!_tokens.TryGetValue(token, out var record)) return null;
        if (record.ExpiresUtc <= DateTime.UtcNow) { _tokens.TryRemove(token, out _); return null; }
        _tokens[token] = record with { ExpiresUtc = DateTime.UtcNow.Add(_lifetime) };
        return record.UserName;
    }
    public void Remove(string token) => _tokens.TryRemove(token, out _);
    public int ActiveSessionCount { get { CleanupExpired1534(); return _tokens.Count; } }
    public int ActiveUserCount { get { CleanupExpired1534(); return _tokens.Values.Select(x => x.UserName).Distinct(StringComparer.OrdinalIgnoreCase).Count(); } }
    void CleanupExpired1534()
    {
        var now = DateTime.UtcNow;
        foreach (var row in _tokens) if (row.Value.ExpiresUtc <= now) _tokens.TryRemove(row.Key, out _);
    }
    sealed record TokenRecord(string UserName, DateTime ExpiresUtc);
}

sealed class ProjectEditLock
{
    readonly object _sync = new();
    readonly TimeSpan _timeout;
    LockState? _state;
    public ProjectEditLock(TimeSpan timeout) => _timeout = timeout;
    void ExpireIfNeeded() { if (_state is not null && DateTime.UtcNow - _state.LastSeenUtc > _timeout) _state = null; }
    public object Acquire(string userName, string token, string clientName)
    {
        lock (_sync)
        {
            ExpireIfNeeded();
            if (_state is null || _state.Token == token)
            {
                _state = new LockState(userName, token, clientName, DateTime.UtcNow, DateTime.UtcNow);
                return new { acquired = true, readOnly = false, owner = userName, clientName, acquiredUtc = _state.AcquiredUtc, lastSeenUtc = _state.LastSeenUtc };
            }
            return new { acquired = false, readOnly = true, owner = _state.UserName, clientName = _state.ClientName, acquiredUtc = _state.AcquiredUtc, lastSeenUtc = _state.LastSeenUtc };
        }
    }
    public bool Heartbeat(string userName, string token)
    {
        lock (_sync)
        {
            ExpireIfNeeded();
            if (_state is null || _state.Token != token || !_state.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase)) return false;
            _state = _state with { LastSeenUtc = DateTime.UtcNow };
            return true;
        }
    }
    public bool IsOwner(string userName, string token) { lock (_sync) { ExpireIfNeeded(); return _state is not null && _state.Token == token && _state.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase); } }
    public void Release(string userName, string token) { lock (_sync) { if (_state is not null && _state.Token == token && _state.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase)) _state = null; } }
    public object GetInfo() { lock (_sync) { ExpireIfNeeded(); return _state is null ? new { locked = false, owner = "", clientName = "", acquiredUtc = (DateTime?)null, lastSeenUtc = (DateTime?)null } : new { locked = true, owner = _state.UserName, clientName = _state.ClientName, acquiredUtc = (DateTime?)_state.AcquiredUtc, lastSeenUtc = (DateTime?)_state.LastSeenUtc }; } }
    sealed record LockState(string UserName, string Token, string ClientName, DateTime AcquiredUtc, DateTime LastSeenUtc);
}

sealed record LoginRequest(string UserName, string Password);
sealed record LoginResponse(string Token, string UserName, string DisplayName, bool IsAdministrator, List<string> Permissions);
sealed record LockRequest(string? ClientName);
sealed record ImportHashedUserRequest1507(string UserName, string DisplayName, string PasswordHash, string PasswordSalt, bool IsAdministrator, bool Enabled, List<string>? Permissions);
sealed record CreateUserRequest(string UserName, string DisplayName, string? Password, bool IsAdministrator, bool Enabled, List<string>? Permissions);

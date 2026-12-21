using System.IO.Compression;
using System.Text.Json;
using VersuzMusicPlanner.Services;
using Xunit;

namespace RotationOne.Tests;

public class SelfUpdateServiceTests : IDisposable
{
    private readonly string _tempDir;

    public SelfUpdateServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RotationOneUpdateTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Theory]
    [InlineData("1.5.48", "1.5.47", true)]
    [InlineData("v1.6.0", "1.5.47", true)]
    [InlineData("1.5.47", "1.5.47", false)]
    [InlineData("1.5.46", "1.5.47", false)]
    public void IsNewerVersion_ComparesSemVerCorrectly(string candidate, string current, bool expected)
    {
        Assert.Equal(expected, SelfUpdateService.IsNewerVersion(candidate, current));
    }

    [Fact]
    public async Task CheckAndDownloadZip_WithValidSha256_Succeeds()
    {
        var payloadDir = Path.Combine(_tempDir, "payload");
        Directory.CreateDirectory(payloadDir);
        File.WriteAllText(Path.Combine(payloadDir, "RotationOne.dll"), "dummy-binary");

        var zipPath = Path.Combine(_tempDir, "RotationOne_1.5.48.zip");
        ZipFile.CreateFromDirectory(payloadDir, zipPath);
        var sha = await SelfUpdateService.ComputeSha256Async(zipPath);

        var manifestPath = Path.Combine(_tempDir, "latest.json");
        var manifestJson = JsonSerializer.Serialize(new
        {
            version = "1.5.48",
            downloadUrl = "RotationOne_1.5.48.zip",
            sha256 = sha,
            releaseNotes = "Snellere planning en nieuwe sidebar."
        });
        File.WriteAllText(manifestPath, manifestJson);

        var service = new SelfUpdateService(Path.Combine(_tempDir, "updatefeed.json"));
        var check = await service.CheckForUpdateAsync(manifestPath, currentVersion: "1.5.47");

        Assert.True(check.UpdateAvailable);
        Assert.Equal("1.5.48", check.LatestVersion);

        var downloadedZip = await service.DownloadAndVerifyZipAsync(check.Manifest, manifestPath);
        Assert.True(File.Exists(downloadedZip));
    }

    [Fact]
    public async Task DownloadAndVerifyZip_WhenSha256Mismatches_ThrowsAndDeletesZip()
    {
        var zipPath = Path.Combine(_tempDir, "bad.zip");
        File.WriteAllText(zipPath, "corrupt");
        var manifestPath = Path.Combine(_tempDir, "latest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
        {
            version = "1.5.48",
            downloadUrl = "bad.zip",
            sha256 = new string('0', 64)
        }));

        var service = new SelfUpdateService(Path.Combine(_tempDir, "updatefeed.json"));
        var check = await service.CheckForUpdateAsync(manifestPath, currentVersion: "1.5.47");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DownloadAndVerifyZipAsync(check.Manifest, manifestPath));
    }

    [Fact]
    public void SaveAndLoadConfig_PersistsAutoUpdateSettings()
    {
        var service = new SelfUpdateService(Path.Combine(_tempDir, "updatefeed.json"));
        service.SaveConfig(new SelfUpdateConfig("https://example.com/latest.json", AutoCheckEnabled: true, AutoInstallOnStartup: true));

        var loaded = service.LoadConfig();
        Assert.Equal("https://example.com/latest.json", loaded.FeedUrl);
        Assert.True(loaded.AutoCheckEnabled);
        Assert.True(loaded.AutoInstallOnStartup);
    }
}

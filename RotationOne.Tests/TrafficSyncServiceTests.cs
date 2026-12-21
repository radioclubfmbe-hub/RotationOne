using VersuzMusicPlanner.Services;
using Xunit;

namespace RotationOne.Tests;

public class TrafficSyncServiceTests : IDisposable
{
    private readonly string _tempDir;

    public TrafficSyncServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RotationOneTrafficTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void SyncAdvertisingPeriod_DeduplicatesDuplicateSpotsAcrossReExports()
    {
        var date = new DateTime(2026, 12, 21);
        var fileV1 = Path.Combine(_tempDir, "pub_20261221_v1.tpi");
        var fileV2 = Path.Combine(_tempDir, "pub_20261221_v2.tpi");

        File.WriteAllText(fileV1, "09:20:00\t0\tB\t1\n09:20:00\t0\tF\tspot_a.mp3\tSpot A\t0\t0\n");
        File.SetLastWriteTimeUtc(fileV1, DateTime.UtcNow.AddMinutes(-10));

        File.WriteAllText(fileV2, "09:20:00\t0\tB\t1\n09:20:00\t0\tF\tspot_a.mp3\tSpot A\t0\t0\n09:20:00\t0\tF\tspot_b.mp3\tSpot B\t0\t0\n");
        File.SetLastWriteTimeUtc(fileV2, DateTime.UtcNow);

        var result = TrafficSyncService.SyncAdvertisingPeriod(date, date, _tempDir, "Main");

        Assert.Equal(2, result.Items.Count);
        Assert.Contains(result.Items, x => x.Title == "Spot A");
        Assert.Contains(result.Items, x => x.Title == "Spot B");
        Assert.All(result.Items, x => Assert.Equal("Advertising", x.Type));
    }
}

using System.Text;
using VersuzMusicPlanner.Services;
using Xunit;

namespace RotationOne.Tests;

public class TpiImporterTests : IDisposable
{
    private readonly string _tempDir;

    public TpiImporterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "RotationOneTpiTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void Import_ReplacesClockTitlesAndSetsFallbackErrorReasonWhenAudioMissing()
    {
        var tpiPath = Path.Combine(_tempDir, "20261221.tpi");
        File.WriteAllLines(tpiPath, new[]
        {
            "09:20:00\t0\tB\t1",
            "09:20:00\t0\tF\tspots\\bakkerij_janssens.mp3\tPub 09u20\t0\t0",
            "09:20:00\t0\tF\tspots\\garage_peeters.mp3\t09u20\t0\t0"
        }, Encoding.UTF8);

        var warnings = new List<string>();
        var items = TpiImporter.Import(tpiPath, new DateTime(2026, 12, 21), warnings);

        Assert.Equal(2, items.Count);
        Assert.Equal("bakkerij_janssens", items[0].Title);
        Assert.Equal("garage_peeters", items[1].Title);
        Assert.Equal(new DateTime(2026, 12, 21, 9, 20, 0), items[0].Start);
        Assert.Equal(new DateTime(2026, 12, 21, 9, 20, 30), items[1].Start);
        Assert.NotEmpty(items[0].ErrorReason);
        Assert.NotEmpty(warnings);
    }

    [Fact]
    public void Import_SupportsLegacyLatin1EncodedTpiFiles()
    {
        var tpiPath = Path.Combine(_tempDir, "legacy.tpi");
        var line = "10:15:00\t0\tB\t2\n10:15:00\t0\tF\tcafe.mp3\tCafé Belge - Noël\t0\t0\n";
        File.WriteAllBytes(tpiPath, Encoding.Latin1.GetBytes(line));

        var items = TpiImporter.Import(tpiPath, new DateTime(2026, 12, 21));

        Assert.Single(items);
        Assert.Equal("Café Belge - Noël", items[0].Title);
    }
}

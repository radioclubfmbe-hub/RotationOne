using VersuzMusicPlanner.Models;
using VersuzMusicPlanner.Services;
using Xunit;

namespace RotationOne.Tests;

public class SchedulingEngineTests
{
    private static Song MakeSong(long id, string artist, string title, string category, int seconds, int priority = 50) =>
        new()
        {
            Id = id,
            Artist = artist,
            Title = title,
            Category = category,
            Duration = TimeSpan.FromSeconds(seconds),
            Priority = priority,
            Active = true
        };

    [Fact]
    public void PlanHour_WithSameSeed_ProducesIdenticalPlaylist()
    {
        var songs = new[]
        {
            MakeSong(1, "Artist A", "Track 1", "Pop", 180),
            MakeSong(2, "Artist B", "Track 2", "Pop", 190),
            MakeSong(3, "Artist C", "Track 3", "Rock", 200),
            MakeSong(4, "Artist D", "Track 4", "Dance", 210),
        };
        var rules = Array.Empty<SchedulerRule>();
        var fixedItems = Array.Empty<PlaylistItem>();
        var hourStart = new DateTime(2026, 1, 1, 10, 0, 0);

        var run1 = SchedulingEngine.PlanHour(hourStart, songs, rules, fixedItems, 58, "NEXT", "Main", seed: 42);
        var run2 = SchedulingEngine.PlanHour(hourStart, songs, rules, fixedItems, 58, "NEXT", "Main", seed: 42);

        Assert.Equal(run1.Items.Count, run2.Items.Count);
        for (int i = 0; i < run1.Items.Count; i++)
        {
            Assert.Equal(run1.Items[i].SongId, run2.Items[i].SongId);
            Assert.Equal(run1.Items[i].Title, run2.Items[i].Title);
        }
    }

    [Fact]
    public void PlanHour_EnforcesHardMinimumTitleSeparation()
    {
        var songs = new[]
        {
            MakeSong(1, "Artist A", "Only Track", "Pop", 180, priority: 100)
        };
        var rules = new[]
        {
            new SchedulerRule
            {
                Name = "No repeat",
                Kind = RuleKind.MinimumTitleSeparation,
                Value = 60,
                HardRule = true,
                Enabled = true
            }
        };

        var result = SchedulingEngine.PlanHour(
            new DateTime(2026, 1, 1, 10, 0, 0),
            songs,
            rules,
            Array.Empty<PlaylistItem>(),
            58,
            "NEXT",
            "Main",
            seed: 1);

        var musicItems = result.Items.Where(x => x.Type == "Muziek").ToList();
        Assert.Single(musicItems);
        Assert.NotEmpty(result.Warnings);
    }
}

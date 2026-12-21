using System.Text.Json;

namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class JobOnBoardTests
{
    private static readonly JobStatus HeldByTheOtherWorker = new()
    {
        Name = "market-sweeper",
        Description = "Sweeps the market",
        Enabled = true,
        HeldElsewhere = true,
        LockUnreachable = true,
        LastStarted = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero),
        LastTook = TimeSpan.FromSeconds(1.5),
        LastSucceeded = false,
        LastFailed = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero),
        LastError = "Timeout: the market did not answer",
        Passes = 3,
        Failures = 1,
    };

    [Fact]
    public void AnEntryKeepsEveryPartOfTheStatusWithTheDurationInMilliseconds()
    {
        var entry = JobOnBoard.Of(HeldByTheOtherWorker);

        Assert.True(entry.HeldElsewhere);
        Assert.True(entry.LockUnreachable);
        Assert.Equal(1500, entry.LastTookMilliseconds);
        Assert.Equal(HeldByTheOtherWorker.LastError, entry.LastError);
        Assert.Equal((3, 1), (entry.Passes, entry.Failures));
    }

    [Fact]
    public void AnEntrySentAsJsonByOneProcessIsReadBackTheSameByAnother()
    {
        var sent = JobOnBoard.Of(HeldByTheOtherWorker);

        var json = JsonSerializer.Serialize(sent, JsonSerializerOptions.Web);
        var read = JsonSerializer.Deserialize<JobOnBoard>(json, JsonSerializerOptions.Web);

        Assert.Equal(sent, read);
    }

    [Fact]
    public void AnEntryIsWrittenWithTheNamesTheAngularPackagesJobOnBoardReads()
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(JobOnBoard.Of(HeldByTheOtherWorker), JsonSerializerOptions.Web));

        Assert.Equal(
            [
                "name", "description", "enabled", "heldElsewhere", "lockUnreachable", "running", "lastStarted", "lastTookMilliseconds",
                "lastSucceeded", "lastSummary", "lastFailed", "lastError", "passes", "failures",
            ],
            json.RootElement.EnumerateObject().Select(member => member.Name));
    }
}

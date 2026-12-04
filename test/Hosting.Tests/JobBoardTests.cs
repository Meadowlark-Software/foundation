using Meadowlark.Foundation.Hosting.Jobs;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobBoardTests
{
    private const string JobName = "job";

    private static readonly DateTimeOffset Started = new(2026, 11, 10, 17, 0, 0, TimeSpan.Zero);

    private readonly InMemoryJobBoard _board = new();

    [Fact]
    public void ALongErrorIsCut()
    {
        _board.Register(JobName, "a job", true);

        _board.Failed(JobName, Started, TimeSpan.Zero, new string('x', InMemoryJobBoard.MaxErrorLength + 50));

        Assert.Equal(InMemoryJobBoard.MaxErrorLength, _board.Snapshot()[0].LastError?.Length);
    }

    [Fact]
    public void TheBoardListsTheJobsByName()
    {
        _board.Register("b", "second", true);
        _board.Register("a", "first", false);

        Assert.Equal(["a", "b"], _board.Snapshot().Select(job => job.Name));
    }

    [Fact]
    public void ARecordForAJobNotRegisteredIsIgnored()
    {
        _board.Began(JobName, Started);

        Assert.Empty(_board.Snapshot());
    }

    [Fact]
    public void APassThatBeganShowsAsRunningUntilItEnds()
    {
        _board.Register(JobName, "a job", true);

        _board.Began(JobName, Started);
        Assert.True(_board.Snapshot()[0].Running);

        _board.Passed(JobName, Started, TimeSpan.FromSeconds(2), null);
        Assert.False(_board.Snapshot()[0].Running);
    }
}

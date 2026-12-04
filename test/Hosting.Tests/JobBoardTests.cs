namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobBoardTests
{
    private const string JobName = "job";

    private static readonly DateTimeOffset Started = new(2026, 11, 10, 17, 0, 0, TimeSpan.Zero);

    private readonly InMemoryJobRecorder _recorder = new();
    private readonly RecordedJobBoard _board;

    public JobBoardTests()
    {
        _board = new RecordedJobBoard(_recorder);
    }

    [Fact]
    public void ALongErrorIsCut()
    {
        _recorder.Register(Schedule(JobName), true);

        _recorder.Failed(JobName, Started, TimeSpan.Zero, new string('x', InMemoryJobRecorder.MaxErrorLength + 50));

        Assert.Equal(InMemoryJobRecorder.MaxErrorLength, _board.Snapshot()[0].LastError?.Length);
    }

    [Fact]
    public void TheBoardListsTheJobsByName()
    {
        _recorder.Register(Schedule("b"), true);
        _recorder.Register(Schedule("a"), false);

        Assert.Equal(["a", "b"], _board.Snapshot().Select(job => job.Name));
    }

    [Fact]
    public void ARecordForAJobNotRegisteredIsIgnored()
    {
        _recorder.Began(JobName, Started);

        Assert.Empty(_board.Snapshot());
    }

    [Fact]
    public void APassThatBeganShowsAsRunningUntilItEnds()
    {
        _recorder.Register(Schedule(JobName), true);

        _recorder.Began(JobName, Started);
        Assert.True(_board.Snapshot()[0].Running);

        _recorder.Passed(JobName, Started, TimeSpan.FromSeconds(2), null);
        Assert.False(_board.Snapshot()[0].Running);
    }

    private static JobSchedule Schedule(string name) => new() { Name = name, Description = "a job", RetryAfterFailure = TimeSpan.Zero };
}

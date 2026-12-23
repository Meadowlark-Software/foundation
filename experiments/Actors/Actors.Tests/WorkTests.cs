namespace Meadowlark.Foundation.Actors.Tests;

public sealed class WorkTests : IAsyncDisposable
{
    private readonly ChannelActorSystem _system = new(TimeProvider.System, Ignored.Failure, new InMemoryStore());
    private readonly TaskCompletionSource<Exception> _supervised = new();
    private readonly IActorRef<WorkerMessage> _worker;

    public WorkTests()
    {
        var options = new SpawnOptions
        {
            MailboxCapacity = 1,
            Supervision = (_, error) =>
            {
                _supervised.TrySetResult(error);
                return new SupervisorDirective.Resume();
            },
        };
        _worker = _system.Spawn("worker", () => new Worker(), options);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task AnActorHandlesOtherMessagesUntilItsWorkIsDone()
    {
        var work = new TaskCompletionSource<int>();
        await StartAsync(_ => work.Task);
        Assert.Empty(await ResultsAsync());

        work.SetResult(7);

        Assert.Equal(["done 7"], await SomeResultsAsync());
    }

    [Fact]
    public async Task WorkThatFailsIsToldAsTheActorAsked()
    {
        await StartAsync(_ => throw new InvalidOperationException("no rates"), tellFailure: true);

        Assert.Equal(["failed: no rates"], await SomeResultsAsync());
        Assert.False(_supervised.Task.IsCompleted);
    }

    [Fact]
    public async Task WorkThatFailsIsOtherwiseSupervised()
    {
        await StartAsync(_ => Task.FromException<int>(new InvalidOperationException("no rates")));

        Assert.Equal("no rates", (await _supervised.Task.WaitAsync(Cancellation)).Message);
        Assert.Empty(await ResultsAsync());
    }

    [Fact]
    public async Task WorkIsCancelledWhenTheActorStops()
    {
        var cancelled = new TaskCompletionSource();
        await StartAsync(async stopping =>
        {
            await using var registration = stopping.Register(cancelled.SetResult);
            await Task.Delay(Timeout.InfiniteTimeSpan, TimeProvider.System, stopping);
            return 0;
        });

        await _system.StopAsync(_worker);

        await cancelled.Task.WaitAsync(Cancellation);
        Assert.False(_supervised.Task.IsCompleted);
    }

    [Fact]
    public async Task AHandlerThatFailsStartsNoWork()
    {
        var started = false;
        Task<int> Work(CancellationToken stopping)
        {
            started = true;
            return Task.FromResult(1);
        }

        var outcome = await _worker.DeliverAsync(new StartWork(Work, TellFailure: false, ThenFail: true), null, null, Cancellation);

        Assert.IsType<DeliveryOutcome.Failed>(outcome);
        await Task.Delay(TimeSpan.FromMilliseconds(50), TimeProvider.System, Cancellation);
        Assert.False(started);
    }

    private async Task StartAsync(Func<CancellationToken, Task<int>> work, bool tellFailure = false) => Assert.IsType<DeliveryOutcome.Handled>(
        await _worker.DeliverAsync(new StartWork(work, tellFailure, false), null, null, Cancellation));

    private async Task<IReadOnlyList<string>> ResultsAsync() => (await _worker.GetResultsAsync(Cancellation)).Require();

    private async Task<IReadOnlyList<string>> SomeResultsAsync()
    {
        while (true)
        {
            if (await ResultsAsync() is { Count: > 0 } results)
            {
                return results;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System, Cancellation);
        }
    }
}

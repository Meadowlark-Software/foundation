using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

public sealed class MessageTests : IAsyncDisposable
{
    private static readonly TimeSpan AskTimeout = TimeSpan.FromSeconds(1);

    private readonly EventLog _log = new();
    private readonly FakeTimeProvider _time = new();
    private readonly ChannelActorSystem _system;

    public MessageTests()
    {
        _system = new ChannelActorSystem(_time);
    }

    public async ValueTask DisposeAsync() => await _system.DisposeAsync();

    [Fact]
    public async Task MessagesToldBeforeAnAskAreHandledBeforeIt()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log));

        counter.Tell(new Increment());
        counter.Tell(new Increment());
        counter.Tell(new Increment());

        Assert.Equal(3, await counter.CountAsync());
    }

    [Fact]
    public async Task AnActorIsToldItStartedBeforeItsFirstMessage()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log));

        await counter.CountAsync();

        Assert.Equal(["/counter started"], _log.Entries);
    }

    [Fact]
    public async Task AnAskTimesOutWhenTheActorDoesNotReplyInTime()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log));
        var gate = new TaskCompletionSource();
        counter.Tell(new Hold(new TaskCompletionSource(), gate.Task));

        var asked = counter.Ask<int>(reply => new GetCount(reply), AskTimeout, TestContext.Current.CancellationToken);
        _time.Advance(AskTimeout);

        Assert.IsType<AskOutcome<int>.TimedOut>(await asked);
        gate.SetResult();
    }

    [Fact]
    public async Task TellRefusesAMessageWhenTheMailboxIsFull()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log), new SpawnOptions { MailboxCapacity = 1 });
        var gate = new TaskCompletionSource();
        var begun = new TaskCompletionSource();
        counter.Tell(new Hold(begun, gate.Task));
        await begun.Task;

        var first = counter.Tell(new Increment());
        var second = counter.Tell(new Increment());

        Assert.IsType<TellOutcome.Delivered>(first);
        Assert.IsType<TellOutcome.MailboxFull>(second);
        gate.SetResult();
    }

    [Fact]
    public async Task TellAsyncWaitsForRoomInAFullMailbox()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log), new SpawnOptions { MailboxCapacity = 1 });
        var gate = new TaskCompletionSource();
        var begun = new TaskCompletionSource();
        counter.Tell(new Hold(begun, gate.Task));
        await begun.Task;
        counter.Tell(new Increment());

        var waiting = counter.TellAsync(new Increment(), TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);
        gate.SetResult();

        Assert.IsType<TellOutcome.Delivered>(await waiting);
        Assert.Equal(2, await counter.CountAsync());
    }

    [Fact]
    public async Task AStoppedActorRefusesTellsAndAsks()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log));

        await _system.StopAsync(counter);

        Assert.IsType<TellOutcome.Stopped>(counter.Tell(new Increment()));
        var asked = await counter.Ask<int>(reply => new GetCount(reply), AskTimeout, TestContext.Current.CancellationToken);
        Assert.IsType<AskOutcome<int>.Stopped>(asked);
    }

    [Fact]
    public void ANameARunningActorHasIsRefused()
    {
        _system.Spawn("counter", () => new Counter(_log));

        var error = Assert.Throws<InvalidOperationException>(() => _system.Spawn("counter", () => new Counter(_log)));

        Assert.Contains("'/counter'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ANameWithASlashIsRefused()
    {
        var error = Assert.Throws<ArgumentException>(() => _system.Spawn("a/b", () => new Counter(_log)));

        Assert.Contains("'a/b'", error.Message, StringComparison.Ordinal);
    }
}

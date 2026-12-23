using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

public sealed class SupervisionTests : IAsyncDisposable
{
    private const string Boom = "boom";

    private readonly EventLog _log = new();
    private readonly FakeTimeProvider _time = new();
    private readonly ChannelActorSystem _system;

    public SupervisionTests()
    {
        _system = new ChannelActorSystem(_time, Ignored.Failure);
    }

    public async ValueTask DisposeAsync() => await _system.DisposeAsync();

    [Fact]
    public async Task ARestartedActorStartsAgainFromItsFactory()
    {
        var counter = _system.Spawn("counter", () => new Counter(_log));
        counter.Tell(new Increment());

        counter.Tell(new Fail(Boom));

        Assert.Equal(0, await counter.CountAsync());
        Assert.Equal(["/counter started", "/counter restarted: boom"], _log.Entries);
    }

    [Fact]
    public async Task AResumedActorKeepsItsState()
    {
        var resume = new SpawnOptions { Supervision = (_, _) => new SupervisorDirective.Resume() };
        var counter = _system.Spawn("counter", () => new Counter(_log), resume);
        counter.Tell(new Increment());

        counter.Tell(new Fail(Boom));

        Assert.Equal(1, await counter.CountAsync());
    }

    [Fact]
    public async Task AnActorPastItsRestartLimitStops()
    {
        var once = new SpawnOptions { Supervision = (_, _) => new SupervisorDirective.Restart(MaxRestarts: 1, Within: TimeSpan.FromMinutes(1)) };
        var counter = _system.Spawn("counter", () => new Counter(_log), once);

        counter.Tell(new Fail(Boom));
        counter.Tell(new Fail(Boom));

        await _log.Reached("/counter stopping");
        Assert.IsType<TellOutcome.Stopped>(counter.Tell(new Increment()));
    }

    [Fact]
    public async Task RestartsOutsideTheWindowDoNotCountTowardTheLimit()
    {
        var window = TimeSpan.FromMinutes(1);
        var once = new SpawnOptions { Supervision = (_, _) => new SupervisorDirective.Restart(MaxRestarts: 1, Within: window) };
        var counter = _system.Spawn("counter", () => new Counter(_log), once);
        counter.Tell(new Fail(Boom));
        await counter.CountAsync();

        _time.Advance(window);
        counter.Tell(new Fail(Boom));

        Assert.Equal(0, await counter.CountAsync());
    }

    [Fact]
    public async Task AnEscalatedFailureRestartsTheParentAfterStoppingItsChildren()
    {
        var parent = _system.Spawn("parent", () => new Parent(_log));
        var escalate = new SpawnOptions { Supervision = (_, _) => new SupervisorDirective.Escalate() };
        var child = (await parent.SpawnCounterAsync("child", escalate, TestContext.Current.CancellationToken)).Require();

        child.Tell(new Fail(Boom));

        await _log.Reached("/parent restarted: boom");
        Assert.True(
            _log.Entries.ToList().IndexOf("/parent/child stopping") < _log.Entries.ToList().IndexOf("/parent restarted: boom"),
            string.Join(", ", _log.Entries));
        Assert.IsType<TellOutcome.Stopped>(child.Tell(new Increment()));
    }

    [Fact]
    public async Task AnActorWhoseSupervisionThrowsRefusesMessagesAndSaysWhyWhenStopped()
    {
        var broken = new SpawnOptions { Supervision = (_, _) => throw new InvalidTimeZoneException("broken strategy") };
        var counter = _system.Spawn("counter", () => new Counter(_log), broken);

        counter.Tell(new Fail(Boom));

        await _log.Reached("/counter stopping");
        Assert.IsType<TellOutcome.Stopped>(counter.Tell(new Increment()));
        await Assert.ThrowsAsync<InvalidTimeZoneException>(() => _system.StopAsync(counter));
    }
}

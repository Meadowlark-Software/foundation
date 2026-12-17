using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

public sealed class HierarchyTests : IAsyncDisposable
{
    private readonly EventLog _log = new();
    private readonly FakeTimeProvider _time = new();
    private readonly ChannelActorSystem _system;

    public HierarchyTests()
    {
        _system = new ChannelActorSystem(_time);
    }

    public async ValueTask DisposeAsync() => await _system.DisposeAsync();

    [Fact]
    public async Task ChildrenStopBeforeTheirParent()
    {
        var parent = _system.Spawn("parent", () => new Parent(_log));
        await SpawnChildAsync(parent, "first");
        await SpawnChildAsync(parent, "second");

        await _system.StopAsync(parent);

        var entries = _log.Entries.ToList();
        Assert.True(entries.IndexOf("/parent/first stopping") < entries.IndexOf("/parent stopping"), string.Join(", ", entries));
        Assert.True(entries.IndexOf("/parent/second stopping") < entries.IndexOf("/parent stopping"), string.Join(", ", entries));
    }

    [Fact]
    public async Task AWatcherIsToldWhenTheActorItWatchesStops()
    {
        var parent = _system.Spawn("parent", () => new Parent(_log));
        var counter = _system.Spawn("counter", () => new Counter(_log));
        await parent.AnsweredAsync<ParentMessage, Done>(reply => new WatchCounter(counter, reply));

        await _system.StopAsync(counter);

        await _log.Reached("/parent saw /counter terminate");
    }

    [Fact]
    public async Task WatchingAnActorThatHasStoppedTellsTheWatcherAtOnce()
    {
        var parent = _system.Spawn("parent", () => new Parent(_log));
        var counter = _system.Spawn("counter", () => new Counter(_log));
        await _system.StopAsync(counter);

        await parent.AnsweredAsync<ParentMessage, Done>(reply => new WatchCounter(counter, reply));

        await _log.Reached("/parent saw /counter terminate");
    }

    [Fact]
    public async Task DisposingTheSystemStopsEveryActor()
    {
        var parent = _system.Spawn("parent", () => new Parent(_log));
        await SpawnChildAsync(parent, "child");
        var counter = _system.Spawn("counter", () => new Counter(_log));
        await counter.CountAsync();

        await _system.DisposeAsync();

        Assert.Contains("/parent stopping", _log.Entries);
        Assert.Contains("/parent/child stopping", _log.Entries);
        Assert.Contains("/counter stopping", _log.Entries);
    }

    [Fact]
    public async Task AScheduledMessageArrivesEveryPeriod()
    {
        var every = TimeSpan.FromSeconds(1);
        var parent = _system.Spawn("parent", () => new Parent(_log));
        await parent.AnsweredAsync<ParentMessage, Done>(reply => new StartTicking(every, reply));

        _time.Advance(every);
        _time.Advance(every);
        _time.Advance(every);

        Assert.Equal(3, await parent.AnsweredAsync<ParentMessage, int>(reply => new GetTicks(reply)));
    }

    private static Task<IActorRef<CounterMessage>> SpawnChildAsync(IActorRef<ParentMessage> parent, string name) =>
        parent.AnsweredAsync<ParentMessage, IActorRef<CounterMessage>>(reply => new SpawnCounter(name, SpawnOptions.Default, reply));
}

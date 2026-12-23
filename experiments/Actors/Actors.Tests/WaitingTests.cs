using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Two actors that need each other's answer at the same time, which is what ACT012 is about.</summary>
public sealed class WaitingTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new();
    private readonly ChannelActorSystem _system;

    public WaitingTests()
    {
        _system = new ChannelActorSystem(_time, Ignored.Failure);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task ActorsThatAskEachOtherBesideTheirMessagesBothGetAnAnswer()
    {
        var (one, two) = Spawn();

        var answers = await Task.WhenAll(
            one.AddScoreOfAsync(two, Cancellation).AsTask(), two.AddScoreOfAsync(one, Cancellation).AsTask());

        Assert.Equal([3, 3], answers.Select(answer => answer.Require()));
    }

    [Fact]
    public async Task ActorsThatWaitForEachOtherInAHandlerStallUntilATimeout()
    {
        var (one, two) = Spawn();
        using var both = new Barrier(2);
        var asked = Task.WhenAll(
            one.WaitForScoreOfAsync(two, both, Cancellation, TimeSpan.FromHours(1)).AsTask(),
            two.WaitForScoreOfAsync(one, both, Cancellation, TimeSpan.FromHours(1)).AsTask());

        await Task.Delay(TimeSpan.FromMilliseconds(200), TimeProvider.System, Cancellation);
        Assert.False(asked.IsCompleted);

        // Past the timeout of what each asked the other. Advanced again in case one had not asked yet.
        while (!asked.IsCompleted)
        {
            _time.Advance(SpawnOptions.Default.ReplyTimeout);
            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System, Cancellation);
        }

        Assert.Contains(-1, (await asked).Select(answer => answer.Require()));
    }

    private (IActorRef<PeerMessage> One, IActorRef<PeerMessage> Two) Spawn() =>
        (_system.Spawn("one", () => new Peer(1)), _system.Spawn("two", () => new Peer(2)));
}

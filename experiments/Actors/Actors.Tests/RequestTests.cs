namespace Meadowlark.Foundation.Actors.Tests;

public sealed class RequestTests : IAsyncDisposable
{
    private readonly ChannelActorSystem _system = new(TimeProvider.System, Ignored.Failure);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task ARequestNobodyWaitsOnIsHandledAndItsReplyGoesNowhere()
    {
        await using var purses = new Purses();
        var purse = await purses.StartAsync();

        Assert.IsType<TellOutcome.Accepted>(purse.Tell(new Take(3, ThenFail: false)));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Take(4, ThenFail: false), null, null, Cancellation));

        Assert.Equal(-7, (await purse.LookAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AskingForAReplyTheMessageDoesNotHaveThrows()
    {
        await using var purses = new Purses();
        var purse = await purses.StartAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => purse.Ask<string>(new Look(), null, Cancellation).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() => purse.Ask<int>(new Put(1), null, Cancellation).AsTask());
    }

    [Fact]
    public async Task AHandlerCanKeepTheReplyChannelAndReplyLater()
    {
        var gate = _system.Spawn("gate", () => new Gate());
        var waiting = gate.PassAsync(Cancellation).AsTask();

        Assert.Equal(1, (await gate.OpenAsync(Cancellation)).Require());

        Assert.Equal("passed", (await waiting).Require());
    }
}

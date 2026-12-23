using System.Text;

namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed class UpgradeTests : IAsyncDisposable
{
    private readonly ActorTest _test = new();

    public UpgradeTests()
    {
        _test.Serve(TillMessage.Kind, _ => new Till());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _test.DisposeAsync();

    [Theory]
    [InlineData("""{"coins":5}""")]
    [InlineData("""{"$version":2,"sales":[{"coins":5}]}""")]
    [InlineData("""{"$version":3,"sales":[{"coins":5}],"isOpen":true}""")]
    [InlineData("""{"isOpen":true,"sales":[{"what":"something","coins":5,"$version":2}],"$version":3}""")]
    public async Task AnActorGoesOnFromTheStateOfAnyVersion(string saved)
    {
        _test.Restore(TillMessage.Kind, "a", saved);
        var till = _test.Get(TillMessage.Kind, "a");

        (await till.SellAsync(new Sale("tea", 2), Cancellation)).Require();
        await _test.SettleAsync(Cancellation);

        var state = (await till.GetSalesAsync(Cancellation)).Require();
        Assert.True(state.IsOpen);
        Assert.Equal([new Sale("something", 5), new Sale("tea", 2)], state.Sales);
    }

    [Theory]
    [InlineData("""{"$version":4,"sales":[],"isOpen":true}""")]
    [InlineData("""{"$version":0,"coins":5}""")]
    [InlineData("""{"$version":1,"sales":[]}""")]
    [InlineData("""{"sales":[],"isOpen":true}""")]
    public async Task AStateOfAVersionThatIsNotKnownIsNotTakenForAnother(string saved)
    {
        _test.Restore(TillMessage.Kind, "a", saved);

        var asked = await _test.Get(TillMessage.Kind, "a").GetSalesAsync(Cancellation, TimeSpan.FromMilliseconds(200));

        Assert.IsNotType<AskOutcome<TillState>.Replied>(asked);
        Assert.NotEmpty(await _test.TakeFailuresAsync(Cancellation));
    }

    [Fact]
    public async Task AProjectionReadsTheEventsOfEachVersion()
    {
        _test.Restore(TillEvent.Stream, "a", """{"Sold":{"coins":5}}""");
        _test.Serve(TakingsMessage.Kind, _ => new Takings());
        _test.Restore(TillEvent.Stream, "a", """{"Sold":{"coins":1}}""");
        (await _test.Get(TillMessage.Kind, "a").SellAsync(new Sale("something", 2), Cancellation)).Require();

        await _test.SettleAsync(Cancellation);

        Assert.Equal(8, (await _test.Get(TakingsMessage.Kind, "something").GetTakingsAsync(Cancellation)).Require());
    }

    [Fact]
    public void AMessageSaysTheVersionOfWhatItHoldsAndIsReadFromAnOlderOne()
    {
        Assert.Equal("""{"Sell":{"sale":{"$version":2,"what":"tea","coins":2}}}""", Encoding.UTF8.GetString(TillMessage.Kind.Encode(new Sell(new Sale("tea", 2)))));

        var decoded = Assert.IsType<DecodeOutcome<TillMessage>.Decoded>(TillMessage.Kind.Decode("""{"Sell":{"sale":{"coins":2}}}"""u8.ToArray()));
        Assert.Equal(new Sell(new Sale("something", 2)), decoded.Message.Value);
    }

    [Fact]
    public async Task AStateIsRestoredOnlyBeforeTheActorHasOne()
    {
        (await _test.Get(TillMessage.Kind, "a").SellAsync(new Sale("tea", 2), Cancellation)).Require();

        var error = Assert.Throws<InvalidOperationException>(() => _test.Restore(TillMessage.Kind, "a", """{"coins":5}"""));

        Assert.Contains("'/tills/a' has a state already", error.Message, StringComparison.Ordinal);
    }
}

namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>What is generated for an actor's <c>HandleReply</c> methods, and which are refused.</summary>
public sealed class HandleReplyTests
{
    private const string Buy = "private static void Handle(Buy buy) { }";

    [Fact]
    public void EachReplyIsReadWithItsRequestAndGivenToItsMethod()
    {
        var run = GeneratorRun.Of(Buyer(Buy + """
            private void HandleReply(Quote quote, Price reply, IActorContext<BuyerMessage> context, SellerId from) { }
            private ValueTask HandleReply(Order order, bool isTaken) => default;
            """));

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains("HandlesReplyTo(string kind, string request) => (kind, request) is (\"sellers\", \"Quote\") or (\"sellers\", \"Order\");", run.Generated, StringComparison.Ordinal);
        Assert.Contains("return HandleReply(reply.ReadRequest(", run.Generated, StringComparison.Ordinal);
    }

    [Fact]
    public void ARequestOfTwoKindsHasItsReplyHandledFromEither()
    {
        var run = GeneratorRun.Of(Buyer(Buy + "private void HandleReply(Quote quote, Price reply) { }")
            + """[WireProtocol<int>("agents")] public union AgentMessage(Quote);""");

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains("is (\"sellers\", \"Quote\") or (\"agents\", \"Quote\")", run.Generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private void HandleReply(Quote quote) { }", "must take the request and its reply first, everything by value, and not be generic")]
    [InlineData("private void HandleReply(Quote quote, int reply) { }", "must take Quote's reply second, which is Price, but takes int")]
    [InlineData("private void HandleReply(Buy buy, int reply) { }", "must take a request first, but Buy has no one reply; it must implement IRequest<TReply>")]
    [InlineData("private int HandleReply(Quote quote, Price reply) => 0;", "must return void or ValueTask, as nobody waits for what it returns")]
    [InlineData("private void HandleReply(Quote quote, Price reply, string from) { }", "may take the SellerId of the actor that replied and IActorContext<BuyerMessage> after the reply, but takes string")]
    [InlineData("private void HandleReply(Quote quote, Price reply, SellerId from, SellerId again) { }", "must not take the same thing twice")]
    [InlineData("private void HandleReply(Near near, int reply) { }", "is for Near, which must be a case of a wire protocol in its own namespace")]
    [InlineData("private void HandleReply(Order order, bool reply) { } private void HandleReply(Order order, bool reply, SellerId from) { }", "for Order must be declared once, but is declared again here")]
    public void AMethodThatCouldNotBeGivenAReplyIsReported(string method, string problem)
    {
        var reported = Assert.Single(GeneratorRun.Of(Buyer(Buy + method)).Reported);

        Assert.Equal("ACT004", reported.Id);
        Assert.Equal("HandleReply " + problem, reported.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void AnActorThatKeepsNoStateCannotHandleReplies()
    {
        var run = GeneratorRun.Of(Protocols + $$"""
            public sealed partial class Buyer : IActor<BuyerMessage>
            {
                {{Buy}}
                private void HandleReply(Order order, bool isTaken) { }
            }
            """);

        Assert.StartsWith("HandleReply needs the actor to keep its state", Assert.Single(run.Reported).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private const string Protocols = """
        public sealed record SellerId(string Value);
        public sealed record Price(decimal Amount);
        public sealed record Quote(string Item) : IRequest<Price>;
        public sealed record Order(string Item) : IRequest<bool>;
        [WireProtocol<SellerId>("sellers")]
        public union SellerMessage(Quote, Order);
        public sealed record Near : IRequest<int>;
        public sealed record Buy(string Item);
        public union BuyerMessage(Buy);
        public sealed record BuyerState(int Count);

        """;

    private static string Buyer(string members) => Protocols + $$"""
        public sealed partial class Buyer : IActor<BuyerMessage>, IStateful<BuyerState>
        {
            public BuyerState State { get; private set; } = new(0);
            {{members}}
        }

        """;
}

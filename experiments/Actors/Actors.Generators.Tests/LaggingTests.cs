namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>What a projection answers may be old, so an actor should not change its state by it.</summary>
public sealed class LaggingTests
{
    private const string Before = """
        public sealed record Sold(int Count);
        [EventStream<string>("order-events")] public union OrderEvent(Sold);
        public sealed record GetSales : IQuestion<int>;
        [Projection<string>("item-sales")] public union SalesMessage(GetSales);
        public sealed record GetStock : IQuestion<int>;
        [WireProtocol<string>("stock")] public union StockMessage(GetStock);
        public sealed record Buy(int Count);
        public sealed record Counted(int Count);
        public sealed record HowMany : IRequest<int>;
        public sealed record Peek : IQuestion<int>;
        public union ShopMessage(Buy, Counted, HowMany, Peek);
        public sealed record ShopState(int Count);

        """;

    [Theory]
    [InlineData("[MayWait] private async Task Use(ISavedContext<ShopMessage> context) => State = new ShopState((await _sales.GetSalesAsync()).Require());", true)]
    [InlineData("[MayWait, MayLag] private async Task Use(ISavedContext<ShopMessage> context) => State = new ShopState((await _sales.GetSalesAsync()).Require());", false)]
    [InlineData("private void Use(ISavedContext<ShopMessage> context) => context.Run(async stopping => (await _sales.GetSalesAsync(stopping)).Require(), count => new Counted(count));", true)]
    [InlineData("[MayLag] private void Use(ISavedContext<ShopMessage> context) => context.Run(async stopping => (await _sales.GetSalesAsync(stopping)).Require(), count => new Counted(count));", false)]
    [InlineData("private void Use(ISavedContext<ShopMessage> context) => context.To(SalesMessage.Kind, \"a\").GetSales(); private void HandleReply(GetSales request, int reply) { }", true)]
    [InlineData("private void Use(ISavedContext<ShopMessage> context) => context.Run(async stopping => (await _stock.GetStockAsync(stopping)).Require(), count => new Counted(count));", false)]
    [InlineData("private void Use(ISavedContext<ShopMessage> context, IReplyTo<int> replyTo) => context.Run(replyTo, async stopping => (await _sales.GetSalesAsync(stopping)).Require());", false)]
    [InlineData("private void Use(IReplyTo<int> replyTo) => _sales.ForwardGetSales(replyTo);", false)]
    public async Task AnAnswerThatLagsIsNotForAChange(string use, bool isReported)
    {
        var reported = await AnalyzerRun.OfAsync(Before + Shop("private int Handle(Peek peek) => State.Count;" + use));

        Assert.Equal(isReported ? 1 : 0, reported.Count);
        Assert.All(reported, each => Assert.StartsWith("ACT021 The answer of SalesMessage lags behind the events", each, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AQuestionMayGoByItAsItChangesNothing() =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Shop("[MayWait] private async ValueTask<int> Handle(Peek peek) => (await _sales.GetSalesAsync()).Require();")));

    [Fact]
    public async Task AnActorThatKeepsNoStateMayGoByIt() =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Shop(
            "private int Handle(Peek peek) => 1; [MayWait] private async Task Use() => _ = await _sales.GetSalesAsync();")
            .Replace("ISavedActor<ShopMessage, ShopState>", "IActor<ShopMessage>", StringComparison.Ordinal)));

    private static string Shop(string more) => $$"""
        public sealed partial class Shop(IActorRef<SalesMessage> sales, IActorRef<StockMessage> stock) : ISavedActor<ShopMessage, ShopState>
        {
            private readonly IActorRef<SalesMessage> _sales = sales;
            private readonly IActorRef<StockMessage> _stock = stock;
            public ShopState State { get; private set; } = new(0);
            private void Handle(Buy buy) => State = new ShopState(buy.Count);
            private void Handle(Counted counted) => State = new ShopState(counted.Count);
            private int Handle(HowMany request) => State.Count;
            {{more}}
        }
        """;
}

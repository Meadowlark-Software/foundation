namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>What an actor of each role can do is all that its context has, so the rest does not compile.</summary>
public sealed class RoleTests
{
    private const string Protocols = """
        using System.Collections.Generic;
        public sealed record Sold(int Count);
        [EventStream<string>("order-events")] public union OrderEvent(Sold);
        public sealed record Restock(int Count);
        public sealed record GetStock : IQuestion<int>;
        public sealed record Take(int Count) : IRequest<bool>;
        [WireProtocol<string>("stock")] public union StockMessage(Restock, GetStock, Take);
        public sealed record StockState(int Count);
        public sealed record GetSales(string Region) : IQuestion<int>;
        [Projection<string>("sales")] public union SalesMessage(GetSales);
        public sealed record Sales(int Count);

        """;

    [Theory]
    [InlineData("context.To(StockMessage.Kind, \"b\").Restock(1);", true)]
    [InlineData("context.To(StockMessage.Kind, \"b\").Take(1);", true)]
    [InlineData("context.Remind(new Restock(1), System.TimeSpan.FromDays(1));", true)]
    [InlineData("context.To(StockMessage.Kind, 1).Restock(1);", false)]
    [InlineData("context.To(StockMessage.Kind, \"b\").Tell(new Restock(1));", false)]
    [InlineData("context.To(StockMessage.Kind, \"b\").TakeAsync(1);", false)]
    [InlineData("context.Schedule(new Restock(1), System.TimeSpan.FromDays(1));", false)]
    [InlineData("context.Stop();", false)]
    [InlineData("context.Self.Tell(new Restock(1));", false)]
    public void ASavedActorHasOnlyWhatIsSafe(string statement, bool compiles)
    {
        var run = GeneratorRun.Of(Protocols + $$"""
            public sealed partial class Stock : ISavedActor<StockMessage, StockState>
            {
                public StockState State { get; private set; } = new(0);
                private void Handle(Restock restock, ISavedContext<StockMessage> context) { {{statement}} }
                private int Handle(GetStock request) => State.Count;
                private bool Handle(Take take) => false;
                private void HandleReply(Take take, bool isTaken) { }
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Equal(compiles, run.CompileErrors.Count == 0);
    }

    [Fact]
    public void AWorkerThatKeepsAStateIsToldWhatToBeInstead()
    {
        var reported = Assert.Single(GeneratorRun.Of(Protocols + """
            public sealed partial class Stock : IActor<StockMessage>, IStateful<StockState>
            {
                public StockState State { get; private set; } = new(0);
                private void Handle(Restock restock) { }
                private int Handle(GetStock request) => State.Count;
                private bool Handle(Take take) => false;
            }
            """).Reported);

        Assert.Equal("ACT003", reported.Id);
        Assert.Contains("ISavedActor<", reported.GetMessage(null), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReactionWithNoMessagesNeedsNoProtocol()
    {
        const string Reaction = """
            [Reaction<string>("suppliers")]
            public sealed partial class Supplier : IReaction<OrderEvent>
            {
                public static IEnumerable<string> KeysOf(OrderEvent given) => ["a"];
                private void Handle(OrderEvent given, ISavedContext context) => context.To(StockMessage.Kind, "a").Restock(1);
            }
            public static class Use { public static void Serve(IActorNode node) => node.Serve(Supplier.Kind, _ => new Supplier()); }
            """;

        Assert.Empty(await AnalyzerRun.OfAsync(Protocols + Reaction));
        var reported = Assert.Single(GeneratorRun.Of(Protocols + Reaction.Replace("[Reaction<string>(\"suppliers\")]", string.Empty, StringComparison.Ordinal)).Reported);
        Assert.Contains("must be marked with [Reaction<TKey>(\"its-kind\")]", reported.GetMessage(null), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("(await stock.RestockAsync(1)).Require();", true)]
    [InlineData("(await stock.TakeAsync(1, timeout: System.TimeSpan.FromDays(1))).Require();", true)]
    [InlineData("stock.Tell(new Restock(1));", true)]
    [InlineData("stock.Restock(1);", false)]
    [InlineData("(await sales.GetSalesAsync(\"north\", after: stock)).Require();", true)]
    [InlineData("(await sales.GetSalesAsync(\"north\")).Require();", true)]
    [InlineData("(await stock.GetStockAsync(after: stock)).Require();", false)]
    [InlineData("await foreach (int count in stock.FollowStock(default)) { }", true)]
    [InlineData("await foreach (int count in sales.FollowSales(\"north\", default)) { }", true)]
    [InlineData("await foreach (var isTaken in stock.FollowTake(1, default)) { }", false)]
    [InlineData("await foreach (int count in stock.FollowStock()) { }", false)]
    public void TheShortestCallWaitsAndOnlyAProjectionCanCatchUpFirstAndOnlyAQuestionIsFollowed(string statement, bool compiles)
    {
        var run = GeneratorRun.Of(Protocols + $$"""
            public static class Use
            {
                public static async Task OfAsync(IActorNode node)
                {
                    var stock = node.Get(StockMessage.Kind, "a");
                    var sales = node.Get(SalesMessage.Kind, "a");
                    {{statement}}
                    await Task.Yield();
                }
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Equal(compiles, run.CompileErrors.Count == 0);
    }
}

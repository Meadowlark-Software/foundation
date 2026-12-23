namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class EventTests
{
    private const string Events = """
        using System.Collections.Generic;
        public sealed record Sold(string Item, int Count);
        public sealed record Returned(string Item);
        [EventStream<int>("order-events")] public union OrderEvent(Sold, Returned);
        public sealed record GetSales : IQuestion<int>;
        public sealed record Sales(int Count);

        """;

    private const string Protocol = """
        [WireProtocol<string>("item-sales")] public union SalesMessage(OrderEvent, GetSales);

        """;

    private const string Handlers = """
            public Sales State { get; private set; } = new(0);
            public static IEnumerable<string> KeysOf(OrderEvent given) => ["a"];
            private void Handle(OrderEvent given) => State = given switch
            {
                Sold sold => new Sales(State.Count + sold.Count),
                Returned => new Sales(State.Count - 1),
            };
            private int Handle(GetSales request) => State.Count;
        """;

    [Fact]
    public void AUnionOfEventsGetsAStreamAndAProjectionReadsIt()
    {
        var run = GeneratorRun.Of(Events + Protocol + Class("IProjection<OrderEvent, string>") + """
            public static class Use
            {
                public static string Name => OrderEvent.Stream.Name;
                public static void Serve(IActorNode node) => node.Serve(SalesMessage.Kind, OrderEvent.Stream, _ => new ItemSales());
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains(".ReadsFromTheFirst => true;", run.Generated, StringComparison.Ordinal);
        Assert.Contains("stream: \"order-events\"", run.Generated, StringComparison.Ordinal);
    }

    [Fact]
    public void AReactionDoesNotReadFromTheFirst()
    {
        var run = GeneratorRun.Of(Events + Protocol + Class("IReaction<OrderEvent, string>"));

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains(".ReadsFromTheFirst => false;", run.Generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("node.Get(OrderEvent.Stream, 1)")]
    [InlineData("context.Publish(OrderEvent.Stream, \"1\", new Returned(\"a\"))")]
    [InlineData("context.Publish(OrderEvent.Stream, 1, new GetSales())")]
    [InlineData("node.Serve(SalesMessage.Kind, OrderEvent.Stream, _ => new NoReader())")]
    public void AStreamIsNoActorAndTakesOnlyItsOwnEventsAndReaders(string wrong)
    {
        const string Use = """
            public sealed class NoReader { }
            public static class Use
            {
                public static void Do(IActorNode node, IActorContext<SalesMessage> context) { WRONG; }
            }
            """;

        var run = GeneratorRun.Of(Events + Protocol + Use.Replace("WRONG", wrong, StringComparison.Ordinal));
        Assert.NotEmpty(run.CompileErrors);

        var right = GeneratorRun.Of(Events + Protocol + Use.Replace("WRONG", "context.Publish(OrderEvent.Stream, 1, new Returned(\"a\"))", StringComparison.Ordinal));
        Assert.Empty(right.CompileErrors);
    }

    [Fact]
    public void AnEventHasNoReply() =>
        AssertReported("ACT005", "Asked is an event, which nobody replies to", """
            public sealed record Asked : IRequest<int>;
            [EventStream<int>("asks")] public union AskEvent(Asked);
            """);

    [Fact]
    public void AStreamIsAUnion() =>
        AssertReported("ACT005", "Single must be a union to be a stream of events", """
            [EventStream<int>("singles")] public readonly record struct Single(int Count);
            """);

    [Fact]
    public void TheEventsMustBeACaseOfTheProtocol() =>
        AssertReported("ACT018", "SalesMessage must have OrderEvent as a case", Events + """
            [WireProtocol<string>("item-sales")] public union SalesMessage(GetSales);
            public sealed partial class ItemSales : IActor<SalesMessage>, IStateful<Sales>, IProjection<OrderEvent, string>
            {
                public Sales State { get; private set; } = new(0);
                public static IEnumerable<string> KeysOf(OrderEvent given) => ["a"];
                private int Handle(GetSales request) => State.Count;
            }
            """);

    [Fact]
    public void AProjectionKeepsItsState() =>
        AssertReported("ACT018", "must keep what it works out", Events + Protocol + Class("IProjection<OrderEvent, string>").Replace("IStateful<Sales>, ", string.Empty, StringComparison.Ordinal));

    [Fact]
    public void AProjectionTakesNoOtherMessageThatChangesIt() =>
        AssertReported("ACT018", "but Reset is no IQuestion<TReply>", Events + """
            public sealed record Reset;
            [WireProtocol<string>("item-sales")] public union SalesMessage(OrderEvent, GetSales, Reset);

            """ + Class("IProjection<OrderEvent, string>", "private void Handle(Reset reset) => State = new Sales(0);"));

    [Fact]
    public void AProjectionGetsNoContext() =>
        AssertReported("ACT018", "but Handle takes one", Events + Protocol + Class("IProjection<OrderEvent, string>")
            .Replace("Handle(OrderEvent given)", "Handle(OrderEvent given, IActorContext<SalesMessage> context)", StringComparison.Ordinal));

    [Fact]
    public void AnActorReadsOneStream() =>
        AssertReported("ACT018", "must read one union of events", Events + Protocol + Class("IProjection<OrderEvent, string>, IReaction<OrderEvent, string>"));

    [Fact]
    public void AStreamIsRecordedAndAnEventThatIsGoneIsReported()
    {
        var shapes = GeneratorRun.Of(Events).Shapes;
        Assert.Contains("stream order-events: OrderEvent", shapes);
        Assert.Contains("key order-events: int32", shapes);
        Assert.Contains("union OrderEvent Sold: Sold", shapes);

        Assert.DoesNotContain("ACT010", GeneratorRun.Of(Events, shapes).ReportedIds);
        Assert.Contains("ACT010", GeneratorRun.Of(Events.Replace("OrderEvent(Sold, Returned)", "OrderEvent(Sold)", StringComparison.Ordinal), shapes).ReportedIds);
        Assert.Contains("ACT010", GeneratorRun.Of(Events.Replace("[EventStream<int>(\"order-events\")]", string.Empty, StringComparison.Ordinal), shapes).ReportedIds);
    }

    private static string Class(string reads, string more = "") => $$"""
        public sealed partial class ItemSales : IActor<SalesMessage>, IStateful<Sales>, {{reads}}
        {
        {{Handlers}}
            {{more}}
        }

        """;

    private static void AssertReported(string id, string text, string source) =>
        Assert.Contains(GeneratorRun.Of(source).Reported, reported => reported.Id == id && reported.GetMessage(null).Contains(text, StringComparison.Ordinal));
}

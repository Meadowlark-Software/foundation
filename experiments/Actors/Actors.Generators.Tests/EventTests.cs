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
        [Projection<string>("item-sales")] public union SalesMessage(GetSales);

        """;

    private const string ReactionProtocol = """
        [WireProtocol<string>("item-sales")] public union SalesMessage(GetSales);

        """;

    private const string Projection = "IProjection<OrderEvent, SalesMessage, Sales>";
    private const string Reaction = "ISavedActor<SalesMessage, Sales>, IReaction<OrderEvent>";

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
        var run = GeneratorRun.Of(Events + Protocol + Class() + """
            public static class Use
            {
                public static string Name => OrderEvent.Stream.Name;
                public static void Serve(IActorNode node) => node.Serve(SalesMessage.Kind, _ => new ItemSales());
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains("isFromTheFirst: true", run.Generated, StringComparison.Ordinal);
    }

    [Fact]
    public void AReactionDoesNotReadFromTheFirst()
    {
        var run = GeneratorRun.Of(Events + ReactionProtocol + Class(Reaction));

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains("isFromTheFirst: false", run.Generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("node.Get(OrderEvent.Stream, 1)")]
    [InlineData("context.Publish(OrderEvent.Stream, 1, new Returned(\"a\"))")]
    [InlineData("context.Publish(OrderEvent.Stream, new GetSales())")]
    [InlineData("node.Serve(SalesMessage.Kind, _ => new NoReader())")]
    public void AStreamIsNoActorAndTakesOnlyItsOwnEventsAndReaders(string wrong)
    {
        const string Use = """
            public sealed class NoReader { }
            public static class Use
            {
                public static void Do(IActorNode node, ISavedContext<SalesMessage> context) { WRONG; }
            }
            """;

        var run = GeneratorRun.Of(Events + Protocol + Use.Replace("WRONG", wrong, StringComparison.Ordinal));
        Assert.NotEmpty(run.CompileErrors);

        var right = GeneratorRun.Of(Events + Protocol + Use.Replace("WRONG", "context.Publish(OrderEvent.Stream, new Returned(\"a\"))", StringComparison.Ordinal));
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
    public void EventsAreNoCaseOfAProtocol() =>
        AssertReported("ACT005", "OrderEvent", Events + """
            [WireProtocol<string>("item-sales")] public union SalesMessage(OrderEvent, GetSales);
            """);

    [Theory]
    [InlineData("[WireProtocol<string>(\"item-sales\")] public union SalesMessage(GetSales);", Projection, "[Projection<")]
    [InlineData("[Projection<string>(\"item-sales\")] public union SalesMessage(GetSales);", Reaction, "SalesMessage must be marked with [WireProtocol<TKey>")]
    public void TheAttributeOfTheProtocolGoesWithTheRole(string protocol, string role, string text) =>
        AssertReported("ACT018", text, Events + protocol + Class(role));

    [Fact]
    public void AProjectionTakesNoOtherMessageThatChangesIt() =>
        AssertReported("ACT018", "but Reset is no IQuestion<TReply>", Events + """
            public sealed record Reset;
            [Projection<string>("item-sales")] public union SalesMessage(GetSales, Reset);

            """ + Class(more: "private void Handle(Reset reset) => State = new Sales(0);"));

    [Fact]
    public void AProjectionGetsNoContext() =>
        AssertReported("ACT018", "but Handle takes one", Events + Protocol + Class()
            .Replace("Handle(OrderEvent given)", "Handle(OrderEvent given, ISavedContext<SalesMessage> context)", StringComparison.Ordinal));

    [Theory]
    [InlineData("KeysOf(OrderEvent given)", "Handle(OrderEvent given, EventInfo<int> info)")]
    [InlineData("KeysOf(OrderEvent given, EventInfo<int> info)", "Handle(OrderEvent given)")]
    [InlineData("KeysOf(OrderEvent given, EventInfo<int> info)", "Handle(OrderEvent given, EventInfo<int> info)")]
    public async Task AReaderMayTakeWhatIsKnownOfAnEvent(string keys, string handle)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Events + Protocol + Reader(Projection, keys, handle)));
        Assert.Empty(await AnalyzerRun.OfAsync(Events + ReactionProtocol + Reader(Reaction, keys, handle)));
        Assert.Empty(await AnalyzerRun.OfAsync(Events + ReactionProtocol + Reader(Reaction, keys, "Handle(OrderEvent given, ISavedContext<SalesMessage> context, EventInfo<int> info)")));
    }

    [Theory]
    [InlineData("static string[] KeysOf(OrderEvent given)")]
    [InlineData("private static List<string> KeysOf(OrderEvent given)")]
    [InlineData("internal static IReadOnlyList<string> KeysOf(OrderEvent given)")]
    public void KeysMayBeInAnyListAndNeedNotBePublic(string keys)
    {
        var run = GeneratorRun.Of(Events + Protocol + Class().Replace("public static IEnumerable<string> KeysOf(OrderEvent given)", keys, StringComparison.Ordinal));

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData("", "ACT018 ItemSales must say which actors are given an event, by 'static IEnumerable<string> KeysOf(OrderEvent given)'")]
    [InlineData("static IEnumerable<string> KeysOf(OrderEvent given) => []; static IEnumerable<string> KeysOf(OrderEvent given, EventInfo<int> info) => [];", "ACT018 ItemSales must have one KeysOf")]
    [InlineData("IEnumerable<string> KeysOf(OrderEvent given) => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<string> KeysOf<T>(OrderEvent given) => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<string> KeysOf() => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<string> KeysOf(ref OrderEvent given) => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<string> KeysOf(Sold given) => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<string> KeysOf(OrderEvent given, int count) => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<int> KeysOf(OrderEvent given) => [];", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static string KeysOf(OrderEvent given) => \"a\";", "ACT018 ItemSales must declare KeysOf as")]
    [InlineData("static IEnumerable<string> KeysOf(OrderEvent given, EventInfo<string> info) => [];", "ACT018 ItemSales has a KeysOf that takes Meadowlark.Foundation.Actors.EventInfo<string>, but each OrderEvent is about one int; take an EventInfo<int>")]
    public void AKeysOfThatCouldNotBeCalledIsReported(string keys, string expected)
    {
        var reported = Assert.Single(GeneratorRun.Of(Events + Protocol + Class()
            .Replace("public static IEnumerable<string> KeysOf(OrderEvent given) => [\"a\"];", keys, StringComparison.Ordinal)).Reported);

        Assert.StartsWith(expected, $"{reported.Id} {reported.GetMessage(null)}", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Handle(OrderEvent given, EventInfo<string> info)", "Handle takes Meadowlark.Foundation.Actors.EventInfo<string>, but each OrderEvent is about one int; take an EventInfo<int>")]
    [InlineData("Handle(OrderEvent given, EventInfo<int> info, EventInfo<int> more)", "Handle must not take the same thing twice")]
    public void AHandlerThatTakesWhatIsKnownWronglyIsReported(string handle, string expected)
    {
        var reported = Assert.Single(GeneratorRun.Of(Events + ReactionProtocol + Reader(Reaction, "KeysOf(OrderEvent given)", handle)).Reported);

        Assert.Equal("ACT004", reported.Id);
        Assert.Equal(expected, reported.GetMessage(null));
    }

    [Fact]
    public void AnotherMessageHasNoEventInfo() =>
        AssertReported("ACT004", "which is known only of the events that a projection or reaction reads, but GetSales is a message", Events + ReactionProtocol + Class(Reaction)
            .Replace("Handle(GetSales request)", "Handle(GetSales request, EventInfo<int> info)", StringComparison.Ordinal));

    [Fact]
    public void AnActorReadsOneStream() =>
        AssertReported("ACT018", "must read one union of events", Events + ReactionProtocol + """
            [EventStream<int>("other-events")] public union OtherEvent(Sold);

            """ + Class($"{Reaction}, IReaction<OtherEvent>"));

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

    private static string Class(string role = Projection, string more = "") => $$"""
        public sealed partial class ItemSales : {{role}}
        {
        {{Handlers}}
            {{more}}
        }

        """;

    private static string Reader(string role, string keys, string handle) => Class(role)
        .Replace("KeysOf(OrderEvent given)", keys, StringComparison.Ordinal)
        .Replace("Handle(OrderEvent given)", handle, StringComparison.Ordinal);

    private static void AssertReported(string id, string text, string source) =>
        Assert.Contains(GeneratorRun.Of(source).Reported, reported => reported.Id == id && reported.GetMessage(null).Contains(text, StringComparison.Ordinal));
}

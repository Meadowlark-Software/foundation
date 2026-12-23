namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>An actor publishes events about itself, and nobody else does.</summary>
public sealed class PublisherTests
{
    private const string Events = """
        public readonly record struct OrderId(string Value);
        public sealed record Placed(int Count);
        [EventStream<OrderId>("order-events")] public union OrderEvent(Placed);
        public sealed record Place(int Count);
        public sealed record OrderState(int Count);
        [WireProtocol<OrderId>("orders")] public union OrderMessage(Place);

        """;

    private const string Order = """
        public sealed partial class Order : ISavedActor<OrderMessage, OrderState>, IPublisher<OrderEvent>
        {
            public OrderState State { get; private set; } = new(0);
            private void Handle(Place place, ISavedContext<OrderMessage> context) => context.Publish(new Placed(place.Count));
        }

        """;

    [Fact]
    public async Task AnActorPublishesWithOnlyTheEvent()
    {
        var run = GeneratorRun.Of(Events + Order);

        Assert.Contains("context.Publish(global::OrderEvent.Stream, published)", run.Generated, StringComparison.Ordinal);
        Assert.Empty(await AnalyzerRun.OfAsync(Events + Order));
    }

    [Theory]
    [InlineData("new Place(1)")]
    [InlineData("new OrderId(\"b\"), new Placed(1)")]
    [InlineData("OrderEvent.Stream, new OrderId(\"b\"), new Placed(1)")]
    public void NeitherAnotherKeyNorAnotherMessageCompiles(string given) =>
        Assert.NotEmpty(GeneratorRun.Of(Events + Order.Replace("new Placed(place.Count)", given, StringComparison.Ordinal)).CompileErrors);

    [Fact]
    public void AnActorThatDoesNotSayItPublishesCannot() =>
        Assert.NotEmpty(GeneratorRun.Of(Events + Order.Replace(", IPublisher<OrderEvent>", string.Empty, StringComparison.Ordinal)).CompileErrors);

    [Theory]
    [InlineData("[WireProtocol<OrderId>(\"orders\")]", "[WireProtocol<string>(\"orders\")]", "each of which is about one OrderId, but is itself found by String")]
    [InlineData("[WireProtocol<OrderId>(\"orders\")]", "", "OrderMessage be marked with [WireProtocol<OrderId>]")]
    [InlineData("[EventStream<OrderId>(\"order-events\")]", "", "must be a union marked with [EventStream<TKey>]")]
    [InlineData("ISavedActor<OrderMessage, OrderState>, ", "IActor<OrderMessage>, ", "ISavedActor")]
    public void WhatCannotPublishAboutItselfIsReported(string right, string wrong, string text) =>
        Assert.Contains(
            GeneratorRun.Of((Events + Order).Replace(right, wrong, StringComparison.Ordinal)).Reported,
            reported => reported.Id == "ACT019" && reported.GetMessage(null).Contains(text, StringComparison.Ordinal));

    [Fact]
    public async Task ASecondClassThatPublishesTheSameEventsIsReported()
    {
        var reported = await AnalyzerRun.OfAsync(Events + Order + """
            public sealed record Return(int Count);
            [WireProtocol<OrderId>("returns")] public union ReturnMessage(Return);
            public sealed partial class Returns : ISavedActor<ReturnMessage, OrderState>, IPublisher<OrderEvent>
            {
                public OrderState State { get; private set; } = new(0);
                private void Handle(Return given, ISavedContext<ReturnMessage> context) => context.Publish(new Placed(given.Count));
            }
            """);

        Assert.StartsWith("ACT019 Returns publishes OrderEvent, but so does Order", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishingWithoutSayingSoIsReported()
    {
        var reported = await AnalyzerRun.OfAsync(Events + Order
            .Replace(", IPublisher<OrderEvent>", string.Empty, StringComparison.Ordinal)
            .Replace("Publish(new", "Publish(OrderEvent.Stream, new", StringComparison.Ordinal));

        Assert.StartsWith("ACT019 This publishes OrderEvent without saying so", Assert.Single(reported), StringComparison.Ordinal);
    }
}

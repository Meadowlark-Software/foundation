namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>A projection must come out the same whenever it is worked out again.</summary>
public sealed class ProjectionTests
{
    private const string Before = """
        using System;
        using System.Collections.Generic;
        public sealed record Sold(string Item, int Count);
        public sealed record Returned(string Item);
        [EventStream<int>("order-events")] public union OrderEvent(Sold, Returned);
        public sealed record GetSales : IQuestion<int>;
        public sealed record Sales(long Count);
        [Projection<string>("item-sales")] public union SalesMessage(GetSales);
        public static class Shared { public static int Count; public static readonly int Limit = 3; }

        """;

    [Theory]
    [InlineData("DateTimeOffset.UtcNow.Ticks", "DateTimeOffset.UtcNow")]
    [InlineData("DateTime.Now.Ticks", "DateTime.Now")]
    [InlineData("TimeProvider.System.GetTimestamp()", "TimeProvider.System")]
    [InlineData("Guid.NewGuid().ToString().Length", "Guid.NewGuid")]
    [InlineData("Random.Shared.Next()", "Random.Shared")]
    [InlineData("new Random().Next()", "Random")]
    [InlineData("\"a\".GetHashCode()", "GetHashCode")]
    [InlineData("Shared.Count", "Count, which is shared and can change")]
    [InlineData("Later()", "DateTimeOffset.UtcNow")]
    [InlineData("Now", "DateTimeOffset.UtcNow")]
    [InlineData("new Func<long>(Later)()", "DateTimeOffset.UtcNow")]
    [InlineData("new Func<long>(() => DateTime.Now.Ticks)()", "DateTime.Now")]
    public async Task WhatDiffersEachTimeIsReportedInTheHandler(string value, string named)
    {
        var reported = await AnalyzerRun.OfAsync(Before + Class(value: value));

        Assert.NotEmpty(reported);
        Assert.All(reported, each => Assert.StartsWith("ACT018 ItemSales is a projection, which must come out the same", each, StringComparison.Ordinal));
        Assert.Contains(reported, each => each.Contains($"but uses {named};", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("keys")]
    [InlineData("initial")]
    [InlineData("constructor")]
    public async Task ItIsReportedInAllThatAnEventGoesThrough(string where)
    {
        const string Now = "DateTimeOffset.UtcNow.Ticks";

        var reported = await AnalyzerRun.OfAsync(Before + Class(
            keys: where == "keys" ? $"{Now}.ToString()" : "\"a\"",
            initial: where == "initial" ? Now : "0",
            more: where == "constructor" ? $"public ItemSales() {{ State = new Sales({Now}); }}" : string.Empty));

        Assert.Contains("DateTimeOffset.UtcNow", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("State.Count + 1")]
    [InlineData("Shared.Limit")]
    [InlineData("DateTimeOffset.UnixEpoch.AddDays(1).Ticks")]
    [InlineData("Guid.Parse(\"00000000-0000-0000-0000-000000000000\").ToString().Length")]
    public async Task WhatIsTheSameEachTimeIsLeftAlone(string value) =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Class(value: value)));

    [Fact]
    public async Task AQuestionMayUseTheTimeAsItChangesNothing() =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Class(answer: "DateTimeOffset.UtcNow.Year")));

    [Fact]
    public async Task AReactionMayUseTheTime() =>
        Assert.Empty(await AnalyzerRun.OfAsync((Before + Class(value: "DateTimeOffset.UtcNow.Ticks"))
            .Replace("IProjection<OrderEvent, SalesMessage, Sales>", "ISavedActor<SalesMessage, Sales>, IReaction<OrderEvent>", StringComparison.Ordinal)
            .Replace("[Projection<", "[WireProtocol<", StringComparison.Ordinal)));

    [Theory]
    [InlineData("private readonly TimeProvider _time; public ItemSales(string item, TimeProvider time) { _time = time; }", "but also takes System.TimeProvider time")]
    [InlineData("public ItemSales(IActorNode node) { }", "IActorNode node")]
    [InlineData("public ItemSales(int limit) { }", "int limit")]
    public void AProjectionIsMadeFromItsKeyAlone(string constructor, string text)
    {
        var reported = Assert.Single(GeneratorRun.Of(Before + Class(more: constructor)).Reported);

        Assert.Equal("ACT018", reported.Id);
        Assert.Contains(text, reported.GetMessage(null), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProjectionMayTakeItsKey() =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Class(more: "private readonly string _item; public ItemSales(string item) { _item = item; }")));

    [Fact]
    public void AProjectionDoesNotWait()
    {
        var reported = Assert.Single(GeneratorRun.Of(Before + Class()
            .Replace("private void Handle(OrderEvent given) => State = new Sales(1);", "private ValueTask Handle(OrderEvent given) { State = new Sales(1); return default; }", StringComparison.Ordinal)).Reported);

        Assert.Equal("ACT018", reported.Id);
        Assert.Contains("its handler can wait for something else", reported.GetMessage(null), StringComparison.Ordinal);
    }

    private static string Class(string value = "1", string answer = "(int)State.Count", string keys = "\"a\"", string initial = "0", string more = "") => $$"""
        public sealed partial class ItemSales : IProjection<OrderEvent, SalesMessage, Sales>
        {
            public Sales State { get; private set; } = new({{initial}});
            public static IEnumerable<string> KeysOf(OrderEvent given) => [{{keys}}];
            private void Handle(OrderEvent given) => State = new Sales({{value}});
            private int Handle(GetSales request) => {{answer}};
            private static long Later() => Now;
            private static long Now => DateTimeOffset.UtcNow.Ticks;
            {{more}}
        }
        """;
}

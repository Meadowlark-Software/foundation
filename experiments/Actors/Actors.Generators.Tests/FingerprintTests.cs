namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>A change to how a projection works out its state is noticed, and one that makes no difference to it is not.</summary>
public sealed class FingerprintTests
{
    private const string Handler = "private void Handle(OrderEvent given) => State = new Sales(State.Count + Worth(given));";
    private const string Helper = "private static int Worth(OrderEvent given) => given switch { Sold sold => sold.Count * Factor };";
    private const string Factor = "private const int Factor = 2;";
    private const string Keys = "public static IEnumerable<string> KeysOf(OrderEvent given) => [\"a\"];";
    private const string First = "public Sales State { get; private set; } = new(0);";
    private const string Answer = "private int Handle(GetSales request) => Shown();";
    private const string Shown = "private int Shown() => State.Count;";
    private const string Made = "public ItemSales(string item) { }";

    private const string Source = $$"""
        using System.Collections.Generic;
        public sealed record Sold(int Count);
        [EventStream<int>("order-events")] public union OrderEvent(Sold);
        public sealed record GetSales : IQuestion<int>;
        public sealed record Sales(int Count);
        [Projection<string>("item-sales")] public union SalesMessage(GetSales);
        public sealed partial class ItemSales : IProjection<OrderEvent, SalesMessage, Sales>
        {
            {{Made}}
            {{First}}
            {{Keys}}
            {{Handler}}
            {{Helper}}
            {{Factor}}
            {{Answer}}
            {{Shown}}
        }
        """;

    [Theory]
    [InlineData(Handler, "private void Handle(OrderEvent given) => State = new Sales(State.Count + Worth(given) + 1);")]
    [InlineData(Helper, "private static int Worth(OrderEvent given) => given switch { Sold sold => sold.Count + Factor };")]
    [InlineData(Factor, "private const int Factor = 3;")]
    [InlineData(Keys, "public static IEnumerable<string> KeysOf(OrderEvent given) => [\"b\"];")]
    [InlineData(First, "public Sales State { get; private set; } = new(1);")]
    [InlineData(Made, "public ItemSales(string item) { State = new Sales(7); }")]
    public void AChangeToHowItCountsIsReportedAtItsLine(string before, string after)
    {
        var shapes = GeneratorRun.Of(Source).Shapes;

        var reported = Assert.Single(GeneratorRun.Of(Source.Replace(before, after, StringComparison.Ordinal), shapes).Reported);

        Assert.Equal("ACT020", reported.Id);
        Assert.Contains("'ItemSales' was changed", reported.GetMessage(null), StringComparison.Ordinal);
        Assert.StartsWith("projection ItemSales: ", shapes[reported.Location.GetLineSpan().StartLinePosition.Line], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Handler, "// Adds it up.\n    private  void Handle( OrderEvent given )\n        => State = new Sales(State.Count + Worth(given));")]
    [InlineData(Handler, Keys, Keys, Handler)]
    [InlineData(Helper, "[System.Obsolete] internal static int Worth(OrderEvent given) => given switch { Sold sold => sold.Count * Factor };")]
    [InlineData(Answer, "private int Handle(GetSales request) => Shown() + 1;")]
    [InlineData(Shown, "private int Shown() => State.Count + 1;")]
    public void WhatMakesNoDifferenceToThatIsLeftAlone(string before, string after, string? otherBefore = null, string? otherAfter = null)
    {
        var changed = Source.Replace(before, "FIRST", StringComparison.Ordinal);
        changed = otherBefore is null ? changed : changed.Replace(otherBefore, otherAfter, StringComparison.Ordinal);

        Assert.Empty(GeneratorRun.Of(changed.Replace("FIRST", after, StringComparison.Ordinal), GeneratorRun.Of(Source).Shapes).Reported);
    }

    [Fact]
    public void DeletingItsLineAcceptsTheChangeAndTheNextBuildRecordsIt()
    {
        var changed = Source.Replace(Factor, "private const int Factor = 3;", StringComparison.Ordinal);
        string[] deleted = [.. GeneratorRun.Of(Source).Shapes.Where(line => !line.StartsWith("projection", StringComparison.Ordinal))];

        var run = GeneratorRun.Of(changed, deleted);

        Assert.Empty(run.Reported);
        Assert.Empty(GeneratorRun.Of(changed, run.Shapes, isServer: true).Reported);
        Assert.Equal("ACT011", Assert.Single(GeneratorRun.Of(changed, deleted, isServer: true).Reported).Id);
    }

    [Fact]
    public void OnABuildServerAChangeIsReportedAsOneAndNotAsAnOldFile() =>
        Assert.Equal("ACT020", Assert.Single(GeneratorRun.Of(Source.Replace(Factor, "private const int Factor = 3;", StringComparison.Ordinal), GeneratorRun.Of(Source).Shapes, isServer: true).Reported).Id);

    [Fact]
    public void AReactionIsNotRecordedAsItIsNeverWorkedOutAgain() =>
        Assert.DoesNotContain(GeneratorRun.Of(Source.Replace("IProjection<OrderEvent, SalesMessage, Sales>", "ISavedActor<SalesMessage, Sales>, IReaction<OrderEvent>", StringComparison.Ordinal)
            .Replace("[Projection<", "[WireProtocol<", StringComparison.Ordinal)).Shapes, line => line.StartsWith("projection", StringComparison.Ordinal));
}

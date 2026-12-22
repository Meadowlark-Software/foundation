using System.Globalization;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class WireProtocolTests
{
    [Fact]
    public void AProtocolOfEveryWireTypeGetsCodecsThatCompile()
    {
        var run = GeneratorRun.Of("""
            namespace Bank;

            public enum Currency { Usd, Eur }
            public sealed record Line(string Text, decimal? Amount, Line? Next);
            public sealed record Paid(System.Guid Id);
            public sealed record Rejected(string Why);
            public union Payment(Paid, Rejected);
            public sealed record Pay(System.Collections.Generic.IReadOnlyList<Line> Lines, Currency Currency) : IRequest<Payment>;
            public sealed record Close(System.DateTimeOffset At, System.TimeSpan Grace, bool Force, int Tries, long Version, double Rate);

            [WireProtocol("accounts")]
            public union AccountMessage(Pay, Close);

            public static class Use
            {
                public static IActorRef<AccountMessage> Get(IActorNode node) => node.Get(AccountMessage.Kind, "42");
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData("public sealed record Go(System.Action Then);", "Go.Then is System.Action")]
    [InlineData("public sealed record Go(IActorRef<Message> Other);", "an actor's key rather than its address")]
    [InlineData("public sealed record Go(int X) { public int Y { get; init; } }", "Go.Y is not a constructor parameter")]
    [InlineData("public sealed record Go(IReplyTo<int> ReplyTo);", "implement IRequest<Int32>")]
    [InlineData("public sealed record Go : IRequest<System.Action>;", "Go's reply is System.Action")]
    [InlineData("public sealed record Go : IRequest<int>, IRequest<string>;", "must have one reply")]
    [InlineData("public sealed class Go;", "Message's case Go is Go")]
    [InlineData("public sealed record Go { public required int X { get; init; } }", "not a positional record")]
    public void WhatCannotCrossIsReportedByWhereItIs(string go, string expected)
    {
        var run = GeneratorRun.Of(go + """

            public sealed record Stay;

            [WireProtocol("things")]
            public union Message(Go, Stay);
            """);

        var reported = Assert.Single(run.Reported);
        Assert.Equal("ACT005", reported.Id);
        Assert.Contains(expected, reported.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void AKindNameThatIsNotPlainIsReported()
    {
        var run = GeneratorRun.Of("""
            public sealed record Go;
            public sealed record Stay;

            [WireProtocol("my things/")]
            public union Message(Go, Stay);
            """);

        Assert.Equal(["ACT005"], run.ReportedIds);
    }
}

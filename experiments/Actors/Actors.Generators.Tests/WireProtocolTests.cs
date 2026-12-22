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

            [WireProtocol<string>("accounts")]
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

            [WireProtocol<string>("things")]
            public union Message(Go, Stay);
            """);

        var reported = Assert.Single(run.Reported);
        Assert.Equal("ACT005", reported.Id);
        Assert.Contains(expected, reported.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("string")]
    [InlineData("System.Guid")]
    [InlineData("int")]
    [InlineData("long")]
    [InlineData("Id", "public sealed record Id(string Name);")]
    [InlineData("Id", "public readonly record struct Id(System.Guid Value);")]
    [InlineData("Id", "public record struct Id(int Number);")]
    [InlineData("Id", "public sealed record Id(long Number) { public bool IsOdd => Number % 2 != 0; }")]
    public void AKeyIsAPlainValueOrARecordOfOne(string key, string declared = "")
    {
        var run = GeneratorRun.Of(Keyed(key, declared) + $$"""

            public static class Use
            {
                public static IActorRef<Message> Get(IActorNode node, {{key}} key) => node.Get(Message.Kind, key);
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData("bool")]
    [InlineData("System.DateTimeOffset")]
    [InlineData("int?")]
    [InlineData("Id", "public sealed record Id(string First, string Second);")]
    [InlineData("Id", "public sealed record Id(string? Name);")]
    [InlineData("Id", "public sealed record Id(string Name) { public int Extra { get; init; } }")]
    [InlineData("Id", "public sealed record Id { public string Name { get; init; } = \"\"; }")]
    [InlineData("Id", "public sealed class Id;")]
    public void AnyOtherKeyIsReported(string key, string declared = "")
    {
        var reported = Assert.Single(GeneratorRun.Of(Keyed(key, declared)).Reported);

        Assert.Equal("ACT005", reported.Id);
        Assert.Contains("which cannot name an actor", reported.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("new OrderId(1)")]
    [InlineData("\"1\"")]
    [InlineData("1")]
    public void AnotherKindsKeyDoesNotCompile(string key)
    {
        var run = GeneratorRun.Of(Keyed("Id", "public sealed record Id(int Number); public sealed record OrderId(int Number);") + $$"""

            public static class Use
            {
                public static IActorRef<Message> Get(IActorNode node) => node.Get(Message.Kind, {{key}});
            }
            """);

        Assert.Empty(run.Reported);
        Assert.NotEmpty(run.CompileErrors);
    }

    [Fact]
    public void AKindNameThatIsNotPlainIsReported()
    {
        var run = GeneratorRun.Of("""
            public sealed record Go;
            public sealed record Stay;

            [WireProtocol<string>("my things/")]
            public union Message(Go, Stay);
            """);

        Assert.Equal(["ACT005"], run.ReportedIds);
    }

    private static string Keyed(string key, string declared) => $"""
        {declared}
        public sealed record Go;
        public sealed record Stay;

        [WireProtocol<{key}>("things")]
        public union Message(Go, Stay);
        """;
}

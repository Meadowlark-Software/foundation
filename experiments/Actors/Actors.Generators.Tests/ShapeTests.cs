using System.Globalization;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class ShapeTests
{
    private const string State = "public sealed record AccountState(decimal Balance, Currency Currency, Line? Last, System.Collections.Generic.IReadOnlyList<Line> Lines);";
    private const string Line = "public sealed record Line(string Text, int Count, Line? Next);";
    private const string Currency = "public enum Currency { Usd, Eur }";
    private const string Deposit = "public sealed record Deposit(decimal Amount);";
    private const string Kind = "[WireProtocol<string>(\"accounts\")] public union AccountMessage(Deposit, GetBalance);";

    private const string Source = $$"""
        {{Line}}
        {{Currency}}
        {{State}}
        {{Deposit}}
        public sealed record GetBalance : IRequest<decimal>;
        {{Kind}}

        public sealed partial class Account : IActor<AccountMessage>, IStateful<AccountState>
        {
            public AccountState State { get; private set; } = new(0m, default, null, []);
            private static void Handle(Deposit deposit) { }
            private decimal Handle(GetBalance request) => State.Balance;
        }
        """;

    [Fact]
    public void AProjectsKindsAndStatesAreRecordedMemberByMember()
    {
        Assert.Equal(
            [
                "enum Currency Eur",
                "enum Currency Usd",
                "key accounts: string",
                "kind accounts: AccountMessage",
                "record AccountState balance: decimal",
                "record AccountState currency: Currency",
                "record AccountState last: optional Line",
                "record AccountState lines: list Line",
                "record Deposit amount: decimal",
                "record GetBalance",
                "record Line count: int32",
                "record Line next: optional Line",
                "record Line text: string",
                "reply accounts GetBalance: decimal",
                "state Account: AccountState",
                "union AccountMessage Deposit: Deposit",
                "union AccountMessage GetBalance: GetBalance",
            ],
            GeneratorRun.Of(Source).Shapes.Where(line => line[0] != '#'));
    }

    [Theory]
    [InlineData(Deposit, "public sealed record Deposit(decimal Amount, string? Note);")]
    [InlineData(Deposit, "public sealed record Deposit(decimal? Amount);")]
    [InlineData(Line, "public sealed record Line(string Text, long Count, Line? Next);")]
    [InlineData(Line, "public sealed record Line(int Count, Line? Next, string Text);")]
    [InlineData(Currency, "public enum Currency { Gbp, Usd, Eur }")]
    [InlineData("AccountState", "SavedAccount")]
    [InlineData(Kind, "public sealed record Id(string Name); [WireProtocol<Id>(\"accounts\")] public union AccountMessage(Deposit, GetBalance);")]
    public void AChangeThatStillReadsWhatWasWrittenIsAllowed(string old, string current)
    {
        var run = After(old, current);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData(Deposit, "public sealed record Deposit(decimal Sum);", "'kind accounts.Deposit.amount' is gone")]
    [InlineData(Deposit, "public sealed record Deposit(decimal Amount, string Note);", "'kind accounts.Deposit.note' is new, and cannot be null")]
    [InlineData(Deposit, "public sealed record Deposit(double Amount);", "'kind accounts.Deposit.amount' was decimal, and now is double")]
    [InlineData(Line, "public sealed record Line(string Text, int Count, Line Next);", "'state Account.last.next' could be null, and now cannot")]
    [InlineData(Line, "public sealed record Line(string Text, Currency Count, Line? Next);", "'state Account.last.count' was int32, and now is Currency")]
    [InlineData(Currency, "public enum Currency { Eur }", "'state Account.currency.Usd' is gone")]
    [InlineData("IRequest<decimal>", "IRequest<string>", "'reply accounts GetBalance' was decimal, and now is string")]
    [InlineData("<string>", "<System.Guid>", "'key accounts' was string, and now is guid")]
    [InlineData("\"accounts\"", "\"bank\"", "'kind accounts' is gone")]
    [InlineData("class Account ", "class Ledger ", "'state Account' is gone")]
    public void AChangeThatCannotReadWhatWasWrittenIsReported(string old, string current, string expected)
    {
        var run = After(old, current);

        Assert.Contains(run.Reported, reported => reported.Id == "ACT010" && reported.GetMessage(CultureInfo.InvariantCulture).StartsWith(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void TheReportIsAtTheLineToDeleteWhichAcceptsTheChange()
    {
        var recorded = GeneratorRun.Of(Source).Shapes;
        var current = Source.Replace(Deposit, "public sealed record Deposit(double Amount);", StringComparison.Ordinal);

        var reported = Assert.Single(GeneratorRun.Of(current, recorded).Reported);

        var line = reported.Location.GetLineSpan().StartLinePosition.Line;
        Assert.Equal("kind accounts: AccountMessage", recorded[line]);
        Assert.Empty(GeneratorRun.Of(current, recorded.Where((_, index) => index != line)).Reported);
    }

    [Fact]
    public void ABuildServerReportsAFileThatIsNotUpToDate()
    {
        var recorded = GeneratorRun.Of(Source).Shapes;
        var current = Source.Replace(Deposit, "public sealed record Deposit(decimal Amount, string? Note);", StringComparison.Ordinal);

        Assert.Empty(GeneratorRun.Of(Source, recorded, isServer: true).Reported);
        Assert.Equal(["ACT011"], GeneratorRun.Of(current, recorded, isServer: true).ReportedIds);
        Assert.Equal(["ACT011"], GeneratorRun.Of(Source, recorded: null, isServer: true).ReportedIds);
    }

    private static GeneratorRun After(string old, string current) =>
        GeneratorRun.Of(Source.Replace(old, current, StringComparison.Ordinal), GeneratorRun.Of(Source).Shapes);
}

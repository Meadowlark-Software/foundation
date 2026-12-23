using System.Globalization;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class UpgradeTests
{
    private const string First = "public sealed record AccountState(decimal Balance, Line Last);";
    private const string FirstKept = "public sealed record AccountStateV1(decimal Balance, Line Last);";
    private const string Second = """
        public sealed record AccountState(decimal Cents, Line Last) : IUpgradedFrom<AccountStateV1, AccountState>
        {
            public static AccountState From(AccountStateV1 old) => new(old.Balance * 100, old.Last);
        }
        """;

    private const string SecondKept = """
        public sealed record AccountStateV2(decimal Cents, Line Last) : IUpgradedFrom<AccountStateV1, AccountStateV2>
        {
            public static AccountStateV2 From(AccountStateV1 old) => new(old.Balance * 100, old.Last);
        }
        """;

    private const string Third = """
        public sealed record AccountState(long Cents, Line Last) : IUpgradedFrom<AccountStateV2, AccountState>
        {
            public static AccountState From(AccountStateV2 old) => new((long)old.Cents, old.Last);
        }
        """;

    private const string FirstLine = "public sealed record Line(string Text);";
    private const string SecondLine = """
        public sealed record LineV1(string Text);
        public sealed record Line(int Length) : IUpgradedFrom<LineV1, Line>
        {
            static Line IUpgradedFrom<LineV1, Line>.From(LineV1 old) => new(old.Text.Length);
        }
        """;

    [Theory]
    [InlineData(First, FirstKept + Second)]
    [InlineData(First, FirstKept + SecondKept + Third)]
    [InlineData(FirstKept + Second, FirstKept + SecondKept + Third)]
    [InlineData(First + FirstLine, FirstKept + Second + SecondLine)]
    [InlineData(First + FirstLine, First + SecondLine)]
    public void ARecordThatKeepsWhatItWasReadsAllThatWasSaved(string old, string current)
    {
        var run = After(old, current);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData(
        First,
        "public sealed record AccountState(decimal Cents, Line Last);",
        "'state Account.balance' is gone, so what was written before could not be read; undo that, keep it as it was as AccountStateV1, and make AccountState an IUpgradedFrom<AccountStateV1, AccountState>, or delete")]
    [InlineData(FirstKept + Second, "public sealed record AccountState(decimal Cents, Line Last);", "'state Account' had 2 versions, and now has 1, so")]
    [InlineData(FirstKept + Second, FirstKept + Third + "public sealed record AccountStateV2(decimal Cents, Line Last);", null)]
    [InlineData(First, "public sealed record AccountStateV1(double Balance, Line Last);" + Second, "'state Account as AccountStateV1.balance' was decimal, and now is double, so what was written before could not be read; undo that, or delete")]
    [InlineData(First + FirstLine, First + "public sealed record Line(int Length);", "'state Account.last.text' is gone, so what was written before could not be read; undo that, keep it as it was as LineV1,")]
    [InlineData(FirstKept + Second, FirstKept + "public sealed record AccountState(string Cents, Line Last) : IUpgradedFrom<AccountStateV1, AccountState> { public static AccountState From(AccountStateV1 old) => null!; }", "'state Account.cents' was decimal, and now is string, so what was written before could not be read; undo that, keep it as it was as AccountStateV2,")]
    public void AVersionThatIsNotAsItWasRecordedIsReported(string old, string current, string? expected)
    {
        var run = After(old, current);

        // A chain cut short, V2 being what V1 was, has as many versions as before, but not the same.
        expected ??= "'state Account as AccountStateV2.";
        Assert.Contains(run.Reported, reported => reported.Id == "ACT010" && reported.GetMessage(CultureInfo.InvariantCulture).StartsWith(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void TheShapeOfEachVersionIsRecorded()
    {
        var shapes = GeneratorRun.Of(Source(FirstKept + Second)).Shapes;

        Assert.Contains("upgrade AccountState: AccountStateV1", shapes);
        Assert.Contains("record AccountStateV1 balance: decimal", shapes);
        Assert.Contains("record AccountState cents: decimal", shapes);
    }

    [Theory]
    [InlineData("public sealed record AccountState(Line Last) : IUpgradedFrom<AccountState, AccountState> { public static AccountState From(AccountState old) => old; }")]
    [InlineData("""
        public sealed record Other(Line Last) : IUpgradedFrom<AccountState, Other> { public static Other From(AccountState old) => new(old.Last); }
        public sealed record AccountState(Line Last) : IUpgradedFrom<Other, AccountState> { public static AccountState From(Other old) => new(old.Last); }
        """)]
    [InlineData("""
        public sealed record One(Line Last);
        public sealed record Two(Line Last);
        public sealed record AccountState(Line Last) : IUpgradedFrom<One, AccountState>, IUpgradedFrom<Two, AccountState>
        {
            public static AccountState From(One old) => new(old.Last);
            public static AccountState From(Two old) => new(old.Last);
        }
        """)]
    [InlineData("public sealed record AccountState(Line Last) : IUpgradedFrom<string, AccountState> { public static AccountState From(string old) => new(new Line(old)); }")]
    public void ARecordThatIsNotUpgradedFromOneBeforeItIsReported(string records)
    {
        var run = GeneratorRun.Of(Source(records));

        Assert.Contains(run.Reported, reported => reported.Id == "ACT006" && reported.GetMessage(CultureInfo.InvariantCulture).StartsWith("AccountState must be upgraded from one record", StringComparison.Ordinal));
    }

    [Fact]
    public void AVersionThatCannotBeReadIsReported()
    {
        var run = GeneratorRun.Of(Source("public sealed record AccountStateV1(object Balance, Line Last);" + Second.Replace("old.Balance * 100", "0", StringComparison.Ordinal)));

        Assert.StartsWith("AccountStateV1.Balance is object, which cannot be saved", Assert.Single(run.Reported).GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void ARecordThatDoesNotSayHowItIsMadeDoesNotCompile() => Assert.Contains(
        GeneratorRun.Of(Source(FirstKept + "public sealed record AccountState(decimal Cents, Line Last) : IUpgradedFrom<AccountStateV1, AccountState>;")).CompileErrors,
        error => error.Id == "CS0535");

    private static GeneratorRun After(string old, string current) => GeneratorRun.Of(Source(current), GeneratorRun.Of(Source(old)).Shapes);

    private static string Source(string records) => $$"""
        {{records}}
        {{(records.Contains("record Line(", StringComparison.Ordinal) ? string.Empty : FirstLine)}}
        public sealed record Go;
        public sealed record Stay;
        public union Message(Go, Stay);

        public sealed partial class Account : ISavedActor<Message, AccountState>
        {
            public AccountState State { get; private set; } = null!;
            private static void Handle(Go go) { }
            private static void Handle(Stay stay) { }
        }
        """;
}

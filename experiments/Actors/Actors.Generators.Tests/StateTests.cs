using System.Globalization;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class StateTests
{
    [Fact]
    public void AStateOfRecordsListsAndUnionsCompiles()
    {
        var run = GeneratorRun.Of("""
            namespace Bank;

            public sealed record Open(decimal Limit);
            public sealed record Closed;
            public union Status(Open, Closed);
            public sealed record Entry(decimal Amount, System.DateTimeOffset At);
            public sealed record AccountState(Status Status, System.Collections.Generic.IReadOnlyList<Entry> Entries, string? Note);

            public sealed record Go;
            public sealed record Stay;
            public union Message(Go, Stay);

            public sealed partial class Account : IActor<Message>, IStateful<AccountState>
            {
                public AccountState State { get; private set; } = new(new Closed(), [], null);
                private void Handle(Go go) => State = State with { Note = "gone" };
                private static void Handle(Stay stay) { }
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData("IReplyTo<int> Asker", "AccountState.Asker is")]
    [InlineData("System.Action Then", "AccountState.Then is System.Action, which cannot be saved")]
    public void WhatCannotBeSavedIsReported(string property, string expected)
    {
        var run = GeneratorRun.Of($$"""
            public sealed record AccountState({{property}});
            public sealed record Go;
            public sealed record Stay;
            public union Message(Go, Stay);

            public sealed partial class Account : IActor<Message>, IStateful<AccountState>
            {
                public AccountState State { get; private set; } = null!;
                private static void Handle(Go go) { }
                private static void Handle(Stay stay) { }
            }
            """);

        var reported = Assert.Single(run.Reported);
        Assert.Equal("ACT006", reported.Id);
        Assert.Contains(expected, reported.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "CS0535")]
    [InlineData("public string State { get; private set; } = string.Empty;", "CS0738")]
    [InlineData("public AccountState State { get; } = new(0);", "CS0200")]
    public void AStateThatIsNotDeclaredOrCannotBeSetDoesNotCompile(string declaration, string expected)
    {
        var run = GeneratorRun.Of(Declaring(declaration));

        Assert.Empty(run.Reported);
        Assert.Contains(run.CompileErrors, error => error.Id == expected);
    }

    [Fact]
    public void AnActorThatWritesAndReadsItsOwnStateIsLeftAlone()
    {
        var run = GeneratorRun.Of(Declaring("""
            public AccountState State => new(1);
            public void WriteState(WireWriter writer) => writer.Json.WriteNumberValue(1);
            public void ReadState(WireReader reader) { }
            """));

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    private static string Declaring(string members) => $$"""
        #nullable enable
        public sealed record AccountState(int Coins);
        public sealed record Go;
        public sealed record Stay;
        public union Message(Go, Stay);

        public sealed partial class Account : IActor<Message>, IStateful<AccountState>
        {
            {{members}}
            private static void Handle(Go go) { }
            private static void Handle(Stay stay) { }
        }
        """;
}

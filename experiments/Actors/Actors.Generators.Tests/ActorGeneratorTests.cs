namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class ActorGeneratorTests
{
    private const string Protocol = """
        public sealed record Deposit(decimal Amount);
        public sealed record GetBalance(IReplyTo<decimal> ReplyTo);
        public union AccountMessage(Deposit, GetBalance);

        """;

    [Fact]
    public void AnActorWithAHandlerForEveryCaseGetsAReceiveThatCompiles()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private decimal _balance;
                private void Handle(Deposit deposit) => _balance += deposit.Amount;
                private ValueTask Handle(GetBalance request, IActorContext<AccountMessage> context)
                {
                    request.ReplyTo.Reply(_balance);
                    return ValueTask.CompletedTask;
                }
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains("case global::Deposit message0:", run.Generated, StringComparison.Ordinal);
        Assert.Contains("return Handle(message1, context);", run.Generated, StringComparison.Ordinal);
    }

    [Fact]
    public void AStaticHandlerIsCalledLikeAnyOther()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static void Handle(GetBalance request) => request.ReplyTo.Reply(0m);
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Fact]
    public void ACaseWithNoHandlerIsReportedByName()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
            }
            """);

        var reported = Assert.Single(run.Reported);
        Assert.Equal("ACT001", reported.Id);
        Assert.Contains("GetBalance", reported.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void AHandlerForATypeOutsideTheProtocolIsReported()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed record Withdraw(decimal Amount);

            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static void Handle(GetBalance request) { }
                private static void Handle(Withdraw withdraw) { }
            }
            """);

        Assert.Equal(["ACT002"], run.ReportedIds);
    }

    [Fact]
    public void AHandlerReturningATaskIsReported()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static Task Handle(GetBalance request) => Task.CompletedTask;
            }
            """);

        Assert.Equal(["ACT004", "ACT001"], run.ReportedIds);
    }

    [Fact]
    public void ASecondHandlerForOneCaseIsReported()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static ValueTask Handle(Deposit deposit, IActorContext<AccountMessage> context) => default;
                private static void Handle(GetBalance request) { }
            }
            """);

        Assert.Equal(["ACT004"], run.ReportedIds);
    }

    [Fact]
    public void AnActorThatIsNotPartialIsReported()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static void Handle(GetBalance request) { }
            }
            """);

        Assert.Equal(["ACT003"], run.ReportedIds);
    }

    [Fact]
    public void AProtocolThatIsNotAUnionIsReported()
    {
        var run = GeneratorRun.Of("""
            public sealed record Deposit(decimal Amount);

            public sealed partial class Account : IActor<Deposit>
            {
                private static void Handle(Deposit deposit) { }
            }
            """);

        var reported = Assert.Single(run.Reported);
        Assert.Equal("ACT003", reported.Id);
        Assert.Contains("must have a union as its protocol", reported.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void AnActorThatWritesItsOwnReceiveIsLeftAlone()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed class Account : IActor<AccountMessage>
            {
                public ValueTask Receive(AccountMessage message, IActorContext<AccountMessage> context) => default;
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Empty(run.Generated);
    }

    [Fact]
    public void TwoActorsOfOneProtocolShareItsMethods()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static void Handle(GetBalance request) { }
            }

            public sealed partial class Ledger : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static void Handle(GetBalance request) { }
            }

            public static class Use
            {
                public static async Task<decimal> Of(IActorRef<AccountMessage> account)
                {
                    account.Deposit(10m);
                    return (await account.GetBalanceAsync()).Require();
                }
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }
}

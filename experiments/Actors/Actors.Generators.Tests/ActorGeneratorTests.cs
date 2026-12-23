namespace Meadowlark.Foundation.Actors.Generators.Tests;

public sealed class ActorGeneratorTests
{
    private const string Protocol = """
        public sealed record Deposit(decimal Amount);
        public sealed record GetBalance : IRequest<decimal>;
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
                private ValueTask<decimal> Handle(GetBalance request, IActorContext<AccountMessage> context) => new(_balance);
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
        Assert.Contains("case global::Deposit message0:", run.Generated, StringComparison.Ordinal);
        Assert.Contains("return ReplyAsync(context.ReplyTo(message1), Handle(message1, context));", run.Generated, StringComparison.Ordinal);
    }

    [Fact]
    public void AStaticHandlerIsCalledLikeAnyOther()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static decimal Handle(GetBalance request) => 0m;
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
                private static decimal Handle(GetBalance request) => 0m;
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

        Assert.Equal(["ACT004"], run.ReportedIds);
    }

    [Fact]
    public void ASecondHandlerForOneCaseIsReported()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static ValueTask Handle(Deposit deposit, IActorContext<AccountMessage> context) => default;
                private static decimal Handle(GetBalance request) => 0m;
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
                private static decimal Handle(GetBalance request) => 0m;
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
                private static decimal Handle(GetBalance request) => 0m;
            }

            public sealed partial class Ledger : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                private static decimal Handle(GetBalance request) => 0m;
            }

            public static class Use
            {
                public static async Task<decimal> Of(IActorRef<AccountMessage> account)
                {
                    (await account.DepositAsync(10m)).Require();
                    return (await account.GetBalanceAsync()).Require();
                }

                public static void PassOn(IActorRef<AccountMessage> account, IReplyTo<decimal> replyTo)
                {
                    account.ForwardGetBalance(replyTo);
                }
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData("private static decimal Handle(GetBalance request) => 0m;")]
    [InlineData("private static async ValueTask<decimal> Handle(GetBalance request) { await Task.Yield(); return 0m; }")]
    [InlineData("private static void Handle(GetBalance request, IReplyTo<decimal> replyTo) => replyTo.Reply(0m);")]
    [InlineData("private static ValueTask Handle(GetBalance request, IActorContext<AccountMessage> context, IReplyTo<decimal> replyTo) => default;")]
    public void ARequestIsRepliedToByReturningTheReplyOrTakingWhereToSendIt(string handler)
    {
        var run = GeneratorRun.Of(Protocol + $$"""
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                {{handler}}
            }
            """);

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    [Theory]
    [InlineData("private static void Handle(GetBalance request) { }", "must return GetBalance's reply, as decimal or ValueTask<decimal>")]
    [InlineData("private static ValueTask Handle(GetBalance request) => default;", "must return GetBalance's reply")]
    [InlineData("private static int Handle(GetBalance request) => 0;", "must return GetBalance's reply")]
    [InlineData("private static void Handle(GetBalance request, IReplyTo<int> replyTo) { }", "must return GetBalance's reply")]
    [InlineData("private static decimal Handle(GetBalance request, IReplyTo<decimal> replyTo) => 0m;", "but does both")]
    [InlineData("private static decimal Handle(GetBalance request, string note) => 0m;", "but takes string")]
    [InlineData("private static void Handle(GetBalance request, Asker<decimal> asker) { }", "Handle takes an Asker<TReply>, which is to be kept")]
    public void ARequestThatIsNotRepliedToIsReported(string handler, string expected)
    {
        var run = GeneratorRun.Of(Protocol + $$"""
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static void Handle(Deposit deposit) { }
                {{handler}}
            }
            """);

        AssertBadHandler(run, expected);
    }

    [Fact]
    public void AReplyToWhatIsNoRequestIsReported()
    {
        var run = GeneratorRun.Of(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>
            {
                private static decimal Handle(Deposit deposit) => 0m;
                private static decimal Handle(GetBalance request) => 0m;
            }
            """);

        AssertBadHandler(run, "Deposit has no reply; it must implement IRequest<Decimal>");
    }

    // A handler that is refused leaves its case with none, which is reported too.
    [Theory]
    [InlineData("Asker<decimal> asker", null)]
    [InlineData("Asker<decimal> asker, ISavedContext<AccountMessage> context", null)]
    [InlineData("Asker<int> asker", "must return GetBalance's reply")]
    [InlineData("Asker<decimal> asker, IReplyTo<decimal> replyTo", "must not take the same thing twice")]
    public void AnActorThatKeepsItsStateCanTakeWhoAsked(string extras, string? expected)
    {
        var run = GeneratorRun.Of(Protocol + $$"""
            public sealed record AccountState(decimal Balance);
            public sealed partial class Account : ISavedActor<AccountMessage, AccountState>
            {
                public AccountState State { get; private set; } = new(0m);
                private static void Handle(Deposit deposit) { }
                private static void Handle(GetBalance request, {{extras}}) { }
            }
            """);

        if (expected is not null)
        {
            AssertBadHandler(run, expected);
            return;
        }

        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);
    }

    private static void AssertBadHandler(GeneratorRun run, string expected)
    {
        Assert.Equal(["ACT004"], run.ReportedIds);
        Assert.Contains(expected, run.Reported[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}

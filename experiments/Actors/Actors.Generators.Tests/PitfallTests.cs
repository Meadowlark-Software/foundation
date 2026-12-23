namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>What compiles, but loses messages or changes, or shares them between threads.</summary>
public sealed class PitfallTests
{
    private const string Protocol = """
        using System.Collections.Generic;
        using System.Threading;

        public sealed record Deposit(decimal Amount);
        public sealed record GetBalance : IRequest<decimal>;
        public union AccountMessage(Deposit, GetBalance);
        public sealed record AccountState(decimal Balance);
        public sealed class Rates { public Task<decimal> GetAsync(CancellationToken stopping) => Task.FromResult(1m); }

        """;

    [Fact]
    public async Task AnActorThatKeepsItsStateMustChooseHowItSends()
    {
        var reported = await AnalyzerRun.OfAsync(Keeping("""
            private readonly IActorRef<AccountMessage> _other = null!;
            private void Handle(Deposit deposit, IActorContext<AccountMessage> context)
            {
                _other.Deposit(1m);
                _other.Tell(new Deposit(1m));
                context.Send(_other, new Deposit(1m));
            }
            private void Handle(GetBalance request, IReplyTo<decimal> replyTo) => _other.ForwardGetBalance(replyTo);
            """));

        Assert.StartsWith("ACT007 'Deposit' can be lost", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private int _count; private void Count() => _count++;", "_count")]
    [InlineData("private readonly List<int> _seen = [];", "_seen")]
    [InlineData("private readonly int[] _slots = new int[4];", "_slots")]
    [InlineData("private readonly IDictionary<string, int> _byName = new Dictionary<string, int>();", "_byName")]
    [InlineData("private int Count { get; set; }", "Count")]
    [InlineData("private List<int> Seen { get; } = [];", "Seen")]
    public async Task WhatCanChangeOutsideTheStateIsReported(string member, string name)
    {
        var reported = await AnalyzerRun.OfAsync(Keeping(Handlers + member));

        Assert.StartsWith($"ACT008 '{name}' can change but is not saved", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private readonly Rates _rates = new();")]
    [InlineData("private readonly string _name = string.Empty;")]
    [InlineData("private readonly IReadOnlyList<int> _limits = [];")]
    [InlineData("private readonly System.Collections.Immutable.ImmutableArray<int> _limits = [];")]
    [InlineData("private const int Limit = 3;")]
    [InlineData("private int Count { get; } = 3;")]
    [InlineData("private decimal Double => State.Balance * 2;")]
    [InlineData("[NotSaved] private int _count; private void Count() => _count++;")]
    [InlineData("[NotSaved] private Dictionary<string, int> Cache { get; } = [];")]
    public async Task WhatCannotChangeOrIsMarkedIsLeftAlone(string member)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Keeping(Handlers + member)));
    }

    [Fact]
    public async Task AnActorThatKeepsNoStateMayTellAndChangeItsFields()
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Protocol + """
            public sealed partial class Account(IActorRef<AccountMessage> other) : IActor<AccountMessage>
            {
                private decimal _balance;
                private void Handle(Deposit deposit)
                {
                    _balance += deposit.Amount;
                    other.Deposit(1m);
                }
                private decimal Handle(GetBalance request) => _balance;
            }
            """));
    }

    [Fact]
    public async Task AnActorThatWritesItsOwnStateMayKeepItWhereItLikes()
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Protocol + """
            public sealed partial class Account : IActor<AccountMessage>, IStateful<AccountState>
            {
                private decimal _balance;
                public AccountState State => new(_balance);
                public void WriteState(WireWriter writer) => writer.Json.WriteNumberValue(_balance);
                public void ReadState(WireReader reader) => _balance = reader.Json.GetDecimal();
                private void Handle(Deposit deposit) => _balance += deposit.Amount;
                private decimal Handle(GetBalance request) => _balance;
            }
            """));
    }

    [Theory]
    [InlineData("async stopping => await _rates.GetAsync(stopping) + _balance", "_balance")]
    [InlineData("async stopping => { _balance = await _rates.GetAsync(stopping); return 0m; }", "_balance")]
    [InlineData("async stopping => { await Task.Yield(); return _seen.Count; }", "_seen")]
    [InlineData("stopping => FetchAsync()", "_balance', through 'FetchAsync")]
    [InlineData("_ => FetchAsync(this)", "this")]
    [InlineData("stopping => { context.Stop(); return _rates.GetAsync(stopping); }", "Stop")]
    [InlineData("_rates.GetAsync, rate => new Deposit(rate + _balance)", "_balance")]
    [InlineData("_rates.GetAsync, rate => new Deposit(rate), error => new Deposit(_balance)", "_balance")]
    public async Task WorkThatUsesTheActorIsReported(string work, string name)
    {
        var reported = await AnalyzerRun.OfAsync(Running(work));

        Assert.StartsWith($"ACT009 '{name}' is used by work", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("stopping => _rates.GetAsync(stopping)")]
    [InlineData("_rates.GetAsync")]
    [InlineData("async stopping => { await Task.Delay(1, stopping); return balance; }")]
    [InlineData("async stopping => { await Task.Delay(System.TimeSpan.Zero, context.Time, stopping); return Fee(balance); }")]
    public async Task WorkThatUsesOnlyWhatIsSafeToShareIsLeftAlone(string work)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Running(work)));
    }

    [Theory]
    [InlineData("_ = await _other.GetBalanceAsync();", "GetBalanceAsync")]
    [InlineData("_ = await _other.Ask<decimal>(new GetBalance(), null, default);", "Ask")]
    [InlineData("_ = await _other.DeliverAsync(new Deposit(1m), null, null, default);", "DeliverAsync")]
    [InlineData("_ = await _other.TellAsync(new Deposit(1m), default);", "TellAsync")]
    [InlineData("_ = await context.Self.GetBalanceAsync();", "GetBalanceAsync")]
    [InlineData("var asked = _other.GetBalanceAsync(); _ = await asked;", "GetBalanceAsync")]
    [InlineData("await InAsync(); async Task InAsync() => _ = await _other.GetBalanceAsync();", "GetBalanceAsync")]
    [InlineData("_ = await Task.WhenAll(new[] { _other }.Select(async each => await each.GetBalanceAsync()));", "GetBalanceAsync")]
    public async Task AnActorThatWaitsForAnotherIsReported(string statements, string name)
    {
        var reported = await AnalyzerRun.OfAsync(Waiting(statements));

        Assert.StartsWith($"ACT012 '{name}' holds up this actor", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("await Task.Yield(); _other.Deposit(1m); _other.Tell(new Deposit(1m));")]
    [InlineData("await Task.Yield(); context.Run(async stopping => await _other.GetBalanceAsync(stopping), balance => new Deposit(balance.Require()));")]
    [InlineData("await Task.Yield(); context.Run(async stopping => { var all = await Task.WhenAll(new[] { _other }.Select(async each => await each.GetBalanceAsync(stopping))); return all.Length; }, count => new Deposit(count));")]
    public async Task AnActorThatDoesNotWaitForAnotherIsLeftAlone(string statements)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Waiting(statements)));
    }

    [Theory]
    [InlineData("(await _other.GetBalanceAsync(stopping)).Require() + limit", null)]
    [InlineData("(await _other.GetBalanceAsync(stopping)).Require() + _limit", "ACT009 '_limit' is used by work")]
    public async Task WorkThatRepliesFollowsTheSameRulesAsOtherWork(string reply, string? expected)
    {
        var reported = await AnalyzerRun.OfAsync(Protocol + $$"""
            public sealed partial class Account(IActorRef<AccountMessage> other) : IActor<AccountMessage>
            {
                private readonly IActorRef<AccountMessage> _other = other;
                private decimal _limit;
                private void Handle(Deposit deposit) => _limit += deposit.Amount;
                private void Handle(GetBalance request, IReplyTo<decimal> replyTo, IActorContext<AccountMessage> context)
                {
                    var limit = _limit;
                    context.Run(replyTo, async stopping => {{reply}});
                }
            }
            """);

        Assert.Equal(expected is null ? 0 : 1, reported.Count);
        Assert.All(reported, report => Assert.StartsWith(expected!, report, StringComparison.Ordinal)); // Not null, as there are none otherwise.
    }

    [Fact]
    public async Task WorkMayReplyWithAnyCaseOfAUnion()
    {
        Assert.Empty(await AnalyzerRun.OfAsync("""
            public sealed record Yes;
            public sealed record No(string Why);
            public union Verdict(Yes, No);
            public sealed record Judge : IRequest<Verdict>;
            public sealed record Rest;
            public union CourtMessage(Judge, Rest);

            public sealed partial class Court : IActor<CourtMessage>
            {
                private static void Handle(Rest rest) { }
                private static void Handle(Judge judge, IReplyTo<Verdict> replyTo, IActorContext<CourtMessage> context) =>
                    context.Run(replyTo, async stopping =>
                    {
                        await Task.Delay(1, stopping);
                        if (stopping.IsCancellationRequested)
                        {
                            return new No("late");
                        }

                        return new Yes();
                    });
            }
            """));
    }

    [Fact]
    public async Task AMethodMarkedMayWaitIsLeftAloneAndOnlyThatOne()
    {
        var reported = await AnalyzerRun.OfAsync(Waiting(
            "await MarkedAsync(); await UnmarkedAsync();",
            "[MayWait] private async Task MarkedAsync() => _ = await _other.GetBalanceAsync(); private async Task UnmarkedAsync() => _ = await _other.TellAsync(new Deposit(1m), default);"));

        Assert.StartsWith("ACT012 'TellAsync'", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyActorsAreReportedForWaiting()
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Protocol + """
            public sealed class Teller
            {
                public static async Task<decimal> AskAsync(IActorRef<AccountMessage> account) => (await account.Ask<decimal>(new GetBalance(), null, default)).Require();
            }
            """));
    }

    [Theory]
    [InlineData("State = State with { Balance = State.Balance + Take() };", "Take")]
    [InlineData("State = State with { Balance = Take() };", "Take")]
    [InlineData("State = new(State.Balance + Take());", "Take")]
    [InlineData("this.State = new(this.State.Balance + this.Take());", "Take")]
    [InlineData("State = State with { Balance = TakeTwice() };", "TakeTwice")]
    [InlineData("State = State with { Balance = await TakeAsync() };", "TakeAsync")]
    public async Task AChangeToTheStateThatIsOverwrittenIsReported(string statement, string name)
    {
        var reported = await AnalyzerRun.OfAsync(Taking(statement));

        Assert.StartsWith($"ACT013 '{name}' changes State", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var taken = Take(); State = State with { Balance = State.Balance + taken };")]
    [InlineData("State = new(Take() + State.Balance);")]
    [InlineData("State = State with { Balance = Half() };")]
    [InlineData("State = State with { Balance = Again() };")]
    [InlineData("var total = State.Balance + Take();")]
    public async Task AChangeToTheStateThatIsKeptIsLeftAlone(string statement)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Taking(statement)));
    }

    [Theory]
    [InlineData("private int _asked; private int Handle(Look look) => _asked++;", "sets _asked")]
    [InlineData("private int _asked; private int Handle(Look look) { _asked += 1; return 0; }", "sets _asked")]
    [InlineData("private string? _name; private int Handle(Look look) => (_name ??= string.Empty).Length;", "sets _name")]
    [InlineData("private int Asked { get; set; } private int Handle(Look look) => Asked = 1;", "sets Asked")]
    [InlineData("private readonly int[] _slots = new int[1]; private int Handle(Look look) => _slots[0] = 1;", "sets _slots")]
    [InlineData("private readonly Dictionary<int, int> _seen = []; private int Handle(Look look) => _seen[0] = 1;", "sets _seen")]
    [InlineData("private int _asked; private int Handle(Look look) => Add(); private int Add() => AddMore(); private int AddMore() => _asked++;", "sets _asked")]
    [InlineData("private int Handle(Look look) { _other.Put(1); return 0; }", "calls Put")]
    [InlineData("private int Handle(Look look) { _other.Tell(new Put(1)); return 0; }", "calls Tell")]
    [InlineData("private void Handle(Look look, IReplyTo<int> replyTo, IActorContext<BoxMessage> context) => context.Run(replyTo, async stopping => (await _other.TakeAsync(stopping)).Require());", "calls TakeAsync")]
    [InlineData("private void Handle(Look look, IReplyTo<int> replyTo) => _other.ForwardTake(replyTo);", "calls ForwardTake")]
    [InlineData("private void Handle(Look look, IReplyTo<int> replyTo) => _other.Forward(new Take(), replyTo);", "calls Forward")]
    public async Task AQuestionThatChangesSomethingIsReported(string members, string what)
    {
        var reported = await AnalyzerRun.OfAsync(Box(members));

        Assert.StartsWith($"ACT014 Look is an IQuestion, which promises its asker that nothing changes, but its handler {what};", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private readonly int _size = 1; private int Handle(Look look) => _size;")]
    [InlineData("private int Handle(Look look) { var size = 1; size++; return size; }")]
    [InlineData("private int _asked; private int Handle(Look look) => 0; private int Count() => _asked++;")]
    [InlineData("[NotSaved] private int? _cached; private int Handle(Look look) => _cached ??= 1;")]
    [InlineData("private void Handle(Look look, IReplyTo<int> replyTo) => _other.ForwardLook(replyTo);")]
    [InlineData("private void Handle(Look look, IReplyTo<int> replyTo) => _other.Forward(look, replyTo);")]
    [InlineData("private void Handle(Look look, IReplyTo<int> replyTo, IActorContext<BoxMessage> context) => context.Run(replyTo, async stopping => (await _other.LookAsync(stopping)).Require());")]
    public async Task AQuestionThatOnlyReadsIsLeftAlone(string members)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(Box(members)));
    }

    [Theory]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) => _ = await _other.TakeAsync();", "TakeAsync")]
    [InlineData("private async ValueTask Handle(Put put) => _ = await _other.TakeAsync();", "TakeAsync")]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) => _ = await _other.Ask<int>(new Take(), null, default);", "Ask")]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) { BoxMessage any = new Look(); _ = await _other.Ask<int>(any, null, default); }", "Ask")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Run(async stopping => await _other.TakeAsync(stopping), taken => new Put(taken.Require()));", "TakeAsync")]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) => _ = await _other.DeliverAsync(new Put(1), null, null, default);", "DeliverAsync")]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) => _ = await _other.TellAsync(new Put(1), default);", "TellAsync")]
    public async Task AnActorThatKeepsItsStateAndAsksForAChangeIsReported(string handler, string name)
    {
        var reported = await AnalyzerRun.OfAsync(KeepingBox(handler));

        Assert.StartsWith($"ACT015 What '{name}' does to the other actor stands", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) => _ = await _other.LookAsync();")]
    [InlineData("[MayWait] private async ValueTask Handle(Put put) => _ = await _other.Ask<int>(new Look(), null, default);")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Run(async stopping => await _other.LookAsync(stopping), seen => new Put(seen.Require()));")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Send(_other, new Put(1));")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Send(_other, new Take()); private void HandleReply(Take take, int taken) { }")]
    public async Task AnActorThatKeepsItsStateMayAskQuestionsAndSend(string handler)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(KeepingBox(handler)));
    }

    [Theory]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Send(_other, new Take());")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Send(_other, new Take()); private void HandleReply(Look look, int seen) { }")]
    public async Task ARequestSentWhoseReplyNothingHandlesIsReported(string handler)
    {
        var reported = await AnalyzerRun.OfAsync(KeepingBox(handler));

        Assert.Equal(
            "ACT016 Take is sent, but nothing handles its reply; declare 'void HandleReply(Take request, int reply)', empty if the reply does not matter",
            Assert.Single(reported));
    }

    [Theory]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) { State = new(1); context.Run(_ => Task.FromResult(1), n => new Put(n)); }")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) { Change(); Start(context); } private void Change() => State = new(1); private void Start(IActorContext<BoxMessage> context) => context.Run(_ => Task.FromResult(1), n => new Put(n));")]
    public async Task WorkThatASavedChangeWaitsForIsReported(string handler)
    {
        Assert.StartsWith("ACT017", Assert.Single(await AnalyzerRun.OfAsync(KeepingBox(handler))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATimerThatASavedChangeWaitsForIsReported()
    {
        var reported = Assert.Single(await AnalyzerRun.OfAsync(KeepingBox(
            "private void Handle(Put put, IActorContext<BoxMessage> context) { State = new(1); context.Schedule(new Put(2), System.TimeSpan.FromDays(1)); }")));
        Assert.StartsWith("ACT017", reported, StringComparison.Ordinal);
        Assert.Contains("use Remind", reported, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) { State = new(1); context.Remind(new Put(2), System.TimeSpan.FromDays(1)); }")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Schedule(new Put(2), System.TimeSpan.FromDays(1));")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) => context.Run(_ => Task.FromResult(1), n => new Put(n));")]
    [InlineData("private void Handle(Put put, IActorContext<BoxMessage> context) { State = new(1); Start(context); } private void Start(IActorContext<BoxMessage> context) => context.Run(_ => Task.FromResult(1), n => new Put(n)); public ValueTask OnSignal(Signal signal, IActorContext<BoxMessage> context) { if (signal is Signal.Started && State.Count == 1) { Start(context); } return default; }")]
    public async Task WorkThatNothingWaitsForOrIsStartedAgainIsLeftAlone(string handler)
    {
        Assert.Empty(await AnalyzerRun.OfAsync(KeepingBox(handler)));
    }

    private const string BoxProtocol = """
        using System.Collections.Generic;

        public sealed record Put(int Count);
        public sealed record Take : IRequest<int>;
        public sealed record Look : IQuestion<int>;
        [WireProtocol<string>("boxes")] public union BoxMessage(Put, Take, Look);
        public sealed record BoxState(int Count);

        """;

    private static string Box(string members) => BoxProtocol.Replace("[WireProtocol<string>(\"boxes\")]", string.Empty, StringComparison.Ordinal) + $$"""
        public sealed partial class Box(IActorRef<BoxMessage> other) : IActor<BoxMessage>
        {
            private readonly IActorRef<BoxMessage> _other = other;
            private int _count;
            private void Handle(Put put) => _count += put.Count;
            private int Handle(Take take) => _count--;
            {{members}}
        }
        """;

    private static string KeepingBox(string handler) => BoxProtocol + $$"""
        public sealed partial class Box(IActorRef<BoxMessage> other) : IActor<BoxMessage>, IStateful<BoxState>
        {
            private readonly IActorRef<BoxMessage> _other = other;
            public BoxState State { get; private set; } = new(0);
            private int Handle(Take take) => (State = new(State.Count - 1)).Count;
            private int Handle(Look look) => State.Count;
            {{handler}}
        }
        """;

    private static string Taking(string statement) => Keeping($$"""
        private async ValueTask Handle(Deposit deposit)
        {
            await Task.Yield();
            {{statement}}
        }
        private decimal Handle(GetBalance request) => State.Balance;
        private decimal Take()
        {
            State = new(0m);
            return 1m;
        }
        private decimal TakeTwice() => Take() + Take();
        private async Task<decimal> TakeAsync()
        {
            await Task.Yield();
            return Take();
        }
        private decimal Half() => State.Balance / 2;
        private decimal Again() => State.Balance > 9 ? Again() : 0m;
        """);

    private static string Waiting(string statements, string members = "") => "using System.Linq;" + Protocol + $$"""
        public sealed partial class Account(IActorRef<AccountMessage> other) : IActor<AccountMessage>
        {
            private readonly IActorRef<AccountMessage> _other = other;
            private async ValueTask Handle(Deposit deposit, IActorContext<AccountMessage> context)
            {
                {{statements}}
            }
            private static void Handle(GetBalance request, IReplyTo<decimal> replyTo) => replyTo.Reply(0m);
            {{members}}
        }
        """;

    private const string Handlers = """
        private void Handle(Deposit deposit) => State = new(State.Balance + deposit.Amount);
        private decimal Handle(GetBalance request) => State.Balance;

        """;

    private static string Keeping(string members) => Protocol + $$"""
        public sealed partial class Account : IActor<AccountMessage>, IStateful<AccountState>
        {
            public AccountState State { get; private set; } = new(0m);
            {{members}}
        }
        """;

    private static string Running(string work) => Protocol + $$"""
        public sealed partial class Account : IActor<AccountMessage>
        {
            private readonly Rates _rates = new();
            private readonly List<int> _seen = [];
            private decimal _balance;
            private void Handle(Deposit deposit, IActorContext<AccountMessage> context)
            {
                var balance = _balance;
                context.Run({{(work.Contains("Deposit", StringComparison.Ordinal) ? work : work + ", rate => new Deposit(rate)")}});
            }
            private decimal Handle(GetBalance request) => _balance;
            private Task<decimal> FetchAsync() => Task.FromResult(_balance);
            private static Task<decimal> FetchAsync(Account account) => Task.FromResult(account._balance);
            private static decimal Fee(decimal balance) => balance / 100;
        }
        """;
}

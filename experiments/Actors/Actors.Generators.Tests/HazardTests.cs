namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>Ordinary code that compiles, and would lose something with nobody told.</summary>
public sealed class HazardTests
{
    private const string Before = """
        using System.Threading;
        public sealed record Go(int Count);
        public sealed record Loaded(int Count);
        public sealed record Add : IRequest<int>;
        public sealed record See : IQuestion<int>;
        [WireProtocol<string>("shops")] public union ShopMessage(Go, Loaded, Add, See);
        public sealed record ShopState(int Count);

        """;

    private const string Events = """
        public sealed record Sold(int Count);
        [EventStream<string>("order-events")] public union OrderEvent(Sold);
        public sealed record GetSales : IQuestion<int>;
        [Projection<string>("sales")] public union SalesMessage(GetSales);

        """;

    private const string Fetch = "private async Task<int> FetchAsync(CancellationToken stopping) => (await _http.GetStringAsync(\"x\", stopping)).Length;";
    private const string Count = "private async Task<int> CountAsync() { await Task.Yield(); return State.Count; }";
    private const string AskOther = "private async Task<int> AskAsync(CancellationToken stopping) => (await _other.SeeAsync(stopping)).Require();";

    [Theory]
    [InlineData("private async void Handle(Go go) { await Task.Yield(); }", "ACT004 Handle is async, but returns void")]
    [InlineData("private async Task Handle(Go go) { await Task.Yield(); }", "ACT004 Handle must return ValueTask, not Task")]
    [InlineData("private void Handle(Go go) { } private ValueTask OnSignal(Signal signal, ISavedContext<ShopMessage> context) => default;", "ACT004 OnSignal is never called, unless it is declared as 'public ValueTask OnSignal(Signal signal, ISavedContext<ShopMessage> context)'")]
    [InlineData("private void Handle(Go go) { } public void OnSignal(Signal signal) { }", "ACT004 OnSignal is never called")]
    public void AHandlerThatWouldNotBeAwaitedOrCalledIsReportedOnce(string members, string expected)
    {
        var reported = Assert.Single(GeneratorRun.Of(Before + Shop(members)).Reported);

        Assert.StartsWith(expected, $"{reported.Id} {reported.GetMessage(null)}", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public ValueTask OnSignal(Signal signal, ISavedContext<ShopMessage> context) => default;")]
    [InlineData("ValueTask ISavedActor<ShopMessage, ShopState>.OnSignal(Signal signal, ISavedContext<ShopMessage> context) => default;")]
    public void AnOnSignalThatIsCalledIsLeftAlone(string method) =>
        Assert.Empty(GeneratorRun.Of(Before + Shop("private void Handle(Go go) { } " + method)).Reported);

    [Theory]
    [InlineData("_ = CountAsync(); }" + Count, "ACT022 Nobody awaits this, so it goes on after the handler is done, while it uses 'State', through 'CountAsync'")]
    [InlineData("_ = Task.Run(() => { State = new ShopState(1); }); }", "ACT022 Nobody awaits this, so it goes on after the handler is done, while it uses 'State'")]
    [InlineData("Task.Delay(1).ContinueWith(_ => State = new ShopState(1)); }", "ACT022 Nobody awaits this")]
    [InlineData("System.Array.ForEach([1], async each => await Task.Delay(each)); }", "ACT022 'This' is async, but returns void")]
    [InlineData("Later(); } private async void Later() => await Task.Yield();", "ACT022 'Later' is async, but returns void")]
    [InlineData("Later(); async void Later() => await Task.Yield(); }", "ACT022 'Later' is async, but returns void")]
    public async Task WhatNobodyWaitsForIsReported(string rest, string expected)
    {
        var reported = await AnalyzerRun.OfAsync(Before + Shop("private void Handle(Go go) { " + rest));

        Assert.StartsWith(expected, Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private async ValueTask Handle(Go go) => await CountAsync();" + Count)]
    [InlineData("private async ValueTask Handle(Go go) => await Task.Run(() => State = new ShopState(1));")]
    [InlineData("private void Handle(Go go) => _ = FetchAsync(default);" + Fetch)]
    [InlineData("private void Handle(Go go) => _ = _http.GetStringAsync($\"x{State.Count}\");")]
    public async Task WhatIsAwaitedOrDoesNotUseTheActorIsLeftAlone(string members) =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Shop(members)));

    [Theory]
    [InlineData("context.Run(stopping => FetchAsync(stopping), n => new Loaded(n)); }" + Fetch)]
    [InlineData("context.Run(FetchAsync, n => new Loaded(n)); }" + Fetch)]
    [InlineData("context.Run(stopping => AskAsync(stopping), n => new Loaded(n)); }" + AskOther)]
    [InlineData("context.Run(stopping => AskAsync(stopping), n => new Loaded(n)); async Task<int> AskAsync(CancellationToken stopping) => (await _other.SeeAsync(stopping)).Require(); }")]
    [InlineData("System.Func<CancellationToken, Task<int>> ask = async stopping => (await _other.SeeAsync(stopping)).Require(); context.Run(ask, n => new Loaded(n)); }")]
    [InlineData("context.Run(stopping => TwiceAsync(stopping), n => new Loaded(n)); } private async Task<int> TwiceAsync(CancellationToken stopping) => 2 * await AskAsync(stopping);" + AskOther)]
    public async Task WorkMayBeInAMethodOfItsOwn(string rest) =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Shop("private void Handle(Go go, ISavedContext<ShopMessage> context) { " + rest)));

    [Theory]
    [InlineData("context.Run(_ => CountAsync(), n => new Loaded(n)); }" + Count, "ACT009 'State', through 'CountAsync' is used by work")]
    [InlineData("context.Run(_ => TwiceAsync(), n => new Loaded(n)); } private async Task<int> TwiceAsync() => 2 * await CountAsync();" + Count, "ACT009 'State', through 'TwiceAsync' is used by work")]
    [InlineData("context.Run(_ => LaterAsync(), n => new Loaded(n)); async Task<int> LaterAsync() { await Task.Yield(); return State.Count; } }", "ACT009 'State', through 'LaterAsync' is used by work")]
    [InlineData("System.Func<CancellationToken, Task<int>> work = async _ => { await Task.Yield(); return State.Count; }; context.Run(work, n => new Loaded(n)); }", "ACT009 'State', through 'work' is used by work")]
    [InlineData("context.Run(_ => StopAsync(context), n => new Loaded(n)); } private static async Task<int> StopAsync(ISavedContext<ShopMessage> context) { await Task.Yield(); context.CancelReminder(new Go(1)); return 1; }", "ACT009 'CancelReminder', through 'StopAsync' is used by work")]
    public async Task WorkThatUsesTheActorThroughAnotherMethodIsReported(string rest, string expected)
    {
        var reported = await AnalyzerRun.OfAsync(Before + Shop("private void Handle(Go go, ISavedContext<ShopMessage> context) { " + rest));

        Assert.StartsWith(expected, Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("private async ValueTask Handle(Go go, ISavedContext<ShopMessage> context) { context.Run(AskAsync, n => new Loaded(n)); await AskAsync(default); }" + AskOther)]
    [InlineData("private void Handle(Go go, ISavedContext<ShopMessage> context) => context.Run(AskAsync, n => new Loaded(n)); internal async Task<int> AskAsync(CancellationToken stopping) => (await _other.SeeAsync(stopping)).Require();")]
    [InlineData("private void Handle(Go go) { }" + AskOther)]
    [InlineData("private async ValueTask Handle(Go go) => _ = await _other.SeeAsync(); private void Use(ISavedContext<ShopMessage> context) => context.Run(async _ => { await Handle(new Go(1)); return 1; }, n => new Loaded(n));")]
    public async Task AWaitThatAHandlerMayReachIsStillReported(string members) =>
        Assert.StartsWith("ACT012 'SeeAsync'", Assert.Single(await AnalyzerRun.OfAsync(Before + Shop(members))), StringComparison.Ordinal);

    [Theory]
    [InlineData("if (State.Count > 0) { State = new ShopState(0); return; } context.Run(FetchAsync, n => new Loaded(n));", false)]
    [InlineData("if (State.Count > 0) { State = new ShopState(0); } else { context.Run(FetchAsync, n => new Loaded(n)); }", false)]
    [InlineData("if (State.Count > 0) { context.Run(FetchAsync, n => new Loaded(n)); return; } State = new ShopState(0);", false)]
    [InlineData("switch (go.Count) { case 1: State = new ShopState(0); break; default: context.Run(FetchAsync, n => new Loaded(n)); break; }", false)]
    [InlineData("if (State.Count > 0) { State = new ShopState(0); } context.Run(FetchAsync, n => new Loaded(n));", true)]
    [InlineData("if (State.Count > 0) { State = new ShopState(0); context.Run(FetchAsync, n => new Loaded(n)); return; }", true)]
    [InlineData("while (true) { if (State.Count > 0) { State = new ShopState(0); if (go.Count > 1) { break; } return; } } context.Run(FetchAsync, n => new Loaded(n));", true)]
    [InlineData("foreach (var each in new[] { 1, 2 }) { if (each == 1) { State = new ShopState(0); } else { context.Run(FetchAsync, n => new Loaded(n)); } }", true)]
    [InlineData("while (true) { if (State.Count > 0) { State = new ShopState(0); return; } context.Run(FetchAsync, n => new Loaded(n)); }", true)]
    [InlineData("try { if (State.Count > 0) { State = new ShopState(0); return; } } finally { context.Run(FetchAsync, n => new Loaded(n)); }", true)]
    [InlineData("Set(); if (State.Count > 0) { context.Run(FetchAsync, n => new Loaded(n)); return; } } private void Set() { State = new ShopState(0);", true)]
    [InlineData("switch (go.Count) { case 1: State = new ShopState(0); goto default; default: context.Run(FetchAsync, n => new Loaded(n)); break; }", true)]
    public async Task WorkIsLostOnlyWhereTheStateIsChangedToo(string statements, bool isReported)
    {
        var reported = await AnalyzerRun.OfAsync(Before + Shop($"private void Handle(Go go, ISavedContext<ShopMessage> context) {{ {statements} }} {Fetch}"));

        Assert.Equal(isReported ? ["ACT017"] : [], reported.Select(each => each[..6]));
    }

    [Fact]
    public async Task WorkTheStateDoesNotWaitForCanBeMarked() =>
        Assert.Empty(await AnalyzerRun.OfAsync(Before + Shop(
            "[MayLose] private void Handle(Go go, ISavedContext<ShopMessage> context) { State = new ShopState(1); context.Run(FetchAsync, n => new Loaded(n)); }" + Fetch)));

    [Theory]
    [InlineData("await shop.AddAsync();", "ACT023 This AskOutcome is ignored")]
    [InlineData("await shop.AddAsync().ConfigureAwait(false);", "ACT023 This AskOutcome is ignored")]
    [InlineData("await Task.WhenAll(shop.AddAsync().AsTask(), shop.AddAsync().AsTask());", "ACT023 This AskOutcome is ignored")]
    [InlineData("shop.AddAsync();", "ACT023 This AskOutcome is ignored")]
    [InlineData("await shop.DeliverAsync(new Go(1), null, null, default);", "ACT023 This DeliveryOutcome is ignored")]
    [InlineData("await shop.TellAsync(new Go(1), default);", "ACT023 This TellOutcome is ignored")]
    [InlineData("await node.CatchUpAsync(SalesMessage.Kind, default);", "ACT023 This CatchUpOutcome is ignored")]
    [InlineData("(await node.CatchUpAsync(SalesMessage.Kind, default)).Require();", null)]
    [InlineData("_ = await shop.AddAsync();", null)]
    [InlineData("_ = shop.AddAsync();", null)]
    [InlineData("(await shop.AddAsync()).Require();", null)]
    [InlineData("var added = await shop.AddAsync();", null)]
    [InlineData("await shop.GoAsync(1);", "ACT023 This DeliveryOutcome is ignored")]
    [InlineData("(await shop.GoAsync(1)).Require();", null)]
    [InlineData("shop.Tell(new Go(1));", null)]
    [InlineData("await Task.Yield();", null)]
    public async Task AnOutcomeThatNobodyLooksAtIsReported(string statement, string? expected)
    {
        var reported = await AnalyzerRun.OfAsync(Before + Events + $"public static class Client {{ public static async Task UseAsync(IActorRef<ShopMessage> shop, ActorNode node) {{ {statement} await Task.Yield(); }} }}");

        Assert.Equal(expected, Assert.Single(reported.DefaultIfEmpty())?[..expected!.Length]);
    }

    [Theory]
    [InlineData("context.Schedule(new Go(1), System.TimeSpan.Zero);", "calls Schedule")]
    [InlineData("context.Stop();", "calls Stop")]
    [InlineData("(_a, _b) = (1, 2);", "sets _a")]
    [InlineData("System.Threading.Interlocked.Increment(ref _a);", "sets _a")]
    public async Task AQuestionThatDoesMoreInAnyWayIsReported(string statement, string what)
    {
        var reported = await AnalyzerRun.OfAsync(Before.Replace("[WireProtocol<string>(\"shops\")]", string.Empty, StringComparison.Ordinal) + $$"""
            public sealed partial class Shop : IActor<ShopMessage>
            {
                private int _a;
                private int _b;
                private void Handle(Go go) => _a = _b;
                private void Handle(Loaded loaded) { }
                private int Handle(Add add) => 1;
                private int Handle(See see, IActorContext<ShopMessage> context) { {{statement}} return _a; }
            }
            """);

        Assert.StartsWith($"ACT014 See is an IQuestion, which promises its asker that nothing changes, but its handler {what};", Assert.Single(reported), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public sealed record Kept(int Count) : Audited;", "Kept.By is not a constructor parameter")]
    [InlineData("public sealed record Kept(int Count) { public System.Guid Reference { get; } = System.Guid.NewGuid(); }", "Kept.Reference is not a constructor parameter")]
    [InlineData("public sealed record Kept(int Count) { internal string? Note { get; init; } }", "Kept.Note is not a constructor parameter")]
    [InlineData("public sealed record Kept(int Count) { private readonly int _twice = 2 * Count; public int Twice() => _twice; }", "Kept._twice is not a constructor parameter")]
    [InlineData("public sealed record Kept(int Count) { public int Twice => 2 * Count; public static int Most { get; } = 3; public const int Least = 1; }", null)]
    [InlineData("public sealed record Kept(string By, int Count) : Named(By);", null)]
    public void AStateThatHoldsWhatIsNotSavedIsReported(string kept, string? expected)
    {
        var run = GeneratorRun.Of($$"""
            public abstract record Audited { public string? By { get; init; } }
            public abstract record Named(string By);
            {{kept}}
            public sealed record Go(int Count);
            public union KeeperMessage(Go);
            public sealed partial class Keeper : ISavedActor<KeeperMessage, Kept>
            {
                public Kept State { get; private set; } = null!;
                private void Handle(Go go) { }
            }
            """);

        if (expected is null)
        {
            Assert.Empty(run.CompileErrors);
        }

        Assert.Equal(expected, Assert.Single(run.Reported.DefaultIfEmpty())?.GetMessage(null)[..expected!.Length]);
    }

    [Fact]
    public async Task WhatAnActorFoundByKeyKeepsInAFieldIsReported()
    {
        const string Loose = """
            public sealed partial class Shop : IActor<ShopMessage>
            {
                private int _count;
                private void Handle(Go go) => _count += go.Count;
                private void Handle(Loaded loaded) { }
                private int Handle(Add add) => 1;
                private int Handle(See see) => _count;
            }
            """;

        Assert.StartsWith("ACT008 '_count' can change but is not saved, so it is lost when the actor stops or fails; keep it in a State", Assert.Single(await AnalyzerRun.OfAsync(Before + Loose)), StringComparison.Ordinal);
        Assert.Empty(await AnalyzerRun.OfAsync(Before.Replace("[WireProtocol<string>(\"shops\")]", string.Empty, StringComparison.Ordinal) + Loose));
    }

    [Fact]
    public void AProjectionOfOneEventOfAStreamIsReported()
    {
        var reported = Assert.Single(GeneratorRun.Of("""
            using System.Collections.Generic;
            public sealed record Sold(int Count);
            [EventStream<string>("order-events")] public union OrderEvent(Sold);
            public sealed record Sales(int Count);
            public sealed record GetSales : IQuestion<int>;
            [Projection<string>("sales")] public union SalesMessage(GetSales);
            public sealed partial class ItemSales : IProjection<Sold, SalesMessage, Sales>
            {
                public Sales State { get; private set; } = new(0);
                public static IEnumerable<string> KeysOf(Sold sold) => ["a"];
                private void Handle(Sold sold) => State = new Sales(State.Count + sold.Count);
                private int Handle(GetSales request) => State.Count;
            }
            """).Reported);

        Assert.Equal("ACT018", reported.Id);
        Assert.Contains("reads Sold, which no stream has as its events", reported.GetMessage(null), StringComparison.Ordinal);
    }

    [Fact]
    public void TwoProtocolsOfOneNameAreReported()
    {
        var reported = GeneratorRun.Of(Before + "[WireProtocol<string>(\"shops\")] public union OtherMessage(Go);").Reported;

        Assert.Contains("Two unions are marked as kind shops", Assert.Single(reported).GetMessage(null), StringComparison.Ordinal);
    }

    private static string Shop(string members) => $$"""
        public sealed partial class Shop(IActorRef<ShopMessage> other) : ISavedActor<ShopMessage, ShopState>
        {
            private readonly IActorRef<ShopMessage> _other = other;
            private readonly System.Net.Http.HttpClient _http = new();
            public ShopState State { get; private set; } = new(0);
            private void Handle(Loaded loaded) => State = new ShopState(loaded.Count);
            private int Handle(Add add) => 1;
            private int Handle(See see) => State.Count;
            {{members}}
        }
        """;
}

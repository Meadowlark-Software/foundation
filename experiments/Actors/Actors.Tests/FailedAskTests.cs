using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What an asker is told when there will be no reply. The clock stands still, so nothing here times out.</summary>
public sealed class FailedAskTests : IAsyncDisposable
{
    private const string Here = "here";
    private const string There = "there";
    private const string Loose = "loose";

    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly FakeTimeProvider _time = new();
    private readonly TaskCompletionSource _wait = new();
    private readonly ConcurrentQueue<string> _supervised = [];
    private readonly List<ActorNode> _nodes = [];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(Here, Way.Throw)]
    [InlineData(Here, Way.ReplyThenThrow)]
    [InlineData(Here, Way.KeepThenThrow)]
    [InlineData(There, Way.Throw)]
    [InlineData(There, Way.ReplyThenThrow)]
    [InlineData(There, Way.KeepThenThrow)]
    public async Task AHandlerThatFailsIsToldToTheAskerAtOnce(string desk, Way way)
    {
        var node = await StartBothAsync();

        Assert.IsType<AskOutcome<string>.Failed>(await AskAsync(node, desk, new Question(way)));
    }

    [Theory]
    [InlineData(Here, There)]
    [InlineData(There, Here)]
    [InlineData(There, There)]
    public async Task AFailureAfterTheRequestWasPassedOnLeavesTheOtherToAnswer(string first, string second)
    {
        var node = await StartBothAsync();
        var (from, to) = (first, second == first ? $"{second}-2" : second);
        var asked = AskAsync(node, from, new PassTo(to, Way.Keep, ThenThrow: true));

        // Handled after the failure, so the asker would have been told of it by now.
        Assert.Equal("answer", (await AskAsync(node, from, new Question(Way.Reply))).Require());
        Assert.False(asked.IsCompleted);
        _ = await node.Get(DeskMessage.Kind, to).DeliverAsync(new AnswerKept(Beside: false, ThenThrow: false), null, null, Cancellation);

        Assert.Equal("late answer", (await asked).Require());
    }

    [Theory]
    [InlineData(Here, There)]
    [InlineData(There, Here)]
    public async Task AFailureOfTheActorItWasPassedToIsToldToTheFirstAsker(string first, string second)
    {
        var node = await StartBothAsync();

        Assert.IsType<AskOutcome<string>.Failed>(await AskAsync(node, first, new PassTo(second, Way.Throw, ThenThrow: false)));
    }

    [Fact]
    public async Task AFailureAfterAnotherActorRefusedTheRequestIsTold()
    {
        await using var system = new ChannelActorSystem(_time, Ignored.Failure);
        var stopped = system.Spawn("stopped", () => new Counter(new EventLog()));
        await system.StopAsync(stopped);
        var front = system.Spawn("front", () => new Front(stopped));

        var asked = front.CountThenFailAsync(Cancellation).AsTask();

        Assert.IsType<AskOutcome<int>.Failed>(await SoonAsync(asked));
    }

    [Theory]
    [InlineData(Here, true)]
    [InlineData(Here, false)]
    [InlineData(There, true)]
    [InlineData(There, false)]
    public async Task ALateReplyThatIsDroppedIsToldAsAFailureToItsOwnAsker(string desk, bool beside)
    {
        var node = await StartBothAsync();
        var asked = AskAsync(node, desk, new Question(Way.Keep));

        _ = await node.Get(DeskMessage.Kind, desk).DeliverAsync(new AnswerKept(beside, ThenThrow: true), null, null, Cancellation);

        Assert.IsType<AskOutcome<string>.Failed>(await asked);
    }

    [Theory]
    [InlineData(Here)]
    [InlineData(There)]
    public async Task ARequestStillWaitingWhenTheActorStopsWasNotAccepted(string desk)
    {
        var node = await StartBothAsync();
        _ = AskAsync(node, desk, new Question(Way.WaitThenStop));
        var asked = AskAsync(node, desk, new Question(Way.Reply));

        _wait.SetResult();

        Assert.IsType<TellOutcome.Stopped>(Assert.IsType<AskOutcome<string>.NotAccepted>(await asked).Reason);
    }

    [Theory]
    [InlineData(Way.Throw, false)]
    [InlineData(Way.ReplyThenThrow, true)]
    public async Task AReplyThatWentAtOnceStandsThoughTheHandlerThenFails(Way way, bool replied)
    {
        var node = await StartBothAsync();

        var asked = await AskAsync(node, $"{There}-{Loose}", new Question(way));

        Assert.Equal(replied, asked is AskOutcome<string>.Replied);
        Assert.Equal(!replied, asked is AskOutcome<string>.Failed);
    }

    [Fact]
    public async Task ASaveThatFailsIsToldToTheAsker()
    {
        var node = await StartBothAsync();
        _store.LoseNextAnswer = true;

        Assert.IsType<AskOutcome<string>.Failed>(await AskAsync(node, There, new Question(Way.Reply)));
    }

    [Fact]
    public async Task AnActorWhoseStateCannotBeReadIsToldToTheAsker()
    {
        _store[$"/desks/{There}"] = "nonsense";
        var node = await StartBothAsync();

        Assert.IsType<AskOutcome<string>.NotAccepted>(await AskAsync(node, There, new Question(Way.Reply)));
    }

    [Theory]
    [InlineData(Here, There)]
    [InlineData(There, Here)]
    [InlineData(There, There + "-2")]
    public async Task TheResultOfWorkIsTheReply(string first, string second)
    {
        var node = await StartBothAsync();

        Assert.Equal("relayed answer", (await AskAsync(node, first, new Relay(second, Way.Reply, ThenThrow: false))).Require());
        Assert.Empty(_supervised);
    }

    [Theory]
    [InlineData(Here, There)]
    [InlineData(There, Here)]
    public async Task WorkThatThrowsIsToldToTheAskerAndSupervised(string first, string second)
    {
        var node = await StartBothAsync();

        Assert.IsType<AskOutcome<string>.Failed>(await AskAsync(node, first, new Relay(second, Way.Throw, ThenThrow: false)));

        // Each handled after the failure there was supervised.
        _ = await AskAsync(node, first, new Question(Way.Reply));
        _ = await AskAsync(node, second, new Question(Way.Reply));
        Assert.Equal([first, second], _supervised.Order(StringComparer.Ordinal).OrderBy(name => name != first));
    }

    [Fact]
    public async Task AHandlerThatFailsAfterItAskedForWorkHasNoneDone()
    {
        var node = await StartBothAsync();

        Assert.IsType<AskOutcome<string>.Failed>(await AskAsync(node, Here, new Relay(There, Way.Reply, ThenThrow: true)));

        _ = await AskAsync(node, There, new Question(Way.Reply));
        Assert.Contains("\"questions\":1", _store[$"/desks/{There}"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task WorkAlreadyStartedAnswersThoughTheHandlerThenFails()
    {
        var node = await StartBothAsync();

        Assert.Equal("relayed answer", (await AskAsync(node, $"{There}-{Loose}", new Relay(Here, Way.Reply, ThenThrow: true))).Require());
    }

    [Theory]
    [InlineData(Here, There)]
    [InlineData(There, Here)]
    public async Task WorkCutShortByAStopIsToldToTheAskerAsAFailure(string first, string second)
    {
        var node = await StartBothAsync();
        var asked = AskAsync(node, first, new Relay(second, Way.Keep, ThenThrow: false));
        _ = AskAsync(node, first, new Question(Way.WaitThenStop));

        _wait.SetResult();

        Assert.IsType<AskOutcome<string>.Failed>(await asked);
        Assert.Empty(_supervised);
    }

    [Fact]
    public async Task WorkRepliesToAnEarlierRequest()
    {
        var node = await StartBothAsync();
        var asked = AskAsync(node, There, new Question(Way.Keep));

        _ = await node.Get(DeskMessage.Kind, There).DeliverAsync(new AnswerKept(Beside: true, ThenThrow: false), null, null, Cancellation);

        Assert.Equal("late answer", (await asked).Require());
    }

    private static Task<AskOutcome<string>> AskAsync(ActorNode node, string desk, DeskMessage request) =>
        SoonAsync(node.Get(DeskMessage.Kind, desk).Ask<string>(request, null, Cancellation).AsTask());

    // On the real clock, so an asker who is told nothing fails the test.
    private static Task<T> SoonAsync<T>(Task<T> asked) => asked.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System, Cancellation);

    /// <returns>The node the tests ask from.</returns>
    private async Task<ActorNode> StartBothAsync()
    {
        await StartAsync(There);
        return await StartAsync(Here);
    }

    private async Task<ActorNode> StartAsync(string name)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, new DeskPlacement(), _network, _time, _store);
        _nodes.Add(node);
        node.Serve(
            DeskMessage.Kind,
            key => key.EndsWith(Loose, StringComparison.Ordinal) ? (IActorRole<DeskMessage>)new LooseDesk(Find) : new Desk(Find, _wait.Task),
            new SpawnOptions { Supervision = Resume });
        await node.StartAsync(Cancellation);
        return node;

        IActorRef<DeskMessage> Find(string other) => node.Get(DeskMessage.Kind, other);
    }

    private SupervisorDirective Resume(ActorPath actor, Exception error)
    {
        if (error is TimeoutException)
        {
            return new SupervisorDirective.Stop();
        }

        _supervised.Enqueue(actor.Name);
        return new SupervisorDirective.Resume();
    }

    /// <summary>Puts a desk on the node its key starts with.</summary>
    private sealed class DeskPlacement : IActorPlacement
    {
        public string OwnerOf(string kind, string key) => key.StartsWith(There, StringComparison.Ordinal) ? There : Here;
    }
}

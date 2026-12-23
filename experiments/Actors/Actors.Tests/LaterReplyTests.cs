using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Replies given while handling a later message, to an <see cref="Asker{TReply}"/> kept in the state.</summary>
public sealed class LaterReplyTests : IAsyncDisposable
{
    private const string Front = "front";
    private const string Back = "back";
    private const string KitchenPath = "/kitchens/k";
    private const string DinerPath = "/diners/d";

    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["diners"] = [Front], ["kitchens"] = [Back] });

    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly ConcurrentQueue<CommandId?> _cooked = new();
    private bool _isBurning;
    private ActorNode? _front;
    private ActorNode? _back;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private ActorNode FrontNode => _front ?? throw new InvalidOperationException("Start first.");

    public async ValueTask DisposeAsync()
    {
        foreach (var node in new[] { _front, _back })
        {
            if (node is not null)
            {
                await node.DisposeAsync();
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OneWhoAskedIsRepliedToByALaterMessage(bool restarts)
    {
        await StartAsync();
        var ask = Ask("soup");
        await UntilSavedAsync(KitchenPath, "\"ask/front/");

        await RestartBackAsync(restarts);
        await ServeAsync();

        Assert.Equal("soup #1", (await ask).Require());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OneWhoSentIsRepliedToByALaterMessageOnce(bool restarts)
    {
        await StartAsync();
        _ = await FrontNode.Get(DinerMessage.Kind, "d").DeliverAsync(new Dine("soup"), null, null, Cancellation);
        await UntilSavedAsync(DinerPath, "\"awaited\":[{");
        _ = await FrontNode.Get(DinerMessage.Kind, "d").DeliverAsync(new Dine("stew"), null, null, Cancellation);
        await UntilSavedAsync(KitchenPath, "\"dish\":\"stew\"");

        await RestartBackAsync(restarts);
        _network.LoseAnswers(2);
        await ServeAsync();

        await UntilSavedAsync(DinerPath, "stew: stew #2");
        await UntilSavedAsync(KitchenPath, "\"unsent\":[]");
        Assert.Equal(["soup: soup #1", "stew: stew #2"], (await FrontNode.Get(DinerMessage.Kind, "d").GetMealsAsync(Cancellation)).Require());
        Assert.DoesNotContain("awaited", _store[DinerPath], StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneCanBeRepliedToAtOnceWithNothingSentLater()
    {
        await StartAsync();

        Assert.Equal("water at once", (await Ask("water")).Require());
        _ = await FrontNode.Get(DinerMessage.Kind, "d").DeliverAsync(new Dine("water"), null, null, Cancellation);

        await UntilSavedAsync(DinerPath, "water: water at once");
        Assert.DoesNotContain("sends", _store[KitchenPath], StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneWhoseHandlerFailsAfterKeepingItIsToldAndNotKept()
    {
        await StartAsync();
        _isBurning = true;

        Assert.IsType<AskOutcome<string>.Failed>(await Ask("soup"));

        _isBurning = false;
        await ServeAsync();
        Assert.DoesNotContain("soup", _store[KitchenPath] ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHandlerIsToldTheSameOfAMessageEachTimeItComes()
    {
        await StartAsync();
        _isBurning = true;
        _ = await FrontNode.Get(DinerMessage.Kind, "d").DeliverAsync(new Dine("soup"), null, null, Cancellation);
        while (_cooked.Count < 3)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }

        Assert.StartsWith("/diners/d@", Assert.Single(_cooked.Distinct())?.Source, StringComparison.Ordinal);
        _cooked.Clear();
        _isBurning = false;
        _ = await FrontNode.Get(KitchenMessage.Kind, "other").DeliverAsync(new Cook("stew"), null, null, Cancellation);
        Assert.Contains(null, _cooked);
    }

    [Fact]
    public async Task OneWhoIsKeptButNotSavedIsToldAtOnce()
    {
        await StartAsync();

        Assert.IsType<AskOutcome<string>.Failed>(await Ask("air"));
    }

    [Fact]
    public async Task NobodyIsRepliedToWhenTheRequestWasOnlyTold()
    {
        await StartAsync();
        _ = await FrontNode.Get(KitchenMessage.Kind, "k").DeliverAsync(new Cook("soup"), null, null, Cancellation);

        await ServeAsync();

        Assert.Contains("\"served\":1", _store[KitchenPath], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReplyToAnAskOfAnEarlierRunOfANodeDoesNotReachAnother()
    {
        await StartAsync();
        var lost = Ask("soup");
        await UntilSavedAsync(KitchenPath, "\"ask/front/");
        await FrontNode.DisposeAsync();
        _front = await StartNodeAsync(Front);
        var ask = Ask("stew");
        await UntilSavedAsync(KitchenPath, "\"dish\":\"stew\"");

        await ServeAsync();

        Assert.Equal("stew #2", (await ask).Require());
        Assert.False(lost.IsCompleted);
    }

    private Task<AskOutcome<string>> Ask(string dish) =>
        FrontNode.Get(KitchenMessage.Kind, "k").Ask<string>(new Cook(dish), TimeSpan.FromSeconds(20), Cancellation).AsTask();

    // As one command, so that however often its answer is lost, it is handled once.
    private async Task ServeAsync()
    {
        DeliveryOutcome? outcome = null;
        while (outcome is not DeliveryOutcome.Handled)
        {
            try
            {
                outcome = await FrontNode.Get(KitchenMessage.Kind, "k").DeliverAsync(new Serve(), null, new CommandId("waiter", 1), Cancellation);
            }
            catch (TimeoutException)
            {
                outcome = null;
            }
        }
    }

    private async Task RestartBackAsync(bool restarts)
    {
        if (restarts && _back is not null)
        {
            await _back.DisposeAsync();
            _back = await StartNodeAsync(Back);
        }
    }

    private async Task StartAsync()
    {
        _back = await StartNodeAsync(Back);
        _front = await StartNodeAsync(Front);
    }

    private async Task<ActorNode> StartNodeAsync(string name)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, Placement, _network, TimeProvider.System, _store);
        node.Serve(KitchenMessage.Kind, _ => new Kitchen(Cooking));
        node.Serve(DinerMessage.Kind, _ => new Diner(node));
        await node.StartAsync(Cancellation);
        return node;
    }

    private void Cooking(CommandId? command)
    {
        _cooked.Enqueue(command);
        if (_isBurning)
        {
            throw new InvalidOperationException("The kitchen is on fire.");
        }
    }

    private async Task UntilSavedAsync(string path, string expected)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (_store[path]?.Contains(expected, StringComparison.Ordinal) is not true)
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"Expected {expected} in {_store[path]}.");
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }
}

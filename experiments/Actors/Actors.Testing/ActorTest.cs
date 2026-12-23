using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// Runs actors for a test under the conditions that are rare elsewhere, so that a test of what an actor does also finds
/// what it would lose or do twice.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Each actor lives on a node of its own, so every message, reply and state crosses as JSON.</item>
/// <item>An actor that keeps its state starts again after each message, unless it has a timer, a child, a watch or work.</item>
/// <item>
/// Each durable message, sent with <c>Send</c> or given a <see cref="CommandId"/>, is handled again after a save that is
/// refused, after one whose answer is lost, and once more when it is done.
/// </item>
/// <item>The reply to a request sent with <c>Send</c> is handled again after a save that is refused, too.</item>
/// <item>A reminder set with <c>Remind</c> is handled again after a save that is refused, too, once the test's clock is past it.</item>
/// <item>One of those whose handler throws is tried again at once, as a node would after a while.</item>
/// </list>
/// The same happens each time, with nothing left to chance. A message that is only told or asked arrives once, as losing it
/// would fail a test of an actor that is right.
/// </remarks>
public sealed class ActorTest : IAsyncDisposable
{
    private const string Tester = "test";

    private static readonly CommandId Nothing = new(string.Empty, 0);

    private readonly ConcurrentDictionary<string, Lazy<Task<ActorNode>>> _nodes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Action<ActorNode>> _kinds = new(StringComparer.Ordinal);
    private readonly TestPlacement _placement = new();
    private readonly TestStore _store;
    private readonly TestFailures _failures = new();
    private readonly TestNetwork _network;
    private readonly TimeProvider _time;
    private readonly ActorNode _tester;

    /// <summary>Initializes a new instance of the <see cref="ActorTest"/> class.</summary>
    /// <param name="time">The clock the actors read and waits are measured on, or <see langword="null"/> for the real one.</param>
    public ActorTest(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _store = new TestStore(_time);
        _network = new TestNetwork(_placement, _store, _failures, StartAsync);
        _tester = Make(Tester);
    }

    /// <summary>Serves a kind, starting each of its actors at the first message to its key.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="factory">Makes the actor of a key, given the node it finds others on. It is called after each message, not once.</param>
    /// <param name="options">Each actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    public void Serve<TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<IActorNode, TKey, IActor<TMessage>> factory, SpawnOptions? options = null)
    {
        var given = options ?? SpawnOptions.Default;
        var hostile = given with
        {
            RestartsAfterEachMessage = true,
            Failing = _failures.Fail,
            Supervision = (actor, error) => error is SimulatedFailureException ? new SupervisorDirective.Resume() : given.Supervision(actor, error),
        };
        if (!_kinds.TryAdd(kind.Name, node => node.Serve(kind, key => factory(node, key), hostile)))
        {
            throw new InvalidOperationException($"'{kind.Name}' is already served.");
        }
    }

    /// <summary>Gets the address of an actor, as another process would.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, already served.</param>
    /// <param name="key">The actor's key, not empty and without <c>/</c>.</param>
    /// <returns>The address.</returns>
    public IActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key) => _kinds.ContainsKey(kind.Name)
        ? _tester.Get(kind, key)
        : throw new InvalidOperationException($"'{kind.Name}' is not served; call {nameof(Serve)} first.");

    /// <summary>Has the next save of an actor fail, as when its store is down, which undoes what the handler did.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="key">The actor's key.</param>
    public void FailNextSave<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key) =>
        _store.FailNextSave(ActorPath.TopLevel(kind.Name).Child(kind.EncodeKey(key)));

    /// <summary>
    /// Waits until every message sent has been handled, and those its handler sent, and so on, and every reminder that
    /// is due by the test's clock. It does not wait for a timer, for work given to <c>Run</c>, or for what an actor tells itself. A handler may throw on a message that is tried again,
    /// if it then handles it.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait, which has no end while actors go on sending.</param>
    /// <returns>A task that completes when all is handled.</returns>
    /// <exception cref="AggregateException">A handler threw, ten times where the message is tried again, or a message was lost.</exception>
    public async Task SettleAsync(CancellationToken cancellationToken)
    {
        if (await TakeFailuresAsync(cancellationToken).ConfigureAwait(false) is { Count: > 0 } failures)
        {
            throw new AggregateException(
                $"Failed: {string.Join(", ", failures.Select(failure => $"'{failure.Actor}'"))}.", failures.Select(failure => failure.Error));
        }
    }

    /// <summary>
    /// Waits as <see cref="SettleAsync"/> does, or until something fails, for a test that expects a failure. Those it takes
    /// no longer fail <see cref="SettleAsync"/>.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The failures, of which there are none if all was handled.</returns>
    public async Task<IReadOnlyList<ActorFailure>> TakeFailuresAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var carried = _network.Carried;
            foreach (var (name, node) in _nodes)
            {
                // Forgetting a message never sent changes nothing, and is done only after what was sent before it.
                if (_placement.ActorOn(name) is { } actor)
                {
                    var each = await node.Value.ConfigureAwait(false);
                    await each.Actors.ForgetAsync(actor, Nothing, SentAnswer.None).WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            var isSettled = _network.IsQuiet && _network.Carried == carried && !_store.HasUnsent;
            if (_failures.Take(isSettled) is var failures && (failures.Count > 0 || isSettled))
            {
                return failures;
            }

            // On the real clock, as a test's own may stand still.
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes.Values)
        {
            await (await node.Value.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
        }

        await _tester.DisposeAsync().ConfigureAwait(false);
    }

    private ActorNode Make(string name) => new(
        options: new ActorNodeOptions { Name = name, ActorFailed = _failures.Add, FirstRetryDelay = TimeSpan.Zero },
        placement: _placement,
        transport: new TestTransport(_network, name),
        time: _time,
        store: _store);

    private Task<ActorNode> StartAsync(string name) => _nodes.GetOrAdd(name, each => new Lazy<Task<ActorNode>>(() => MakeAndStartAsync(each))).Value;

    private async Task<ActorNode> MakeAndStartAsync(string name)
    {
        // The tester serves nothing, but listens for replies.
        var node = name == Tester ? _tester : Make(name);
        if (_placement.ActorOn(name) is { } actor && _kinds.TryGetValue(actor.Parent?.Name ?? string.Empty, out var serve))
        {
            serve(node);
        }

        await node.StartAsync(CancellationToken.None).ConfigureAwait(false);
        return node;
    }
}

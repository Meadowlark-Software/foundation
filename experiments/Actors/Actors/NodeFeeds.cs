namespace Meadowlark.Foundation.Actors;

/// <summary>Gives the kinds a node serves their events. One of the nodes that serve a kind does so for all of them.</summary>
/// <remarks>
/// It saves how far it is after each page. Another node that takes over, or this one after a crash, starts from there, so an actor may
/// be given an event again, which it knows by its number.
/// </remarks>
internal sealed class NodeFeeds
{
    // The key by which a kind's reader is placed as its actors are. It is nobody's, but shares the work of reading out.
    public const string Reader = "=reader";

    private const int PageSize = 256;

    // Between looks at how far another node is, which the store does not tell of itself.
    private static readonly TimeSpan LookDelay = TimeSpan.FromMilliseconds(10);

    private readonly List<EventFeed> _feeds = [];
    private readonly NodeWork _work;
    private readonly NodePlacement _placement;
    private readonly INodeActors _actors;
    private readonly IEventLog? _log;
    private readonly INodeStore? _store;
    private readonly TimeProvider _time;

    public NodeFeeds(NodeWork work, NodePlacement placement, INodeActors actors, IEventLog? log, INodeStore? store, TimeProvider time)
    {
        _work = work;
        _placement = placement;
        _actors = actors;
        _log = log;
        _store = store;
        _time = time;
    }

    public void Add(EventFeed feed)
    {
        Require();
        _feeds.Add(feed);
    }

    /// <summary>Saves where each kind starts, unless it has, so that a reaction is given all that is published from now on.</summary>
    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        foreach (var feed in _feeds)
        {
            var (log, store) = Require();
            await FindPositionAsync(feed, log, store, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Start()
    {
        foreach (var feed in _feeds)
        {
            _work.Run(stopping => RunAsync(feed, stopping));
        }
    }

    /// <summary>Tells whether this node gives a kind events.</summary>
    public bool IsGiven(string kind) => _feeds.Exists(feed => feed.Kind == kind);

    /// <summary>Counts the events that a kind has yet to be given.</summary>
    /// <returns>The count, or <see langword="null"/> if no node has yet started to give it any.</returns>
    public async Task<ulong?> CountUnreadAsync(string kind, CancellationToken cancellationToken)
    {
        var (log, store) = Require();

        // Loaded first, as the other way about it could be past the end.
        var position = await FeedPosition.LoadAsync(store, kind).ConfigureAwait(false);
        if (position?.Stream is null)
        {
            return null;
        }

        var end = await log.FindEndAsync(position.Stream, cancellationToken).ConfigureAwait(false);
        return position.Log == end.Log ? end.Last - Math.Min(end.Last, position.Last) : end.Last;
    }

    /// <summary>Waits until a kind was given all the events of its stream that there are, and those that an actor has saved but not published.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="publisher">The actor, or <see langword="null"/> for none.</param>
    /// <param name="timeout">How long to wait at most.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    public async Task<CatchUpOutcome> CatchUpAsync(string kind, ActorPath? publisher, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(timeout, _time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await CatchUpAsync(kind, publisher, wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new CatchUpOutcome.TimedOut();
        }
    }

    private async Task<CatchUpOutcome> CatchUpAsync(string kind, ActorPath? publisher, CancellationToken cancellationToken)
    {
        var (log, store) = Require();
        if (await FindStreamAsync().ConfigureAwait(false) is not { } stream)
        {
            return new CatchUpOutcome.NotServed();
        }

        if (publisher is not null)
        {
            // Only those there are now, as it may go on publishing for good.
            var unpublished = await UnpublishedAsync().ConfigureAwait(false);
            while (unpublished.Count > 0 && (await UnpublishedAsync().ConfigureAwait(false)).Intersect(unpublished).Any())
            {
                await Task.Delay(LookDelay, _time, cancellationToken).ConfigureAwait(false);
            }
        }

        var end = await log.FindEndAsync(stream, cancellationToken).ConfigureAwait(false);
        while (await FeedPosition.LoadAsync(store, kind).ConfigureAwait(false) is var position && (position?.Log != end.Log || position.Last < end.Last))
        {
            if (!await IsServedAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
            {
                return new CatchUpOutcome.NotServed();
            }

            await Task.Delay(LookDelay, _time, cancellationToken).ConfigureAwait(false);
            if (position?.Log != end.Log)
            {
                // The log may have started over, and then has another end.
                end = await log.FindEndAsync(stream, cancellationToken).ConfigureAwait(false);
            }
        }

        return new CatchUpOutcome.CaughtUp();

        // The first node to serve the kind saves which stream it is given.
        async Task<string?> FindStreamAsync()
        {
            while (true)
            {
                if (await FeedPosition.LoadAsync(store, kind).ConfigureAwait(false) is { Stream: { } known })
                {
                    return known;
                }

                if (!await IsServedAsync().WaitAsync(cancellationToken).ConfigureAwait(false))
                {
                    return null;
                }

                await Task.Delay(LookDelay, _time, cancellationToken).ConfigureAwait(false);
            }
        }

        // One that has just come may not be known here yet.
        async Task<bool> IsServedAsync()
        {
            if (_placement.OwnerOf(kind, Reader) is null)
            {
                await _placement.RefreshAsync().ConfigureAwait(false);
            }

            return _placement.OwnerOf(kind, Reader) is not null;
        }

        async Task<IReadOnlyList<CommandId>> UnpublishedAsync() =>
            await store.LoadAsync(publisher).ConfigureAwait(false) is { Json: { } json } ? Outbox.UnpublishedIn(json, stream) : [];
    }

    private (IEventLog Log, INodeStore Store) Require() => _log is not null && _store is not null
        ? (_log, _store)
        : throw new InvalidOperationException($"This node was given no {nameof(IEventLog)}, or no {nameof(INodeStore)}, so it cannot read events.");

    private async Task RunAsync(EventFeed feed, CancellationToken stopping)
    {
        var (log, store) = Require();
        while (true)
        {
            // Taken before the look, so that no change after it is missed.
            var changed = _work.Changed;
            if (IsHere(feed))
            {
                await _work.TryUntilDoneAsync(() => ReadWhileHereAsync(feed, log, store, stopping), stopping).ConfigureAwait(false);
            }
            else
            {
                await changed.WaitAsync(stopping).ConfigureAwait(false);
            }
        }
    }

    private bool IsHere(EventFeed feed) => _actors.IsHere(ActorPath.TopLevel(feed.Kind).Child(Reader));

    /// <returns><see langword="null"/>, to look again at whether the reader is here, and where it is.</returns>
    private async Task<string?> ReadWhileHereAsync(EventFeed feed, IEventLog log, INodeStore store, CancellationToken stopping)
    {
        if (await FindPositionAsync(feed, log, store, stopping).ConfigureAwait(false) is not { } position)
        {
            return null;
        }

        using var ending = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var events = log.ReadAsync(feed.Stream, position.Last, ending.Token).GetAsyncEnumerator(ending.Token);
        var next = events.MoveNextAsync().AsTask();
        var isAnySaved = false;
        try
        {
            while (true)
            {
                var changed = _work.Changed;
                if (!IsHere(feed))
                {
                    return null;
                }

                await Task.WhenAny(next, changed).WaitAsync(stopping).ConfigureAwait(false);
                var page = new List<LoggedEvent>();
                while (page.Count < PageSize && next.IsCompleted)
                {
                    if (!await next.ConfigureAwait(false))
                    {
                        return "Ended";
                    }

                    page.Add(events.Current);
                    next = events.MoveNextAsync().AsTask();
                }

                if (page is [.., var last])
                {
                    await GiveAsync(feed, page, position.Log, stopping).ConfigureAwait(false);
                    if (await (position with { Last = last.Number }).SaveAsync(store, feed.Kind).ConfigureAwait(false) is not { } saved)
                    {
                        // Another reads too, as when this one was frozen. Whoever it is to be is seen anew.
                        return null;
                    }

                    position = saved;
                    isAnySaved = true;
                }
            }
        }
#pragma warning disable CA1031 // After some success, the next attempt need not wait as long as after a failure on failure.
        catch (Exception) when (isAnySaved && !stopping.IsCancellationRequested)
#pragma warning restore CA1031
        {
            return null;
        }
        finally
        {
            await ending.CancelAsync().ConfigureAwait(false);
            await ((Task)next).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await events.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task<FeedPosition?> FindPositionAsync(EventFeed feed, IEventLog log, INodeStore store, CancellationToken stopping)
    {
        var position = await FeedPosition.LoadAsync(store, feed.Kind).ConfigureAwait(false);
        var end = await log.FindEndAsync(feed.Stream, stopping).ConfigureAwait(false);
        if (position?.Log == end.Log && position.Stream == feed.Stream)
        {
            return position;
        }

        // Saved at once, so that a reaction that stops before its first event still gets it. All of a new log came after
        // whatever was handled of the one before it.
        var isOwn = position is not null && (position.Stream is null || position.Stream == feed.Stream);
        var first = isOwn && position!.Log == end.Log ? position.Last : isOwn || feed.Reads.IsFromTheFirst ? 0 : end.Last; // Not null, as was just checked.
        return await new FeedPosition(Stream: feed.Stream, Log: end.Log, Last: first, Revision: position?.Revision ?? 0).SaveAsync(store, feed.Kind).ConfigureAwait(false);
    }

    /// <summary>Gives a page of events, those for one actor in order, until all are handled.</summary>
    private async Task GiveAsync(EventFeed feed, List<LoggedEvent> page, string log, CancellationToken stopping)
    {
        var source = $"{feed.Stream}@{log}";
        var byKey = new Dictionary<string, List<(ulong Number, Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Give)>>(StringComparer.Ordinal);
        foreach (var logged in page)
        {
            foreach (var (key, give) in await ReadAsync(feed, logged, stopping).ConfigureAwait(false))
            {
                if (!byKey.TryGetValue(key, out var events))
                {
                    byKey[key] = events = [];
                }

                events.Add((logged.Number, give));
            }
        }

        await Task.WhenAll(byKey.Select(async each =>
        {
            foreach (var (number, give) in each.Value)
            {
                await TryUntilHandledAsync((feed, each.Key), new CommandId(source, number), give, stopping).ConfigureAwait(false);
            }
        })).ConfigureAwait(false);
    }

    /// <summary>Reads an event, or waits at one that cannot be until a node comes or goes, as to skip it would leave a projection wrong with nobody knowing.</summary>
    private async Task<IReadOnlyList<(string Key, Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Give)>> ReadAsync(
        EventFeed feed, LoggedEvent logged, CancellationToken stopping)
    {
        var changed = _work.Changed;
        try
        {
            var given = new GivenEvent(logged.Json, logged.Key, logged.PublishedAt);
            return [.. feed.KeysOf(given).Select(key => (key, Giving(key, given)))];
        }
#pragma warning disable CA1031 // Whatever the event or KeysOf throws, it does so each time.
        catch (Exception error)
#pragma warning restore CA1031
        {
            _actors.ReportStuck(
                feed.Kind, Reader, $"Event {logged.Number} of '{feed.Stream}', about '{logged.Key}', cannot be read. '{feed.Kind}' is given no more until a node starts that can. {error.Message}");
            await changed.WaitAsync(stopping).ConfigureAwait(false);
            throw;
        }

        Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Giving(string key, GivenEvent given) =>
            (command, cancellationToken) => feed.Give(key, given, command, cancellationToken);
    }

    private async Task TryUntilHandledAsync(
        (EventFeed Feed, string Key) to, CommandId command, Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> give, CancellationToken stopping)
    {
        var failures = 0;
        await _work.TryUntilDoneAsync(
            async () =>
            {
                var outcome = await give(command, stopping).ConfigureAwait(false);
                if (outcome is DeliveryOutcome.Failed or DeliveryOutcome.TimedOut && ++failures == NodeWork.FailuresToReport)
                {
                    _actors.ReportStuck(
                        to.Feed.Kind, to.Key, $"Event {command.Number} of '{to.Feed.Stream}' was given {failures} times without being handled. It is given again until it is, and '{to.Feed.Kind}' waits for that.");
                }

                return outcome switch
                {
                    DeliveryOutcome.Handled => null,
                    DeliveryOutcome.Failed => nameof(WireAnswer.Failed),
                    DeliveryOutcome.TimedOut => nameof(WireAnswer.TimedOut),
                    DeliveryOutcome.NotAccepted => nameof(DeliveryOutcome.NotAccepted),
                };
            },
            stopping).ConfigureAwait(false);
    }
}

namespace Meadowlark.Foundation.Actors;

/// <summary>Gives the kinds a node serves their events. One of the nodes that serve a kind does so for all of them.</summary>
/// <remarks>
/// It saves how far it is after each page. Another node that takes over, or this one after a crash, starts from there, so an actor may
/// be given an event again, which it knows by its number.
/// </remarks>
internal sealed class NodeFeeds
{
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
            await ReaderOf(feed).FindPositionAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public void Start()
    {
        foreach (var feed in _feeds)
        {
            _work.Run(ReaderOf(feed).RunAsync);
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
    /// <param name="key">The only key it matters for, or <see langword="null"/> for all.</param>
    /// <param name="timeout">How long to wait at most.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    public async Task<CatchUpOutcome> CatchUpAsync(string kind, ActorPath? publisher, string? key, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(timeout, _time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await CatchUpAsync(kind, publisher, key, wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new CatchUpOutcome.TimedOut();
        }
    }

    private async Task<CatchUpOutcome> CatchUpAsync(string kind, ActorPath? publisher, string? key, CancellationToken cancellationToken)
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
        while (true)
        {
            var position = await FeedPosition.LoadAsync(store, kind).ConfigureAwait(false);
            if (position?.Log == end.Log && position.Read >= end.Last)
            {
                return position.Held.Any(held => (key is null || held.Key == key) && held.Value <= end.Last) ? new CatchUpOutcome.Held() : new CatchUpOutcome.CaughtUp();
            }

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
            if (_placement.OwnerOf(kind, FeedReader.Key) is null)
            {
                await _placement.RefreshAsync().ConfigureAwait(false);
            }

            return _placement.OwnerOf(kind, FeedReader.Key) is not null;
        }

        async Task<IReadOnlyList<CommandId>> UnpublishedAsync() =>
            await store.LoadAsync(publisher).ConfigureAwait(false) is { Json: { } json } ? Outbox.UnpublishedIn(json, stream) : [];
    }

    private FeedReader ReaderOf(EventFeed feed)
    {
        var (log, store) = Require();
        return new FeedReader(feed, _work, _actors, log, store);
    }

    private (IEventLog Log, INodeStore Store) Require() => _log is not null && _store is not null
        ? (_log, _store)
        : throw new InvalidOperationException($"This node was given no {nameof(IEventLog)}, or no {nameof(INodeStore)}, so it cannot read events.");
}

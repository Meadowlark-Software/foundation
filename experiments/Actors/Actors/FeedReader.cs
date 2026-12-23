namespace Meadowlark.Foundation.Actors;

/// <summary>Gives one kind its events, in order for each key, while this node is the one that does.</summary>
/// <remarks>
/// A key that keeps failing to handle an event is held at it: the others go on, and it is given that event again, and then those that
/// came after, until it has them all. Nothing is skipped.
/// </remarks>
internal sealed class FeedReader
{
    /// <summary>The key by which a kind's reader is placed as its actors are. It is nobody's, but shares the work of reading out.</summary>
    public const string Key = "=reader";

    /// <summary>How many keys can be held. When more fail, it is no longer some events that are wrong, but the kind, or what it needs.</summary>
    public const int MostHeld = 100;

    private const int PageSize = 256;

    // Enough for a passing fault, and soon over, as the others in the page wait for it.
    private const int FailuresToHold = 3;

    private readonly EventFeed _feed;
    private readonly NodeWork _work;
    private readonly INodeActors _actors;
    private readonly IEventLog _log;
    private readonly INodeStore _store;

    // Whether it was told that too many keys fail, since the last page that was done.
    private bool _isFull;

    public FeedReader(EventFeed feed, NodeWork work, INodeActors actors, IEventLog log, INodeStore store)
    {
        _feed = feed;
        _work = work;
        _actors = actors;
        _log = log;
        _store = store;
    }

    private bool IsHere => _actors.IsHere(ActorPath.TopLevel(_feed.Kind).Child(Key));

    /// <summary>Gives the events whenever this node is to, until it stops.</summary>
    public async Task RunAsync(CancellationToken stopping)
    {
        while (true)
        {
            // Taken before the look, so that no change after it is missed.
            var changed = _work.Changed;
            if (IsHere)
            {
                await _work.TryUntilDoneAsync(() => ReadWhileHereAsync(stopping), stopping).ConfigureAwait(false);
            }
            else
            {
                await changed.WaitAsync(stopping).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Finds where to go on, and saves that if it is new.</summary>
    /// <returns>The position, or <see langword="null"/> when another node saved its own meanwhile.</returns>
    public async Task<FeedPosition?> FindPositionAsync(CancellationToken stopping)
    {
        var position = await FeedPosition.LoadAsync(_store, _feed.Kind).ConfigureAwait(false);
        var end = await _log.FindEndAsync(_feed.Stream, stopping).ConfigureAwait(false);
        var isOwn = position is not null && (position.Stream is null || position.Stream == _feed.Stream);
        if (isOwn && position!.Log == end.Log) // Not null, as was just checked.
        {
            return position.Stream is null ? await (position with { Stream = _feed.Stream }).SaveAsync(_store, _feed.Kind).ConfigureAwait(false) : position;
        }

        // Saved at once, so that a reaction that stops before its first event still gets it. All of a new log came after
        // whatever was handled of the one before it.
        var first = isOwn || _feed.Reads.IsFromTheFirst ? 0 : end.Last;
        return await new FeedPosition(Stream: _feed.Stream, Log: end.Log, Read: first, Revision: position?.Revision ?? 0).SaveAsync(_store, _feed.Kind).ConfigureAwait(false);
    }

    /// <returns><see langword="null"/>, to look again at whether the reader is here, and where it is, or a word for what it has to wait for.</returns>
    private async Task<string?> ReadWhileHereAsync(CancellationToken stopping)
    {
        if (await FindPositionAsync(stopping).ConfigureAwait(false) is not { } position)
        {
            return null;
        }

        using var progress = new FeedProgress(position, _store, _feed.Kind);
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var catchingUp = new List<Task>();
        var events = _log.ReadAsync(_feed.Stream, position.Read, ending.Token).GetAsyncEnumerator(ending.Token);
        var next = events.MoveNextAsync().AsTask();
        var isAnySaved = false;
        try
        {
            CatchUp(position.Held.Keys);
            while (true)
            {
                var changed = _work.Changed;
                if (!IsHere)
                {
                    return null;
                }

                await Task.WhenAny(next, changed, progress.Lost).WaitAsync(stopping).ConfigureAwait(false);
                if (progress.Lost.IsCompleted)
                {
                    // Another reads too, as when this one was frozen. Whoever it is to be is seen anew.
                    return null;
                }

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
                    var before = progress.Position.Held;
                    if (!await progress.ChangeAsync(at => GiveAsync(page, at, last.Number, stopping), stopping).ConfigureAwait(false))
                    {
                        return progress.Lost.IsCompleted ? null : "Held";
                    }

                    _isFull = false;
                    isAnySaved = true;
                    CatchUp(progress.Position.Held.Keys.Where(key => !before.ContainsKey(key)));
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
            await Task.WhenAll(catchingUp).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await events.DisposeAsync().ConfigureAwait(false);
        }

        void CatchUp(IEnumerable<string> keys)
        {
            catchingUp.RemoveAll(each => each.IsCompleted);
            catchingUp.AddRange(keys.Select(key => _work.TryUntilDoneAsync(() => CatchUpAsync(key, progress, ending.Token), ending.Token)));
        }
    }

    /// <summary>Gives a page of events, those for one key in order, until all are handled or held.</summary>
    /// <returns>The position after it, or <see langword="null"/> if more keys fail than can be held.</returns>
    private async Task<FeedPosition?> GiveAsync(List<LoggedEvent> page, FeedPosition position, ulong last, CancellationToken stopping)
    {
        var byKey = new Dictionary<string, List<(ulong Number, GivenEvent Given)>>(StringComparer.Ordinal);
        foreach (var logged in page)
        {
            var given = new GivenEvent(logged.Json, logged.Key, logged.PublishedAt);
            foreach (var key in (await FindKeysAsync(logged, given, stopping).ConfigureAwait(false)).Where(key => !position.Held.ContainsKey(key)))
            {
                if (!byKey.TryGetValue(key, out var events))
                {
                    byKey[key] = events = [];
                }

                events.Add((logged.Number, given));
            }
        }

        var failed = await Task.WhenAll(byKey.Select(async each =>
        {
            foreach (var (number, given) in each.Value)
            {
                if (!await TryGiveAsync(each.Key, position.CommandOf(number), given, stopping).ConfigureAwait(false))
                {
                    return KeyValuePair.Create(each.Key, number);
                }
            }

            return default;
        })).ConfigureAwait(false);

        var held = failed.Where(each => each.Key is not null).ToList();
        if (position.Held.Count + held.Count > MostHeld)
        {
            if (!_isFull)
            {
                _isFull = true;
                _actors.ReportStuck(
                    _feed.Kind, Key, $"More than {MostHeld} keys of '{_feed.Kind}' fail to handle an event of '{_feed.Stream}', so it is given no more until fewer do.");
            }

            return null;
        }

        foreach (var (key, number) in held)
        {
            _actors.ReportStuck(
                _feed.Kind, key, $"Event {number} of '{_feed.Stream}' was given {FailuresToHold} times without being handled. It is given again until it is. Later ones for '{key}' wait for that, and those for others do not.");
        }

        return position with { Read = last, Held = position.Held.AddRange(held) };
    }

    /// <summary>Finds who an event is for, or waits at one that cannot be read until a node comes or goes, as to skip it would leave a projection wrong with nobody knowing.</summary>
    private async Task<IReadOnlyList<string>> FindKeysAsync(LoggedEvent logged, GivenEvent given, CancellationToken stopping)
    {
        var changed = _work.Changed;
        try
        {
            return _feed.KeysOf(given);
        }
#pragma warning disable CA1031 // Whatever the event or KeysOf throws, it does so each time.
        catch (Exception error)
#pragma warning restore CA1031
        {
            _actors.ReportStuck(
                _feed.Kind, Key, $"Event {logged.Number} of '{_feed.Stream}', about '{logged.Key}', cannot be read. '{_feed.Kind}' is given no more until a node starts that can. {error.Message}");
            await changed.WaitAsync(stopping).ConfigureAwait(false);
            throw;
        }
    }

    /// <returns>Whether it was handled, and not failed so often that its key is to be held.</returns>
    private async Task<bool> TryGiveAsync(string key, CommandId command, GivenEvent given, CancellationToken stopping)
    {
        var failures = 0;
        await _work.TryUntilDoneAsync(
            async () =>
            {
                var outcome = await _feed.Give(key, given, command, stopping).ConfigureAwait(false);

                // One that is not accepted has no node just now, which is no fault of the event.
                return outcome is DeliveryOutcome.Failed or DeliveryOutcome.TimedOut && ++failures == FailuresToHold ? null : ReasonOf(outcome);
            },
            stopping).ConfigureAwait(false);
        return failures < FailuresToHold;
    }

    /// <summary>Gives a key that is held the event it is held at, and then those that others were given since.</summary>
    /// <returns><see langword="null"/> once it has them all and goes on with the others, or a word for why not.</returns>
    private async Task<string?> CatchUpAsync(string key, FeedProgress progress, CancellationToken stopping)
    {
        if (!progress.Position.Held.TryGetValue(key, out var held))
        {
            return null;
        }

        var next = held;
        string? reason;
        do
        {
            (next, reason) = await GiveUpToAsync(key, next, progress.Position, stopping).ConfigureAwait(false);
        }
        while (reason is null && progress.Position.Read >= next + PageSize);

        if (reason is not null && next == held)
        {
            return reason;
        }

        // The few that came meanwhile are given while no others are, or it might never have them all.
        await progress.ChangeAsync(
            async position =>
            {
                if (reason is null)
                {
                    (next, reason) = await GiveUpToAsync(key, next, position, stopping).ConfigureAwait(false);
                }

                return position with { Held = reason is null ? position.Held.Remove(key) : position.Held.SetItem(key, next) };
            },
            stopping).ConfigureAwait(false);
        return reason;
    }

    /// <summary>Gives a key what there is for it, up to where the others are, until it fails.</summary>
    /// <returns>The first event that it was not given or did not handle, and why not.</returns>
    private async Task<(ulong Next, string? Reason)> GiveUpToAsync(string key, ulong next, FeedPosition position, CancellationToken stopping)
    {
        if (next > position.Read)
        {
            return (next, null);
        }

        await foreach (var logged in _log.ReadAsync(_feed.Stream, next - 1, stopping).ConfigureAwait(false))
        {
            if (logged.Number > position.Read)
            {
                break;
            }

            var given = new GivenEvent(logged.Json, logged.Key, logged.PublishedAt);
            if (_feed.KeysOf(given).Contains(key)
                && ReasonOf(await _feed.Give(key, given, position.CommandOf(logged.Number), stopping).ConfigureAwait(false)) is { } reason)
            {
                return (logged.Number, reason);
            }

            if (logged.Number == position.Read)
            {
                break;
            }
        }

        return (position.Read + 1, null);
    }

    private static string? ReasonOf(DeliveryOutcome outcome) => outcome switch
    {
        DeliveryOutcome.Handled => null,
        DeliveryOutcome.Failed => nameof(WireAnswer.Failed),
        DeliveryOutcome.TimedOut => nameof(WireAnswer.TimedOut),
        DeliveryOutcome.NotAccepted => nameof(DeliveryOutcome.NotAccepted),
    };
}

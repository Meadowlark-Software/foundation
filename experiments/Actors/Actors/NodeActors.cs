namespace Meadowlark.Foundation.Actors;

/// <summary>Reaches actors for the messages and reminders that are saved, on whichever node they are.</summary>
internal sealed class NodeActors : INodeActors
{
    private readonly NodeLink _link;
    private readonly NodePlacement _placement;
    private readonly NodeName _name;
    private readonly NodeKinds _kinds;
    private readonly INodeStore? _store;
    private readonly IEventLog? _events;

    public NodeActors(NodeLink link, NodePlacement placement, NodeName name, NodeKinds kinds, INodeStore? store, IEventLog? events)
    {
        _link = link;
        _placement = placement;
        _name = name;
        _kinds = kinds;
        _store = store;
        _events = events;
    }

    public bool IsHere(ActorPath actor) => _placement.IsHere(actor);

    public async Task<(string? Reason, SentAnswer Answer)> DeliverAsync(UnsentMessage message, CommandId command, int failures, CancellationToken cancellationToken)
    {
        // Noted before the name is checked, so that whatever holds this up after counts as its age.
        var sentAt = _link.Time.GetUtcNow();
        if (!await _name.IsHeldAsync().ConfigureAwait(false))
        {
            return (nameof(ActorNodeOptions.Replaced), SentAnswer.None);
        }

        if (message.Stream is { } stream)
        {
            // Not null, as an actor of a node with none cannot publish. One saved before events had a time gets that of now.
            await _events!.AppendAsync(stream: stream, key: message.Key, json: message.Json, publishedAt: message.PublishedAt ?? sentAt, id: command, cancellationToken: cancellationToken).ConfigureAwait(false);
            return (null, SentAnswer.None);
        }

        var sending = new Sending(WireConfirm.Handled, _link.Options.ReplyTimeout) { Command = command, SentAt = sentAt, Trace = message.Trace, Failures = failures, WantsReply = message.WantsReply, RepliesTo = message.RepliesTo };
        var isToAsk = message.Kind == UnsentMessage.ToAsk;
        var frame = isToAsk
            ? WireFrame.WriteReply(message.Key, message.Json)
            : WireFrame.WriteMessage((message.Kind, message.Key), sending, json => json.WriteRawValue(message.Json));

        // The owner answers within the wait it was given, so twice that means it is gone.
        using var limit = new CancellationTokenSource(sending.Wait * 2, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var owner = isToAsk ? message.Key.Split('/')[0] : _placement.OwnerOf(message.Kind, message.Key);
        var answer = owner is null ? null : await _link.RequestAsync(owner, frame, wait.Token).ConfigureAwait(false);
        if (isToAsk)
        {
            // An ask ends with its node, so when that is gone nobody waits.
            return (null, SentAnswer.None);
        }

        if (owner is null)
        {
            return (INodeActors.NotServed, SentAnswer.None);
        }

        if (answer is null)
        {
            return (nameof(TellOutcome.Unreachable), SentAnswer.None);
        }

        var outcome = WireFrame.ReadAnswer(answer).Answer;
        if (outcome == WireAnswer.Moved)
        {
            await _placement.RefreshAsync().ConfigureAwait(false);
        }

        return outcome == WireAnswer.Handled ? (null, WireFrame.ReadHandled(answer)) : (outcome.ToString(), SentAnswer.None);
    }

    public async Task<string?> ForgetAsync(ActorPath sender, CommandId command, SentAnswer answer) =>
        IsHere(sender) && await _kinds.Of(sender).ForgetSentAsync(sender.Name, command, answer).ConfigureAwait(false) ? null : "NotSaved";

    public async Task<string?> RemindAsync(ActorPath actor, Reminder reminder) =>
        await _name.IsHeldAsync().ConfigureAwait(false) && IsHere(actor) && await _kinds.Of(actor).RemindAsync(actor.Name, reminder).ConfigureAwait(false) ? null : nameof(WireAnswer.Failed);

    public async Task<bool> SettleSetAsideAsync((string Kind, string Key) actor, CommandId command, bool isRetry, CancellationToken cancellationToken) =>
        _placement.OwnerOf(actor.Kind, actor.Key) is { } owner
        && await _link.RequestAsync(owner, WireFrame.WriteSetAside(actor, command, isRetry), cancellationToken).ConfigureAwait(false) is { } answer
        && WireFrame.ReadAnswer(answer).Answer == WireAnswer.Handled;

    public async Task<string?> HandOverAsync(ActorPath actor, CancellationToken cancellationToken)
    {
        // Not null, as only an actor of a kind moves. While no node serves the kind, the next that does looks for all that is unsent.
        var kind = actor.Parent!.Name;
        if (_placement.OwnerOf(kind, actor.Name) is not { } owner)
        {
            return null;
        }

        using var limit = new CancellationTokenSource(_link.Options.ReplyTimeout, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        if (await _link.RequestAsync(owner, WireFrame.WriteReadAgain((kind, actor.Name)), wait.Token).ConfigureAwait(false) is not { } answer)
        {
            return nameof(TellOutcome.Unreachable);
        }

        var outcome = WireFrame.ReadAnswer(answer).Answer;
        if (outcome == WireAnswer.Moved)
        {
            await _placement.RefreshAsync().ConfigureAwait(false);
        }

        return outcome == WireAnswer.Accepted ? null : outcome.ToString();
    }

    public void ReportStuck(string kind, string key, string problem) =>
        _link.Failures.Tell(ActorPath.TopLevel(kind).Child(key), new MessageStuckException(problem));

    public void Finish(string kind, string key, CommandId command)
    {
        if (kind != UnsentMessage.ToAsk && !kind.Contains('/', StringComparison.Ordinal) && _placement.OwnerOf(kind, key) is { } owner)
        {
            _link.Send(owner, WireFrame.WriteFinished((kind, key), command, _link.Options.ReplyTimeout));
        }
    }

    public async Task<string?> StartIfUnsentAsync(ActorPath actor)
    {
        if (_store is not null && IsHere(actor)
            && await _store.LoadAsync(actor).ConfigureAwait(false) is { Json: { } saved }
            && SavedWork.IsIn(saved))
        {
            _kinds.Of(actor).Start(actor.Name);
        }

        return null;
    }

    public async Task<string?> StartAllUnsentAsync(CancellationToken cancellationToken)
    {
        foreach (var kind in _kinds.Names)
        {
            // Not null, as a node with no store does not ask for this.
            await foreach (var key in _store!.ListMarkedAsync(kind, cancellationToken).ConfigureAwait(false))
            {
                var actor = ActorPath.TopLevel(kind).Child(key);
                if (!IsHere(actor))
                {
                    continue;
                }

                try
                {
                    _kinds.Of(actor).StartMarked(key);
                }
                catch (FormatException)
                {
                    // Its kind had keys of another type when it was saved, which was told. Trying again would only hold up the others.
                }
            }
        }

        return null;
    }
}

namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor on another node, or on any if actors move, whose node is then looked up at each send.</summary>
internal sealed class RemoteActorRef<TMessage> : IKeyedRef<TMessage>
{
    private static readonly TimeSpan MovingDelay = TimeSpan.FromMilliseconds(50);

    private readonly string _key;
    private readonly NodePlacement _placement;
    private readonly NodeLink _link;
    private readonly NodeReplies _replies;

    public RemoteActorRef(ActorKind<TMessage> kind, ActorPath path, NodePlacement placement, NodeLink link, NodeReplies replies)
    {
        Kind = kind;
        _key = path.Name;
        _placement = placement;
        _link = link;
        _replies = replies;
        Path = path;
    }

    public ActorPath Path { get; }

    public ActorKind<TMessage> Kind { get; }

    private TimeSpan ReplyTimeout => _link.Options.ReplyTimeout;

    private string? Owner => _link.IsStarted
        ? _placement.OwnerOf(Kind.Name, _key)
        : throw new InvalidOperationException($"'{_link.Options.Name}' has not started, so it cannot reach '{Path}' yet; await {nameof(ActorNode.StartAsync)} first.");

    // What stands for the name of a node, when none serves the kind.
    private string NoOwner => $"any node that serves {Kind.Name}";

    public TellOutcome Tell(TMessage message) => Tell(message, null);

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) =>
        TellAsync(message, null, null, cancellationToken);

    private async ValueTask<TellOutcome> TellAsync(TMessage message, object? replyTo, KnownReply? known, CancellationToken cancellationToken)
    {
        var frame = Frame(message, new Sending(WireConfirm.Taken, ReplyTimeout) { ReplyTo = Address(message, replyTo), Known = known });
        while (true)
        {
            // The owner answers within the wait it was given, full mailbox or not, so twice that means it is gone.
            using var limit = new CancellationTokenSource(ReplyTimeout * 2, _link.Time);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
            string? owner = null;
            byte[]? answer;
            try
            {
                (owner, answer) = await RequestAsync(frame, wait.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                answer = null;
            }

            var told = answer is null ? new TellOutcome.Unreachable(owner ?? Owner ?? NoOwner) : Told(answer);
            if (told is not TellOutcome.MailboxFull)
            {
                return told;
            }
        }
    }

    public ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        DeliverAsync(limit => Frame(message, new Sending(WireConfirm.Handled, limit) { Command = command }), timeout ?? ReplyTimeout, cancellationToken);

    public ValueTask<DeliveryOutcome> GiveAsync(GivenEvent given, CommandId command, CancellationToken cancellationToken) => DeliverAsync(
        limit => WireFrame.WriteMessage(
            (Kind.Name, _key), new Sending(WireConfirm.Handled, limit) { Command = command, Event = given }, json => json.WriteRawValue(given.Json.Span)),
        ReplyTimeout,
        cancellationToken);

    private async ValueTask<DeliveryOutcome> DeliverAsync(Func<TimeSpan, byte[]> frameWithin, TimeSpan limit, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(limit, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        try
        {
            var (owner, answer) = await RequestAsync(frameWithin(limit), wait.Token).ConfigureAwait(false);
            if (answer is null)
            {
                return new DeliveryOutcome.NotAccepted(new TellOutcome.Unreachable(owner ?? NoOwner));
            }

            return WireFrame.ReadAnswer(answer).Answer switch
            {
                WireAnswer.Handled => new DeliveryOutcome.Handled(),
                WireAnswer.Failed => new DeliveryOutcome.Failed(),
                WireAnswer.TimedOut => new DeliveryOutcome.TimedOut(),
                _ => new DeliveryOutcome.NotAccepted(Told(answer)),
            };
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new DeliveryOutcome.TimedOut();
        }
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskAsync<TReply>(request, null, timeout ?? ReplyTimeout, cancellationToken);

    public ValueTask<AskOutcome<TReply>> AskAsync<TReply>(TMessage question, KnownReply? known, TimeSpan timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync<TMessage, TReply>(question, (reply, wait) => TellAsync(question, reply, known, wait), timeout, _link.Time, cancellationToken);

    public IAsyncEnumerable<TReply> Follow<TReply>(TMessage question, CancellationToken cancellationToken) => new NodeFollows(_link).Follow<TMessage, TReply>(this, question, cancellationToken);

    public TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo) => Request.Forward(request, replyTo, Tell);

    private TellOutcome Tell(TMessage message, object? replyTo)
    {
        if (Owner is not { } owner)
        {
            return new TellOutcome.Unreachable(NoOwner);
        }

        _link.Send(owner, Frame(message, new Sending(WireConfirm.None, TimeSpan.Zero) { ReplyTo = Address(message, replyTo) }));
        return TellOutcomes.Accepted;
    }

    /// <summary>Asks the actor's node, following the actor if it moves. Each that says so has done nothing.</summary>
    private async Task<(string? Owner, byte[]? Answer)> RequestAsync(byte[] frame, CancellationToken cancellationToken)
    {
        while (true)
        {
            var owner = Owner;
            var answer = owner is null ? null : await _link.RequestAsync(owner, frame, cancellationToken).ConfigureAwait(false);
            if (answer is null || WireFrame.ReadAnswer(answer).Answer != WireAnswer.Moved)
            {
                return (owner, answer);
            }

            await _placement.RefreshAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            if (Owner == owner)
            {
                // The other knows better, so it is known here soon.
                await Task.Delay(MovingDelay, _link.Time, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private string? Address(TMessage message, object? replyTo) =>
        replyTo is null ? null : Kind.Replies.Of(message).Export(replyTo, _replies);

    private static TellOutcome Told(byte[] bytes)
    {
        var (answer, reason) = WireFrame.ReadAnswer(bytes);
        return answer switch
        {
            WireAnswer.Accepted => TellOutcomes.Accepted,
            WireAnswer.MailboxFull => TellOutcomes.MailboxFull,
            WireAnswer.Stopped => TellOutcomes.Stopped,
            WireAnswer.Refused => new TellOutcome.Refused(reason),
            _ => throw new InvalidOperationException($"Expected whether the message was accepted, but the answer was {answer}."),
        };
    }

    private byte[] Frame(TMessage message, Sending sending) => WireFrame.WriteMessage(
        (Kind.Name, _key), sending, json => Kind.Wire.Write(new WireWriter(json), message));
}

namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor of a kind this node owns, looked up on each send, as a stopped one starts afresh.</summary>
/// <remarks>
/// One that stops between the look and the send refuses it. The send is made again as often as that was for being idle, which
/// a busy machine can make happen several times running, and once if it was for anything else.
/// </remarks>
internal sealed class KeyedActorRef<TMessage> : IKeyedRef<TMessage>
{
    private readonly ServedKind<TMessage> _served;
    private readonly string _key;

    public KeyedActorRef(ServedKind<TMessage> served, string key, ActorPath path)
    {
        _served = served;
        _key = key;
        Path = path;
    }

    public ActorPath Path { get; }

    public ActorKind<TMessage> Kind => _served.Kind;

    public TellOutcome Tell(TMessage message) => Tell(message, null);

    public TellOutcome Tell(TMessage message, object? replyTo)
    {
        var isAgain = false;
        while (_served.Find(_key) is { } actor)
        {
            var told = actor.Tell(message, replyTo);
            if (told is not TellOutcome.Stopped || !IsToTryAgain(actor, ref isAgain))
            {
                return told;
            }
        }

        return TellOutcomes.Stopped;
    }

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) =>
        TellAsync(message, null, cancellationToken);

    public async ValueTask<TellOutcome> TellAsync(TMessage message, object? replyTo, CancellationToken cancellationToken)
    {
        var isAgain = false;
        while (_served.Find(_key) is { } actor)
        {
            var told = await actor.TellAsync(message, replyTo, cancellationToken).ConfigureAwait(false);
            if (told is not TellOutcome.Stopped || !IsToTryAgain(actor, ref isAgain))
            {
                return told;
            }
        }

        return TellOutcomes.Stopped;
    }

    public ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        DeliverAsync(message, timeout, new Delivery(command), cancellationToken);

    public ValueTask<DeliveryOutcome> GiveAsync(GivenEvent given, CommandId command, CancellationToken cancellationToken) =>
        DeliverAsync(default, null, new Delivery(command) { Event = given }, cancellationToken);

    /// <param name="message">The message, or none if the delivery is of an event.</param>
    /// <param name="timeout">How long to wait, or <see langword="null"/> for the actor's default.</param>
    /// <param name="delivery">What is known of it.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage? message, TimeSpan? timeout, Delivery delivery, CancellationToken cancellationToken)
    {
        var isAgain = false;
        while (_served.Find(_key) is { } actor)
        {
            var delivered = await actor.DeliverAsync(message, timeout, delivery, cancellationToken).ConfigureAwait(false);
            if (delivered is not DeliveryOutcome.NotAccepted { Reason: TellOutcome.Stopped } || !IsToTryAgain(actor, ref isAgain))
            {
                return delivered;
            }
        }

        return new DeliveryOutcome.NotAccepted(TellOutcomes.Stopped);
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync<TMessage, TReply>(request, (reply, wait) => TellAsync(request, reply, wait), timeout ?? _served.ReplyTimeout, _served.Time, cancellationToken);

    public ValueTask<AskOutcome<TReply>> AskAsync<TReply>(TMessage question, KnownReply? known, TimeSpan timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync<TMessage, TReply>(
            question,
            (reply, wait) => TellAsync(question, known is null ? reply : Kind.Replies.Of(question).Follow(reply, known, _served.Time), wait),
            timeout,
            _served.Time,
            cancellationToken);

    public IAsyncEnumerable<TReply> Follow<TReply>(TMessage question, CancellationToken cancellationToken) => _served.Follows.Follow<TMessage, TReply>(this, question, cancellationToken);

    public TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo) => Request.Forward(request, replyTo, Tell);

    private static bool IsToTryAgain(MailboxActorCell<TMessage> stopped, ref bool isAgain)
    {
        var mayTry = stopped.IsRetired || !isAgain;
        isAgain |= !stopped.IsRetired;
        return mayTry;
    }
}

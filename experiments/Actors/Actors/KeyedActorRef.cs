namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor of a kind this node owns, looked up on each send, as a stopped one starts afresh.</summary>
/// <remarks>One that stops between the look and the send refuses it, so each send that finds it stopped is made once more.</remarks>
internal sealed class KeyedActorRef<TMessage> : IActorRef<TMessage>, IKeyedRef<TMessage>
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

    public TellOutcome Tell(TMessage message, object? replyTo) =>
        TellOnce(message, replyTo) is var told and not TellOutcome.Stopped ? told : TellOnce(message, replyTo);

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) =>
        TellAsync(message, null, cancellationToken);

    public async ValueTask<TellOutcome> TellAsync(TMessage message, object? replyTo, CancellationToken cancellationToken)
    {
        var told = await SendAsync().ConfigureAwait(false);
        return told is TellOutcome.Stopped ? await SendAsync().ConfigureAwait(false) : told;

        ValueTask<TellOutcome> SendAsync() =>
            _served.Find(_key)?.TellAsync(message, replyTo, cancellationToken) ?? ValueTask.FromResult<TellOutcome>(TellOutcomes.Stopped);
    }

    public ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        DeliverAsync(message, timeout, new Delivery(command), cancellationToken);

    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage message, TimeSpan? timeout, Delivery delivery, CancellationToken cancellationToken)
    {
        var delivered = await SendAsync().ConfigureAwait(false);
        return delivered is DeliveryOutcome.NotAccepted { Reason: TellOutcome.Stopped } ? await SendAsync().ConfigureAwait(false) : delivered;

        ValueTask<DeliveryOutcome> SendAsync() =>
            _served.Find(_key)?.DeliverAsync(message, timeout, delivery, cancellationToken)
            ?? ValueTask.FromResult<DeliveryOutcome>(new DeliveryOutcome.NotAccepted(TellOutcomes.Stopped));
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync<TMessage, TReply>(request, (reply, wait) => TellAsync(request, reply, wait), timeout ?? _served.ReplyTimeout, _served.Time, cancellationToken);

    public TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo) => Request.Forward(request, replyTo, Tell);

    private TellOutcome TellOnce(TMessage message, object? replyTo) => _served.Find(_key)?.Tell(message, replyTo) ?? TellOutcomes.Stopped;
}

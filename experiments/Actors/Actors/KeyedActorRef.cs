namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor of a kind this node owns, looked up on each send, as a stopped one starts afresh.</summary>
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

    public TellOutcome Tell(TMessage message) => _served.Find(_key)?.Tell(message) ?? TellOutcomes.Stopped;

    public async ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) => _served.Find(_key) is { } actor
        ? await actor.TellAsync(message, cancellationToken).ConfigureAwait(false)
        : TellOutcomes.Stopped;

    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        _served.Find(_key) is { } actor
            ? await actor.DeliverAsync(message, timeout, command, cancellationToken).ConfigureAwait(false)
            : new DeliveryOutcome.NotAccepted(TellOutcomes.Stopped);

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(
        Func<IReplyTo<TReply>, TMessage> request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync(this, request, timeout ?? _served.ReplyTimeout, _served.Time, cancellationToken);
}

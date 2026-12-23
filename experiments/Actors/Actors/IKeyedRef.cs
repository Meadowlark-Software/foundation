namespace Meadowlark.Foundation.Actors;

/// <summary>An address made of a kind and key, which can be saved and found again in any process.</summary>
internal interface IKeyedRef<TMessage> : IActorRef<TMessage>
{
    ActorKind<TMessage> Kind { get; }

    /// <summary>Delivers a message, with what is known of the event if it is one from a stream.</summary>
    ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, GivenEvent? given, CancellationToken cancellationToken);
}

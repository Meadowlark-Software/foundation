namespace Meadowlark.Foundation.Actors;

/// <summary>An address made of a kind and key, which can be saved and found again in any process.</summary>
internal interface IKeyedRef<TMessage> : IKeyedActorRef<TMessage>
{
    ActorKind<TMessage> Kind { get; }

    /// <summary>Asks, and unless <paramref name="known"/> is null, waits for a reply other than that.</summary>
    ValueTask<AskOutcome<TReply>> AskAsync<TReply>(TMessage question, KnownReply? known, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>Gives the actor an event of a stream, and waits until it has handled it.</summary>
    ValueTask<DeliveryOutcome> GiveAsync(GivenEvent given, CommandId command, CancellationToken cancellationToken);
}

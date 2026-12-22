namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor, in this process or another, through which it is sent messages.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
/// <remarks>
/// The outcomes are those of the harder case, another process, so code written against an address is right wherever the
/// actor lives.
/// </remarks>
public interface IActorRef<TMessage>
{
    /// <summary>Gets where the actor sits in its hierarchy.</summary>
    ActorPath Path { get; }

    /// <summary>Sends a message without waiting, at most once.</summary>
    /// <param name="message">The message.</param>
    /// <returns>Whether it was accepted, which for an actor in another process says only that it was sent.</returns>
    TellOutcome Tell(TMessage message);

    /// <summary>Sends a message, waiting while the mailbox is full and until the mailbox has taken it.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>Whether the actor's mailbox took it, wherever the actor lives.</returns>
    ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken);

    /// <summary>Sends a message and waits until the actor has handled it, so a sender can acknowledge its own source.</summary>
    /// <param name="message">The message.</param>
    /// <param name="timeout">How long to wait, or <see langword="null"/> for the actor's default.</param>
    /// <param name="command">Which durable command it is, if one; an actor that keeps its state handles it once.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>Whether the actor handled it, now or before.</returns>
    ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken);

    /// <summary>Sends a request that carries a reply channel, waiting for room and then for the reply.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">Builds the request around the channel the actor replies to.</param>
    /// <param name="timeout">How long to wait, for room and the reply together, or <see langword="null"/> for the actor's default.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The reply, or why there is none.</returns>
    ValueTask<AskOutcome<TReply>> Ask<TReply>(
        Func<IReplyTo<TReply>, TMessage> request, TimeSpan? timeout, CancellationToken cancellationToken);
}

namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor, whatever its protocol.</summary>
public interface IActorRef
{
    /// <summary>Gets where the actor sits in its hierarchy.</summary>
    ActorPath Path { get; }
}

/// <summary>The address of an actor, in this process or another, through which it is sent messages.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
/// <remarks>
/// The outcomes are those of the harder case, another process, so code written against an address is right wherever the
/// actor lives.
/// </remarks>
public interface IActorRef<TMessage> : IActorRef
{
    /// <summary>Sends a message without waiting, at most once: it may be lost, and nobody is told. The generated methods wait until it is handled.</summary>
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

    /// <summary>Sends a request, waiting for room and then for the reply.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">The request, which must be an <see cref="IRequest{TReply}"/> of that reply. The generated methods ensure it is.</param>
    /// <param name="timeout">How long to wait, for room and the reply together, or <see langword="null"/> for the actor's default.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The reply, or why there is none.</returns>
    ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken);

    /// <summary>Sends a request for this actor to answer in place of the one that was asked, as <see cref="Tell"/> does.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">The request, which must be an <see cref="IRequest{TReply}"/> of that reply. The generated methods ensure it is.</param>
    /// <param name="replyTo">Where the first asker waits.</param>
    /// <returns>Whether it was accepted. If not, and the handler does not reply itself, the asker is told <see cref="AskOutcome{TReply}.NotAccepted"/>.</returns>
    TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo);
}

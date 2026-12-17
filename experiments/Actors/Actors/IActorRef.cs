namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor, through which it is sent messages.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IActorRef<TMessage>
{
    /// <summary>Gets where the actor sits in its hierarchy.</summary>
    ActorPath Path { get; }

    /// <summary>Puts a message in the actor's mailbox without waiting.</summary>
    /// <param name="message">The message.</param>
    /// <returns>Whether the mailbox took it; <see cref="TellOutcome.Delivered"/> does not mean it was handled.</returns>
    TellOutcome Tell(TMessage message);

    /// <summary>Puts a message in the actor's mailbox, waiting while the mailbox is full.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Stops the wait for room.</param>
    /// <returns><see cref="TellOutcome.Delivered"/>, or <see cref="TellOutcome.Stopped"/>.</returns>
    ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken);

    /// <summary>Sends a request that carries a reply channel, waiting for room and then for the reply.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">Builds the request around the channel the actor replies to.</param>
    /// <param name="timeout">How long to wait, for room and the reply together.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The reply, or why there is none.</returns>
    ValueTask<AskOutcome<TReply>> Ask<TReply>(
        Func<IReplyTo<TReply>, TMessage> request, TimeSpan timeout, CancellationToken cancellationToken);
}

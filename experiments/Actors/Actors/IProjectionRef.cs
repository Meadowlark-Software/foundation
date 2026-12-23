namespace Meadowlark.Foundation.Actors;

/// <summary>The address of a projection, whose answers lag a little behind the events it is given.</summary>
/// <typeparam name="TMessage">The questions it answers.</typeparam>
public interface IProjectionRef<TMessage> : IKeyedActorRef<TMessage>
{
    /// <summary>Asks a question once the projection has the events of another actor.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="question">The question, which must be an <see cref="IQuestion{TReply}"/> of that reply. The generated methods ensure it is.</param>
    /// <param name="timeout">How long to wait, for the events and the reply together, or <see langword="null"/> for the node's <see cref="ActorNodeOptions.ReplyTimeout"/>.</param>
    /// <param name="after">The actor whose events the answer must have, once it has replied to what it was asked to do, or <see langword="null"/> to ask at once.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The reply, or why there is none. An answer that would lack those events is none.</returns>
    ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage question, TimeSpan? timeout, IActorRef? after, CancellationToken cancellationToken);
}

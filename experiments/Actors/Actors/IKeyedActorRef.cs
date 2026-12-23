namespace Meadowlark.Foundation.Actors;

/// <summary>The address of an actor that a node finds by its key, whose answers can also be followed.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IKeyedActorRef<TMessage> : IActorRef<TMessage>
{
    /// <summary>Asks a question, and gives the answer now and each time it is another one, until cancelled.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="question">The question, which must be an <see cref="IQuestion{TReply}"/> of that reply. The generated methods ensure it is.</param>
    /// <param name="cancellationToken">Ends it, which throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The answers. Each is what the actor has saved, and one that was replaced before it could be given is left out.</returns>
    /// <remarks>
    /// It goes on when the actor stops, fails or moves, and when its node is lost, after which an answer may be some seconds late. So
    /// is one that changes though the actor does not, as it goes by the time or by another actor.
    /// </remarks>
    IAsyncEnumerable<TReply> Follow<TReply>(TMessage question, CancellationToken cancellationToken);
}

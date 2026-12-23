namespace Meadowlark.Foundation.Actors;

/// <summary>Reaches actors, wherever they are: through a node, or in a test through the test kit.</summary>
/// <remarks>What only asks and tells actors, such as an endpoint, needs no more than this, and can then be tested without a node.</remarks>
public interface IActors
{
    /// <summary>Gets the address of an actor. It need not be running, and nothing is sent yet.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="key">The actor's key, not empty and without <c>/</c>.</param>
    /// <returns>The address.</returns>
    IKeyedActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key);

    /// <summary>Gets the address of a projection. It need not be running, and nothing is sent yet.</summary>
    /// <typeparam name="TMessage">The questions it answers.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="key">The projection's key, not empty and without <c>/</c>.</param>
    /// <returns>The address.</returns>
    IProjectionRef<TMessage> Get<TMessage, TKey>(ProjectionKind<TMessage, TKey> kind, TKey key);
}

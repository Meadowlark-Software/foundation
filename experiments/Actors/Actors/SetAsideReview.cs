using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors;

/// <summary>The messages that a kind's actors have set aside, wherever they live, for a person or a tool to look after.</summary>
/// <typeparam name="TMessage">The kind's protocol.</typeparam>
/// <typeparam name="TKey">The type of its keys.</typeparam>
public sealed class SetAsideReview<TMessage, TKey>
{
    private readonly ActorKind<TMessage, TKey> _kind;
    private readonly IActorStore _store;
    private readonly INodeActors _actors;

    internal SetAsideReview(ActorKind<TMessage, TKey> kind, IActorStore store, INodeActors actors)
    {
        _kind = kind;
        _store = store;
        _actors = actors;
    }

    /// <summary>Lists them.</summary>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <returns>Each message, those of one actor in the order they were set aside.</returns>
    public async IAsyncEnumerable<SetAside<TMessage, TKey>> ListAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var name in _store.ListMarkedAsync(_kind.Name, cancellationToken).ConfigureAwait(false))
        {
            // One whose key has another type since cannot be found by it either.
            if (_kind.DecodeKey(name) is not DecodeOutcome<TKey>.Decoded { Message: var key }
                || await _store.LoadAsync(ActorPath.TopLevel(_kind.Name).Child(name)).ConfigureAwait(false) is not { Json: { } json })
            {
                continue;
            }

            foreach (var message in SetAsideMessages.In(json))
            {
                yield return new SetAside<TMessage, TKey>(key, message.Command, _kind.Decode(message.Json));
            }
        }
    }

    /// <summary>Has the actor try one again now, rather than when it next starts.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>Whether it is handled. If not, it is still set aside, or was not any more, or the actor's node did not answer.</returns>
    public Task<bool> RetryAsync(SetAside<TMessage, TKey> message, CancellationToken cancellationToken) =>
        _actors.SettleSetAsideAsync((_kind.Name, _kind.EncodeKey(message.Key)), message.Command, isRetry: true, cancellationToken);

    /// <summary>Drops one for good, so that it is never handled.</summary>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>Whether it was dropped, which it was not if it was not set aside any more, or the actor's node did not answer.</returns>
    public Task<bool> DropAsync(SetAside<TMessage, TKey> message, CancellationToken cancellationToken) =>
        _actors.SettleSetAsideAsync((_kind.Name, _kind.EncodeKey(message.Key)), message.Command, isRetry: false, cancellationToken);
}

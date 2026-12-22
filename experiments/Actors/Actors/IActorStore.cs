namespace Meadowlark.Foundation.Actors;

/// <summary>Where actors' states are kept.</summary>
/// <remarks>It sets its own time limits, and throws when it cannot tell whether it did what was asked.</remarks>
public interface IActorStore
{
    /// <summary>Loads an actor's state.</summary>
    /// <param name="actor">The actor.</param>
    /// <returns>The state, or <see langword="null"/> if none was ever saved.</returns>
    ValueTask<StoredState?> LoadAsync(ActorPath actor);

    /// <summary>Lists the actors of a kind that have a state.</summary>
    /// <param name="kind">The kind's name.</param>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <returns>Each one's key.</returns>
    IAsyncEnumerable<string> ListKeysAsync(string kind, CancellationToken cancellationToken);

    /// <summary>Saves an actor's state, unless another save came first.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="json">The state.</param>
    /// <param name="revision">The revision the state was changed from, or 0 if none was ever saved.</param>
    /// <returns>The new revision, or <see langword="null"/> when the stored one is no longer <paramref name="revision"/>.</returns>
    ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision);
}

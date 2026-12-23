namespace Meadowlark.Foundation.Actors;

/// <summary>Where actors' states are kept.</summary>
/// <remarks>It sets its own time limits, and throws when it cannot tell whether it did what was asked.</remarks>
public interface IActorStore
{
    /// <summary>Loads an actor's state.</summary>
    /// <param name="actor">The actor.</param>
    /// <returns>The state, or <see langword="null"/> if none was ever saved, or it was deleted long ago.</returns>
    ValueTask<StoredState?> LoadAsync(ActorPath actor);

    /// <summary>Saves an actor's state, unless another save came first.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="json">The state.</param>
    /// <param name="revision">The revision the state was changed from, or 0 if <see cref="LoadAsync"/> gave none.</param>
    /// <returns>The new revision, or <see langword="null"/> when the stored one is no longer <paramref name="revision"/>.</returns>
    ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision);

    /// <summary>Deletes an actor's state, unless another save came first.</summary>
    /// <remarks>
    /// The deletion has a revision too, kept for an hour or so, so that a copy of the actor that was frozen since before the
    /// first save cannot bring back what it was.
    /// </remarks>
    /// <param name="actor">The actor.</param>
    /// <param name="revision">The revision the state was loaded or saved as.</param>
    /// <returns>The deletion's revision, or <see langword="null"/> when the stored one is no longer <paramref name="revision"/>.</returns>
    ValueTask<ulong?> DeleteAsync(ActorPath actor, ulong revision);

    /// <summary>Marks an actor as having work to finish, so that a node that starts need not read every state to find it.</summary>
    /// <param name="actor">The actor, which may be marked already.</param>
    /// <returns>This mark, which replaces any other.</returns>
    ValueTask<ulong> MarkAsync(ActorPath actor);

    /// <summary>Removes a mark, unless another replaced it.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="mark">What <see cref="MarkAsync"/> returned.</param>
    /// <returns>A task that completes when it is removed or found replaced.</returns>
    ValueTask UnmarkAsync(ActorPath actor, ulong mark);

    /// <summary>Tells whether a mark is there, and no other replaced it. Nodes mark themselves too, to find out if they were replaced.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="mark">What <see cref="MarkAsync"/> returned.</param>
    /// <returns>Whether it is.</returns>
    ValueTask<bool> IsMarkedAsync(ActorPath actor, ulong mark);

    /// <summary>Lists the actors of a kind that are marked.</summary>
    /// <param name="kind">The kind's name.</param>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <returns>Each one's key.</returns>
    IAsyncEnumerable<string> ListMarkedAsync(string kind, CancellationToken cancellationToken);
}

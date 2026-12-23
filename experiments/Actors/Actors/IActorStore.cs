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
}

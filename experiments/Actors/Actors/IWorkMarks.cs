namespace Meadowlark.Foundation.Actors;

/// <summary>Which actors have work to finish, so that a node that starts need not read every state to find them.</summary>
/// <remarks>It sets its own time limits, and throws when it cannot tell whether it did what was asked.</remarks>
public interface IWorkMarks
{
    /// <summary>Marks an actor.</summary>
    /// <param name="actor">The actor, which may be marked already.</param>
    /// <returns>This mark, which replaces any other.</returns>
    ValueTask<ulong> MarkAsync(ActorPath actor);

    /// <summary>Removes a mark, unless another replaced it.</summary>
    /// <param name="actor">The actor.</param>
    /// <param name="mark">What <see cref="MarkAsync"/> returned.</param>
    /// <returns>A task that completes when it is removed or found replaced.</returns>
    ValueTask UnmarkAsync(ActorPath actor, ulong mark);

    /// <summary>Lists the actors of a kind that are marked.</summary>
    /// <param name="kind">The kind's name.</param>
    /// <param name="cancellationToken">Stops the listing.</param>
    /// <returns>Each one's key.</returns>
    IAsyncEnumerable<string> ListMarkedAsync(string kind, CancellationToken cancellationToken);
}

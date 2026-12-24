namespace Meadowlark.Foundation.Actors;

/// <summary>One process among those that share actors, which finds an actor by kind and key wherever it lives.</summary>
/// <remarks>Disposing it stops its own actors; those of other nodes run on.</remarks>
public interface IActorNode : IActors, IActorHost, IAsyncDisposable
{
    /// <summary>Joins the other nodes, once every kind is served.</summary>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>A task that completes when other nodes can reach this one.</returns>
    Task StartAsync(CancellationToken cancellationToken);
}

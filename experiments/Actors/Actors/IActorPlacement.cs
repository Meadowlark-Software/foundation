namespace Meadowlark.Foundation.Actors;

/// <summary>Decides which node an actor lives on. Every node must decide alike, or an actor would live twice.</summary>
public interface IActorPlacement
{
    /// <summary>Names the one node that owns an actor.</summary>
    /// <param name="kind">The actor's kind.</param>
    /// <param name="key">Its key.</param>
    /// <returns>The node's name.</returns>
    string OwnerOf(string kind, string key);
}

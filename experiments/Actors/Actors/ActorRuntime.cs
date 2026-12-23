using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors;

/// <summary>What every actor of a system or node shares.</summary>
/// <param name="Time">The clock.</param>
/// <param name="Store">Where states are kept, if anywhere.</param>
/// <param name="Node">What a node does for its actors, on one.</param>
/// <param name="Failures">Told of every failure.</param>
internal sealed record ActorRuntime(TimeProvider Time, IActorStore? Store, NodeServices? Node, FailureReport Failures)
{
    // Only looked up by those who still have the actor.
    private readonly ConditionalWeakTable<object, ActorPath> _made = [];

    /// <summary>Makes an actor, which must be a new one: two that are one object would share what it holds, and run at once.</summary>
    public T Make<T>(ActorPath path, Func<T> factory)
        where T : class
    {
        var actor = factory();
        return _made.TryAdd(actor, path)
            ? actor
            : throw new InvalidOperationException($"'{path}' was given the {actor.GetType().Name} that was made before; have its factory make a new one each time it is called.");
    }
}

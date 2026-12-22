namespace Meadowlark.Foundation.Actors;

/// <summary>What every actor of a system or node shares.</summary>
/// <param name="Time">The clock.</param>
/// <param name="Store">Where states are kept, if anywhere.</param>
/// <param name="Failed">Told of an actor that stopped for a failure its supervision could not deal with.</param>
internal sealed record ActorRuntime(TimeProvider Time, IActorStore? Store, Action<ActorPath, Exception>? Failed);

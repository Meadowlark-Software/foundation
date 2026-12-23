namespace Meadowlark.Foundation.Actors;

/// <summary>Decides what happens to an actor whose message or signal threw.</summary>
/// <param name="actor">The actor that failed.</param>
/// <param name="error">What it threw.</param>
/// <returns>The directive.</returns>
public delegate SupervisorDirective SupervisionStrategy(ActorPath actor, Exception error);

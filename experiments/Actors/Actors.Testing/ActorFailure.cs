namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>Something that went wrong in an actor under test, other than what the test kit did to it.</summary>
/// <param name="Actor">The actor.</param>
/// <param name="Error">What its handler threw, or why a message to it was lost.</param>
public sealed record ActorFailure(ActorPath Actor, Exception Error);

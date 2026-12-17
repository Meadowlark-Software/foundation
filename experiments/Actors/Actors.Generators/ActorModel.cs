namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes an actor's Receive from, and the diagnostics found on the way.</summary>
/// <param name="Actor">The actor class, or <see langword="null"/> when nothing can be generated for it.</param>
/// <param name="Diagnostics">What is wrong with the class or its handlers.</param>
internal sealed record ActorModel(ActorClass? Actor, EquatableArray<DiagnosticInfo> Diagnostics);

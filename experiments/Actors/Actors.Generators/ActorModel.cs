namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for an actor class, and the diagnostics found on the way.</summary>
/// <param name="Actor">The actor class, or <see langword="null"/> when nothing can be generated for it.</param>
/// <param name="Helpers">Its protocol's helpers, when they are written with it.</param>
/// <param name="Diagnostics">What is wrong with the class or its handlers.</param>
internal sealed record ActorModel(ActorClass? Actor, ActorHelpers? Helpers, EquatableArray<DiagnosticInfo> Diagnostics)
{
    /// <summary>Gets the lines that record the shape of its own kind, if it has one.</summary>
    public EquatableArray<string>? Shapes { get; init; }
}

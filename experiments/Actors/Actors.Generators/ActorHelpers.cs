namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>The methods an address of a protocol gets, one per case.</summary>
/// <param name="Namespace">The union's namespace, empty for the global one.</param>
/// <param name="Name">The union's name.</param>
/// <param name="Protocol">Its fully qualified name.</param>
/// <param name="IsPublic">Whether it can be used outside its assembly.</param>
/// <param name="Cases">The cases that get a method.</param>
internal sealed record ActorHelpers(string Namespace, string Name, string Protocol, bool IsPublic, EquatableArray<HelperCase> Cases)
{
    /// <summary>Gets a value indicating whether nodes find its actors by key, so that a saved actor can send to them.</summary>
    public bool HasKind { get; init; }

    /// <summary>Gets a value indicating whether they are projections.</summary>
    public bool IsProjection { get; init; }
}

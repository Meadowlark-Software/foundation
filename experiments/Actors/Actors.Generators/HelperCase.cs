namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A case a method is written for.</summary>
/// <param name="Name">The case's name.</param>
/// <param name="Type">Its fully qualified name.</param>
/// <param name="Reply">The reply's fully qualified type, or <see langword="null"/> when it expects none.</param>
/// <param name="Parameters">Its constructor's parameters.</param>
internal sealed record HelperCase(string Name, string Type, string? Reply, EquatableArray<HelperParameter> Parameters)
{
    /// <summary>Gets a value indicating whether it only reads, so that its answer can be followed.</summary>
    public bool IsQuestion { get; init; }
}

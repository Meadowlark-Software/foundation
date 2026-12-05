namespace Meadowlark.Foundation.Architecture;

/// <summary>A row of the dependency table: the projects it covers and the projects they may reference.</summary>
internal sealed record DependencyRow
{
    public required NamePattern Project { get; init; }

    public required IReadOnlyList<AllowedReference> Allowed { get; init; }
}

/// <summary>A project a row allows; with <see cref="OwnSlice"/>, its placeholder stands for the row's own slice, not any slice.</summary>
internal sealed record AllowedReference
{
    public required NamePattern Name { get; init; }

    public required bool OwnSlice { get; init; }
}

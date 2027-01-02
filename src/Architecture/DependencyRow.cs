namespace Meadowlark.Foundation.Architecture;

/// <summary>Represents a row of the dependency table: the projects it covers and the projects they may reference.</summary>
internal sealed record DependencyRow
{
    public required NamePattern Project { get; init; }

    public required IReadOnlyList<AllowedReference> Allowed { get; init; }

    /// <summary>Gets a value indicating whether the row adds to the references of the pattern row that matches its project.</summary>
    public required bool Adds { get; init; }

    /// <summary>Gets a value indicating whether the row says "no package", so its projects reference no package or framework.</summary>
    public required bool PackageFree { get; init; }
}

/// <summary>Represents a project that a row allows. If <see cref="OwnSlice"/> is set, its placeholder is the row's own slice.</summary>
internal sealed record AllowedReference
{
    public required NamePattern Name { get; init; }

    public required bool OwnSlice { get; init; }
}

/// <summary>Represents the dependency table's rows, in order, and the problems in how they are written.</summary>
internal sealed record DependencyTable
{
    public required IReadOnlyList<DependencyRow> Rows { get; init; }

    public required IReadOnlyList<Violation> Problems { get; init; }
}

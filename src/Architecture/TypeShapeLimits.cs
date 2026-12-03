namespace Meadowlark.Foundation.Architecture;

/// <summary>The size limits a <see cref="TypeShapeCheck"/> enforces.</summary>
public sealed record TypeShapeLimits
{
    /// <summary>Most lines in one type declaration.</summary>
    public int MaxTypeLines { get; init; } = 800;

    /// <summary>Most methods declared in one type declaration.</summary>
    public int MaxMethods { get; init; } = 20;

    /// <summary>Most parameters of a class's constructor, which are its dependencies.</summary>
    public int MaxConstructorParameters { get; init; } = 6;

    /// <summary>Most lines in one method or constructor.</summary>
    public int MaxMethodLines { get; init; } = 150;
}

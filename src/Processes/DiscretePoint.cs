namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a point in whole pixels.</summary>
/// <param name="X">The horizontal coordinate.</param>
/// <param name="Y">The vertical coordinate.</param>
/// <remarks>The member that takes or returns a point says which coordinate space it is in.</remarks>
public readonly record struct DiscretePoint(int X, int Y)
{
    /// <summary>Returns the point as <c>(x,y)</c>, such as <c>(60,0)</c>.</summary>
    /// <returns>The point as <c>(x,y)</c>.</returns>
    public override string ToString() => $"({X},{Y})";
}

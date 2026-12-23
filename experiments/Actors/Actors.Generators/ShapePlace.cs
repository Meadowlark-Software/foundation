namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Where in the JSON two shapes are compared.</summary>
/// <param name="Path">How to get there from the kind or state.</param>
/// <param name="Upgrade">What to do to the innermost record there so that the old JSON can be read, or <see langword="null"/> if nothing would help.</param>
internal sealed record ShapePlace(string Path, string? Upgrade)
{
    public ShapePlace Member(string name) => this with { Path = Path + "." + name };
}

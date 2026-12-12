namespace Meadowlark.Foundation.Processes;

/// <summary>
/// One module loaded in the target, with the build its version resource claims.
/// </summary>
/// <param name="Image">Where it is loaded and how big it is.</param>
/// <param name="Build">Its file version, or <c>null</c> when the resource carries none.</param>
/// <remarks>
/// An address against the wrong image base still reads, as plausible garbage, so the module is carried beside every
/// read.
/// </remarks>
public sealed record LoadedModule(ModuleImage Image, string? Build)
{
    /// <inheritdoc/>
    public override string ToString() =>
        Build is { Length: > 0 } build ? $"{Image} build {build}" : Image.ToString();
}

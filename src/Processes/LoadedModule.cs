namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a module loaded in a process, with the build its version resource names.</summary>
/// <param name="Image">The module's name, base address, and size.</param>
/// <param name="Build">The module's file version, or <see langword="null"/> if its version resource has none.</param>
public sealed record LoadedModule(ModuleImage Image, string? Build)
{
    /// <inheritdoc/>
    public override string ToString() =>
        Build is { Length: > 0 } build ? $"{Image} build {build}" : Image.ToString();
}

namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a module loaded in a process, with the build its version resource names.</summary>
/// <param name="Image">The module's name, base address, and size.</param>
/// <param name="Build">The module's file version, or <see langword="null"/> if its version resource has none.</param>
public sealed record LoadedModule(ModuleImage Image, string? Build)
{
    private readonly Lazy<string?> _build = new(Build);

    private LoadedModule(ModuleImage image, Lazy<string?> build)
        : this(image, (string?)null)
    {
        _build = build;
    }

    /// <summary>Gets the module's file version, or <see langword="null"/> if its version resource has none.</summary>
    /// <remarks>
    /// A module from <see cref="WithBuildReadOnDemand"/> reads it the first time you get it, compare the module with another
    /// of the same image, or call <see cref="ToString"/>, and keeps it.
    /// </remarks>
    public string? Build
    {
        get => _build.Value;
        init => _build = new Lazy<string?>(value);
    }

    /// <summary>Creates a module whose build is read the first time it is needed.</summary>
    /// <param name="image">The module's name, base address, and size.</param>
    /// <param name="readBuild">The method that reads the build. It is called at most once, on the thread that first needs it.</param>
    /// <returns>The module.</returns>
    public static LoadedModule WithBuildReadOnDemand(ModuleImage image, Func<string?> readBuild)
    {
        return new LoadedModule(image, new Lazy<string?>(readBuild));
    }

    /// <summary>Determines whether another module has the same image and build.</summary>
    /// <param name="other">The module to compare with.</param>
    /// <returns><see langword="true"/> if the image and build are equal; otherwise, <see langword="false"/>.</returns>
    public bool Equals(LoadedModule? other) =>
        ReferenceEquals(this, other) ||
        (other is not null && Image == other.Image && string.Equals(Build, other.Build, StringComparison.Ordinal));

    /// <inheritdoc/>
    /// <remarks>It leaves the build out, so that it does not read it.</remarks>
    public override int GetHashCode() => Image.GetHashCode();

    /// <inheritdoc/>
    public override string ToString() =>
        Build is { Length: > 0 } build ? $"{Image} build {build}" : Image.ToString();
}

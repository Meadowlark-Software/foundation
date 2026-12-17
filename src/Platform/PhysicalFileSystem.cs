namespace Meadowlark.Foundation.Platform;

/// <summary>Provides access to the machine's file system.</summary>
public sealed class PhysicalFileSystem : IFileSystem
{
    /// <inheritdoc/>
    public IFileManipulation Files { get; } = new PhysicalFileManipulation();

    /// <inheritdoc/>
    public IDirectoryManipulation Directories { get; } = new PhysicalDirectoryManipulation();
}

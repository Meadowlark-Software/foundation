namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>A file system held in memory, behaving like <see cref="PhysicalFileSystem"/>, for tests.</summary>
/// <remarks>Safe to use from several threads. Last-write times come from the injected <see cref="TimeProvider"/>.</remarks>
public sealed class InMemoryFileSystem : IFileSystem
{
    /// <summary>Creates an empty file system, holding only the root of <see cref="InMemoryFileSystemOptions.CurrentDirectory"/>.</summary>
    public InMemoryFileSystem(TimeProvider timeProvider)
        : this(timeProvider, new InMemoryFileSystemOptions())
    {
    }

    /// <summary>Creates an empty file system with the given options, holding only the current directory's root.</summary>
    public InMemoryFileSystem(TimeProvider timeProvider, InMemoryFileSystemOptions options)
    {
        var root = Path.GetPathRoot(options.CurrentDirectory);
        if (string.IsNullOrEmpty(root))
        {
            throw new ArgumentException(
                $"The current directory must be a rooted path, but was '{options.CurrentDirectory}'.",
                nameof(options));
        }

        var paths = new InMemoryPaths(options);
        var entries = new EntryTable(paths, root);
        Files = new InMemoryFileManipulation(timeProvider, paths, entries);
        Directories = new InMemoryDirectoryManipulation(paths, entries);
    }

    /// <inheritdoc/>
    public IFileManipulation Files { get; }

    /// <inheritdoc/>
    public IDirectoryManipulation Directories { get; }
}

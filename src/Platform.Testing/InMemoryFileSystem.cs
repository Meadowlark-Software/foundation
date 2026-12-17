namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents an in-memory file system that behaves like <see cref="PhysicalFileSystem"/>, for tests.</summary>
/// <remarks>
/// This class is thread-safe. Last-write times come from the given <see cref="TimeProvider"/>. Content written to a
/// stream from <see cref="IFileManipulation.OpenWrite"/> is stored when the stream is flushed or disposed.
/// </remarks>
public sealed class InMemoryFileSystem : IFileSystem
{
    /// <summary>Initializes a new instance of the <see cref="InMemoryFileSystem"/> class with default options.</summary>
    /// <param name="timeProvider">The time provider that supplies last-write times.</param>
    /// <remarks>The file system contains only the root of <see cref="InMemoryFileSystemOptions.CurrentDirectory"/>.</remarks>
    public InMemoryFileSystem(TimeProvider timeProvider)
        : this(timeProvider, new InMemoryFileSystemOptions())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="InMemoryFileSystem"/> class with the specified options.</summary>
    /// <param name="timeProvider">The time provider that supplies last-write times.</param>
    /// <param name="options">The options that control how paths are resolved and compared.</param>
    /// <exception cref="ArgumentException"><see cref="InMemoryFileSystemOptions.CurrentDirectory"/> is not a rooted path.</exception>
    /// <remarks>The file system contains only the root of <see cref="InMemoryFileSystemOptions.CurrentDirectory"/>.</remarks>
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

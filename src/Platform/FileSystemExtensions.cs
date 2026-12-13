namespace Meadowlark.Foundation.Platform;

/// <summary>Lookups built on <see cref="IFileSystem"/>.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class FileSystemExtensions
{
    /// <summary>
    /// The nearest directory, from <paramref name="start"/> up to the root, that holds a file named
    /// <paramref name="fileName"/>, such as the repository root a test runs in; null when none does. <paramref name="start"/>
    /// is a full path.
    /// </summary>
    public static string? FindAncestorContaining(this IFileSystem fileSystem, string start, string fileName)
    {
        for (var directory = start; directory is not null; directory = Path.GetDirectoryName(directory))
        {
            if (fileSystem.Files.Exists(Path.Combine(directory, fileName)))
            {
                return directory;
            }
        }

        return null;
    }
}

namespace Meadowlark.Foundation.Platform;

// Static because extension methods must be.

/// <summary>Provides extension methods for <see cref="IFileSystem"/>.</summary>
public static class FileSystemExtensions
{
    /// <summary>Finds the nearest directory, from <paramref name="start"/> up to the root, that contains a file named <paramref name="fileName"/>.</summary>
    /// <param name="fileSystem">The file system to search.</param>
    /// <param name="start">The full path of the directory to search first.</param>
    /// <param name="fileName">The name of the file to look for.</param>
    /// <returns>The full path of the directory, or <see langword="null"/> if no directory contains the file.</returns>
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

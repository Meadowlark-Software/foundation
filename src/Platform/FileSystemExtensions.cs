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
            if (fileSystem.FileExists(Path.Combine(directory, fileName)))
            {
                return directory;
            }
        }

        return null;
    }

    /// <summary>
    /// The text of the file at <paramref name="path"/>, read synchronously, for code that is synchronous itself, such as
    /// a parser that runs inside a script engine; UTF-8, with a byte order mark detected and dropped.
    /// </summary>
    /// <remarks>Prefer <see cref="IFileSystem.ReadAllTextAsync"/> wherever the caller can wait.</remarks>
    public static string ReadAllText(this IFileSystem fileSystem, string path)
    {
        using var reader = new StreamReader(fileSystem.OpenRead(path));
        return reader.ReadToEnd();
    }

    /// <summary>The lines of the file at <paramref name="path"/>, read synchronously, as <see cref="ReadAllText"/> reads it.</summary>
    public static IReadOnlyList<string> ReadAllLines(this IFileSystem fileSystem, string path)
    {
        using var reader = new StreamReader(fileSystem.OpenRead(path));
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines;
    }
}

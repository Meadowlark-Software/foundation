namespace Meadowlark.Foundation.Platform;

/// <summary>The directory half of <see cref="IFileSystem"/>: what creates, deletes, lists or ascends a directory.</summary>
/// <remarks>
/// A listing returns full paths, sorted ordinally, and includes hidden entries, such as those whose names start with a
/// dot. It throws when the directory does not exist, so a mistyped path does not look like an empty directory; ask
/// <see cref="Exists"/> first where a missing one is expected. A pattern is made of <c>*</c> and <c>?</c>.
/// </remarks>
public interface IDirectoryManipulation
{
    /// <summary>Whether a directory exists at <paramref name="path"/>; false for a file.</summary>
    bool Exists(string path);

    /// <summary>Creates a directory and any missing parents; does nothing if it exists.</summary>
    /// <exception cref="IOException">A file exists at the path or at one of its parents.</exception>
    void Create(string path);

    /// <summary>Deletes a directory, and with <paramref name="recursive"/> everything in it.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    /// <exception cref="IOException">The directory is not empty and <paramref name="recursive"/> is false.</exception>
    void Delete(string path, bool recursive);

    /// <summary>The files directly inside a directory whose names match <paramref name="pattern"/>.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> EnumerateFiles(string path, string pattern);

    /// <summary>The files anywhere under a directory whose names match <paramref name="pattern"/>.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> EnumerateFilesRecursively(string path, string pattern);

    /// <summary>The directories directly inside a directory.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> EnumerateDirectories(string path);

    /// <summary>The full path of the directory holding <paramref name="path"/>, or null for a root.</summary>
    /// <remarks>As <c>Directory.GetParent</c>: the parent of a path ending in a separator is that path without it.</remarks>
    string? GetParent(string path);
}

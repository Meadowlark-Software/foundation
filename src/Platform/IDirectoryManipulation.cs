namespace Meadowlark.Foundation.Platform;

/// <summary>Provides methods that create, delete, and list directories.</summary>
/// <remarks>
/// Listings return full paths, sorted ordinally, and include hidden entries. A listing of a missing directory throws, so a
/// mistyped path does not look like an empty directory. Patterns may contain the <c>*</c> and <c>?</c> wildcards, which
/// match the same way on every platform.
/// </remarks>
public interface IDirectoryManipulation
{
    /// <summary>Determines whether a directory exists.</summary>
    /// <param name="path">The path to check.</param>
    /// <returns><see langword="true"/> if <paramref name="path"/> is an existing directory; otherwise, <see langword="false"/>.</returns>
    bool Exists(string path);

    /// <summary>Creates a directory and any missing parent directories, unless it already exists.</summary>
    /// <param name="path">The directory to create.</param>
    /// <exception cref="IOException">A file exists at <paramref name="path"/> or at one of its parents.</exception>
    void Create(string path);

    /// <summary>Deletes a directory.</summary>
    /// <param name="path">The directory to delete.</param>
    /// <param name="recursive"><see langword="true"/> to delete the directory's contents too; otherwise, <see langword="false"/>.</param>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    /// <exception cref="IOException">The directory is not empty and <paramref name="recursive"/> is <see langword="false"/>.</exception>
    void Delete(string path, bool recursive);

    /// <summary>Lists the files in a directory whose names match a pattern.</summary>
    /// <param name="path">The directory to search.</param>
    /// <param name="pattern">The pattern to match file names against.</param>
    /// <returns>The full paths of the matching files.</returns>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> EnumerateFiles(string path, string pattern);

    /// <summary>Lists the files in a directory and all its subdirectories whose names match a pattern.</summary>
    /// <param name="path">The directory to search.</param>
    /// <param name="pattern">The pattern to match file names against.</param>
    /// <returns>The full paths of the matching files.</returns>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> EnumerateFilesRecursively(string path, string pattern);

    /// <summary>Lists the subdirectories of a directory.</summary>
    /// <param name="path">The directory to search.</param>
    /// <returns>The full paths of the subdirectories.</returns>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> EnumerateDirectories(string path);

    /// <summary>Gets the parent directory of a path.</summary>
    /// <param name="path">The path of a file or directory.</param>
    /// <returns>The full path of the parent directory, or <see langword="null"/> if <paramref name="path"/> is a root.</returns>
    /// <remarks>As with <c>Directory.GetParent</c>, the parent of a path that ends in a separator is that path without it.</remarks>
    string? GetParent(string path);
}

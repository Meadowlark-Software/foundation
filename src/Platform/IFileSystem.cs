namespace Meadowlark.Foundation.Platform;

/// <summary>Reads and writes files and directories.</summary>
/// <remarks>
/// Every implementation behaves like <c>System.IO</c>: the same exception types for the same failures, so swapping one
/// in for <c>File</c> and <c>Directory</c> changes no behavior. Text is UTF-8, written without a byte order mark.
/// Relative paths resolve against the implementation's current directory. Listings are sorted ordinally and return
/// full paths.
/// </remarks>
public interface IFileSystem
{
    /// <summary>Whether a file exists at <paramref name="path"/>; false for a directory.</summary>
    bool FileExists(string path);

    /// <summary>Whether a directory exists at <paramref name="path"/>; false for a file.</summary>
    bool DirectoryExists(string path);

    /// <summary>Reads a whole file as UTF-8 text.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="DirectoryNotFoundException">A directory in the path does not exist.</exception>
    Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken);

    /// <summary>Reads a whole file as bytes.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="DirectoryNotFoundException">A directory in the path does not exist.</exception>
    Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken);

    /// <summary>Opens a file for reading.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="DirectoryNotFoundException">A directory in the path does not exist.</exception>
    Stream OpenRead(string path);

    /// <summary>Creates or truncates a file and opens it for writing; the content is complete when the stream is disposed.</summary>
    /// <exception cref="DirectoryNotFoundException">The file's directory does not exist.</exception>
    Stream Create(string path);

    /// <summary>Creates or overwrites a file with UTF-8 text.</summary>
    /// <exception cref="DirectoryNotFoundException">The file's directory does not exist.</exception>
    Task WriteAllTextAsync(string path, string text, CancellationToken cancellationToken);

    /// <summary>Creates or overwrites a file with bytes.</summary>
    /// <exception cref="DirectoryNotFoundException">The file's directory does not exist.</exception>
    Task WriteAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken);

    /// <summary>Creates a directory and any missing parents; does nothing if it exists.</summary>
    /// <exception cref="IOException">A file exists at the path or at one of its parents.</exception>
    void CreateDirectory(string path);

    /// <summary>Deletes a file; does nothing if the file does not exist but its directory does.</summary>
    /// <exception cref="DirectoryNotFoundException">The file's directory does not exist.</exception>
    void DeleteFile(string path);

    /// <summary>Deletes a directory, and with <paramref name="recursive"/> everything in it.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    /// <exception cref="IOException">The directory is not empty and <paramref name="recursive"/> is false.</exception>
    void DeleteDirectory(string path, bool recursive);

    /// <summary>Moves a file, replacing an existing destination only when <paramref name="overwrite"/> is true.</summary>
    /// <exception cref="FileNotFoundException">The source file does not exist.</exception>
    /// <exception cref="IOException">The destination exists and <paramref name="overwrite"/> is false.</exception>
    void MoveFile(string source, string destination, bool overwrite);

    /// <summary>Copies a file, replacing an existing destination only when <paramref name="overwrite"/> is true.</summary>
    /// <exception cref="FileNotFoundException">The source file does not exist.</exception>
    /// <exception cref="IOException">The destination exists and <paramref name="overwrite"/> is false.</exception>
    void CopyFile(string source, string destination, bool overwrite);

    /// <summary>Lists the files in a directory whose names match a pattern of <c>*</c> and <c>?</c>.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> GetFiles(string directory, string pattern, bool recursive);

    /// <summary>Lists the directories in a directory whose names match a pattern of <c>*</c> and <c>?</c>.</summary>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    IReadOnlyList<string> GetDirectories(string directory, string pattern, bool recursive);

    /// <summary>When a file was last written, in UTC.</summary>
    /// <remarks>Unlike <c>File.GetLastWriteTimeUtc</c>, a missing file throws instead of returning a year-1601 date.</remarks>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    DateTimeOffset GetLastWriteTime(string path);

    /// <summary>A file's length in bytes.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    long GetLength(string path);
}

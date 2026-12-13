namespace Meadowlark.Foundation.Platform;

/// <summary>The file half of <see cref="IFileSystem"/>: what reads, writes, moves or deletes one file.</summary>
/// <remarks>
/// Text is UTF-8, written without a byte order mark; one that is read is detected and dropped. Reading a file that does
/// not exist throws <see cref="FileNotFoundException"/>, and reading or writing one whose directory does not exist throws
/// <see cref="DirectoryNotFoundException"/>.
/// </remarks>
public interface IFileManipulation
{
    /// <summary>Whether a file exists at <paramref name="path"/>; false for a directory.</summary>
    bool Exists(string path);

    /// <summary>When a file was last written, in UTC.</summary>
    /// <remarks>Unlike <c>File.GetLastWriteTimeUtc</c>, a missing file throws instead of returning a year-1601 date.</remarks>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    DateTimeOffset LastWriteUtc(string path);

    /// <summary>Reads a whole file as text, for code that is synchronous itself; prefer <see cref="ReadTextAsync"/>.</summary>
    string ReadText(string path);

    /// <summary>Reads a whole file as text.</summary>
    Task<string> ReadTextAsync(string path, CancellationToken cancellationToken);

    /// <summary>The lines of a text file, read one at a time as the caller asks for them.</summary>
    /// <remarks>
    /// A missing file throws from this call, not from the first line. The file stays open until the caller finishes
    /// enumerating; <see cref="ReadLinesAsync"/> reads them all at once.
    /// </remarks>
    IEnumerable<string> ReadLines(string path);

    /// <summary>Reads all the lines of a text file.</summary>
    Task<IReadOnlyList<string>> ReadLinesAsync(string path, CancellationToken cancellationToken);

    /// <summary>Reads a whole file as bytes.</summary>
    byte[] ReadBytes(string path);

    /// <summary>Creates or overwrites a file with text, for code that is synchronous itself; prefer <see cref="WriteTextAsync"/>.</summary>
    void WriteText(string path, string content);

    /// <summary>Creates or overwrites a file with text.</summary>
    Task WriteTextAsync(string path, string content, CancellationToken cancellationToken);

    /// <summary>Creates or overwrites a file with bytes, for code that is synchronous itself; prefer <see cref="WriteBytesAsync"/>.</summary>
    void WriteBytes(string path, ReadOnlyMemory<byte> content);

    /// <summary>Creates or overwrites a file with bytes.</summary>
    Task WriteBytesAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Opens a file for reading, even while another process writes, moves or deletes it.</summary>
    Stream OpenRead(string path);

    /// <summary>Creates or truncates a file and opens it for writing.</summary>
    /// <remarks>
    /// <see cref="OpenRead"/> can read what has been flushed while the stream is still open; the content is complete when
    /// the stream is disposed.
    /// </remarks>
    Stream OpenWrite(string path);

    /// <summary>Moves a file, replacing an existing destination only when <paramref name="overwrite"/> is true.</summary>
    /// <exception cref="FileNotFoundException">The source file does not exist.</exception>
    /// <exception cref="IOException">The destination exists and <paramref name="overwrite"/> is false.</exception>
    void Move(string source, string destination, bool overwrite);

    /// <summary>Deletes a file; does nothing if there is none, or no directory to hold it.</summary>
    /// <remarks>Unlike <c>File.Delete</c>, a missing directory does not throw: either way the file is gone.</remarks>
    /// <exception cref="UnauthorizedAccessException">The path is a directory.</exception>
    void Delete(string path);
}

namespace Meadowlark.Foundation.Platform;

/// <summary>Provides methods that read, write, move, and delete files.</summary>
/// <remarks>
/// Text is written as UTF-8 without a byte order mark; a byte order mark is removed when text is read. Reading a missing
/// file throws <see cref="FileNotFoundException"/>, and reading or writing a file whose directory is missing throws
/// <see cref="DirectoryNotFoundException"/>.
/// </remarks>
public interface IFileManipulation
{
    /// <summary>Determines whether a file exists.</summary>
    /// <param name="path">The path to check.</param>
    /// <returns><see langword="true"/> if <paramref name="path"/> is an existing file; otherwise, <see langword="false"/>.</returns>
    bool Exists(string path);

    /// <summary>Gets the time a file was last written to, in UTC.</summary>
    /// <param name="path">The file to check.</param>
    /// <returns>The time the file was last written to.</returns>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <remarks>Unlike <c>File.GetLastWriteTimeUtc</c>, this method throws for a missing file instead of returning a date in 1601.</remarks>
    DateTimeOffset LastWriteUtc(string path);

    /// <summary>Reads all the text in a file.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The file's text.</returns>
    /// <remarks>Use <see cref="ReadTextAsync"/> unless the caller is synchronous.</remarks>
    string ReadText(string path);

    /// <summary>Reads all the text in a file asynchronously.</summary>
    /// <param name="path">The file to read.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the file's text.</returns>
    Task<string> ReadTextAsync(string path, CancellationToken cancellationToken);

    /// <summary>Reads the lines of a file as they are enumerated.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The file's lines.</returns>
    /// <remarks>
    /// A missing file throws from this call, not from the enumeration. The file stays open until the enumeration ends; use
    /// <see cref="ReadLinesAsync"/> to read every line at once.
    /// </remarks>
    IEnumerable<string> ReadLines(string path);

    /// <summary>Reads all the lines of a file asynchronously.</summary>
    /// <param name="path">The file to read.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the file's lines.</returns>
    Task<IReadOnlyList<string>> ReadLinesAsync(string path, CancellationToken cancellationToken);

    /// <summary>Reads all the bytes in a file.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The file's bytes.</returns>
    byte[] ReadBytes(string path);

    /// <summary>Writes text to a file, replacing any existing content.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="content">The text to write.</param>
    /// <remarks>Use <see cref="WriteTextAsync"/> unless the caller is synchronous.</remarks>
    void WriteText(string path, string content);

    /// <summary>Writes text to a file asynchronously, replacing any existing content.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="content">The text to write.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task WriteTextAsync(string path, string content, CancellationToken cancellationToken);

    /// <summary>Writes bytes to a file, replacing any existing content.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="content">The bytes to write.</param>
    /// <remarks>Use <see cref="WriteBytesAsync"/> unless the caller is synchronous.</remarks>
    void WriteBytes(string path, ReadOnlyMemory<byte> content);

    /// <summary>Writes bytes to a file asynchronously, replacing any existing content.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="content">The bytes to write.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task WriteBytesAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Opens a file for reading.</summary>
    /// <param name="path">The file to open.</param>
    /// <returns>A stream that reads the file.</returns>
    /// <remarks>Another process can write, move, or delete the file while it is open.</remarks>
    Stream OpenRead(string path);

    /// <summary>Creates or truncates a file and opens it for writing.</summary>
    /// <param name="path">The file to open.</param>
    /// <returns>A stream that writes the file.</returns>
    /// <remarks><see cref="OpenRead"/> can read flushed content while the stream is open.</remarks>
    Stream OpenWrite(string path);

    /// <summary>Moves a file.</summary>
    /// <param name="source">The file to move.</param>
    /// <param name="destination">The new path of the file.</param>
    /// <param name="overwrite"><see langword="true"/> to replace an existing file at <paramref name="destination"/>; otherwise, <see langword="false"/>.</param>
    /// <exception cref="FileNotFoundException"><paramref name="source"/> does not exist.</exception>
    /// <exception cref="IOException"><paramref name="destination"/> exists and <paramref name="overwrite"/> is <see langword="false"/>.</exception>
    void Move(string source, string destination, bool overwrite);

    /// <summary>Deletes a file, if it exists.</summary>
    /// <param name="path">The file to delete.</param>
    /// <exception cref="UnauthorizedAccessException"><paramref name="path"/> is a directory.</exception>
    /// <remarks>Unlike <c>File.Delete</c>, this method does not throw when the file's directory is missing.</remarks>
    void Delete(string path);
}

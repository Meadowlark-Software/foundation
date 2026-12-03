// This type is the one place the banned file APIs are allowed: it is the file system everything else injects.
#pragma warning disable RS0030

using System.Text;

namespace Meadowlark.Foundation.Platform;

/// <summary>The machine's file system.</summary>
public sealed class PhysicalFileSystem : IFileSystem
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc/>
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc/>
    public bool DirectoryExists(string path) => Directory.Exists(path);

    /// <inheritdoc/>
    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken) =>
        File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken);

    /// <inheritdoc/>
    public Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken) =>
        File.ReadAllBytesAsync(path, cancellationToken);

    /// <inheritdoc/>
    public Stream OpenRead(string path) => File.OpenRead(path);

    /// <inheritdoc/>
    public Stream Create(string path) => File.Create(path);

    /// <inheritdoc/>
    public Task WriteAllTextAsync(string path, string text, CancellationToken cancellationToken) =>
        File.WriteAllTextAsync(path, text, Utf8NoBom, cancellationToken);

    /// <inheritdoc/>
    public Task WriteAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken) =>
        File.WriteAllBytesAsync(path, bytes, cancellationToken);

    /// <inheritdoc/>
    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    /// <inheritdoc/>
    public void DeleteFile(string path)
    {
        // File.Delete ignores a missing directory on some platforms; the contract says it throws.
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null && !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Could not find a part of the path '{path}'.");
        }

        File.Delete(path);
    }

    /// <inheritdoc/>
    public void DeleteDirectory(string path, bool recursive) => Directory.Delete(path, recursive);

    /// <inheritdoc/>
    public void MoveFile(string source, string destination, bool overwrite) => File.Move(source, destination, overwrite);

    /// <inheritdoc/>
    public void CopyFile(string source, string destination, bool overwrite) => File.Copy(source, destination, overwrite);

    /// <inheritdoc/>
    public IReadOnlyList<string> GetFiles(string directory, string pattern, bool recursive) =>
        Sorted(Directory.GetFiles(Path.GetFullPath(directory), pattern, Options(recursive)));

    /// <inheritdoc/>
    public IReadOnlyList<string> GetDirectories(string directory, string pattern, bool recursive) =>
        Sorted(Directory.GetDirectories(Path.GetFullPath(directory), pattern, Options(recursive)));

    /// <inheritdoc/>
    public DateTimeOffset GetLastWriteTime(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Could not find file '{path}'.", path);
        }

        return new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
    }

    /// <inheritdoc/>
    public long GetLength(string path) => new FileInfo(path).Length;

    // Simple matching makes * and ? mean the same on every platform, without Win32's three-letter extension quirk.
    private static EnumerationOptions Options(bool recursive) => new()
    {
        MatchType = MatchType.Simple,
        RecurseSubdirectories = recursive,
        IgnoreInaccessible = false,
    };

    private static string[] Sorted(string[] paths)
    {
        Array.Sort(paths, StringComparer.Ordinal);
        return paths;
    }
}

// This type and PhysicalDirectoryManipulation are the only places the banned file APIs are allowed: they are the file
// system everything else injects.
#pragma warning disable RS0030

namespace Meadowlark.Foundation.Platform;

/// <summary>Provides file operations on the machine's file system.</summary>
internal sealed class PhysicalFileManipulation : IFileManipulation
{
    private const int BufferSize = 4096;

    public bool Exists(string path) => File.Exists(path);

    public DateTimeOffset LastWriteUtc(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Could not find file '{path}'.", path);
        }

        return new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
    }

    public string ReadText(string path) => File.ReadAllText(path);

    public Task<string> ReadTextAsync(string path, CancellationToken cancellationToken) => File.ReadAllTextAsync(path, cancellationToken);

    public IEnumerable<string> ReadLines(string path) => File.ReadLines(path);

    public async Task<IReadOnlyList<string>> ReadLinesAsync(string path, CancellationToken cancellationToken) =>
        await File.ReadAllLinesAsync(path, cancellationToken).ConfigureAwait(false);

    public byte[] ReadBytes(string path) => File.ReadAllBytes(path);

    public void WriteText(string path, string content) => File.WriteAllText(path, content);

    public Task WriteTextAsync(string path, string content, CancellationToken cancellationToken) =>
        File.WriteAllTextAsync(path, content, cancellationToken);

    public void WriteBytes(string path, ReadOnlyMemory<byte> content) => File.WriteAllBytes(path, content.Span);

    public Task WriteBytesAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        File.WriteAllBytesAsync(path, content, cancellationToken);

    // Shares everything, where File.OpenRead refuses a file that is open for writing.
    public Stream OpenRead(string path) =>
        new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    // Shares reading, where File.Create shares nothing, so a reader can follow a file as it grows.
    public Stream OpenWrite(string path) =>
        new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, BufferSize, useAsync: true);

    public void Move(string source, string destination, bool overwrite) => File.Move(source, destination, overwrite);

    public void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (DirectoryNotFoundException)
        {
            // With no directory there is no file, which is what the caller asked for.
        }
    }
}

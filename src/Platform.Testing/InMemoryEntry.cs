namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents a file or directory in an <see cref="InMemoryFileSystem"/>.</summary>
internal sealed record InMemoryEntry(bool IsDirectory, byte[] Content, DateTimeOffset LastWrite)
{
    public static InMemoryEntry Directory() => new(true, [], DateTimeOffset.MinValue);

    public static InMemoryEntry File(byte[] content, DateTimeOffset lastWrite) => new(false, content, lastWrite);
}

using System.Text;

namespace Meadowlark.Foundation.Platform.Tests;

/// <summary>What every <see cref="IFileSystem"/> does with file content.</summary>
/// <remarks>Abstract so that each implementation runs the same tests through a sealed subclass.</remarks>
public abstract class FileContentContract<TSubject> : IDisposable
    where TSubject : IFileSystemSubject, new()
{
    private const string NonAsciiText = "Grüße, 世界 ✓";
    private static readonly byte[] SomeBytes = [0, 1, 2, 254, 255];

    private readonly TSubject _subject = new();

    private IFileSystem FileSystem => _subject.FileSystem;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TextWrittenIsReadBackUnchanged()
    {
        var path = InRoot("note.txt");

        await FileSystem.WriteAllTextAsync(path, NonAsciiText, Token);

        Assert.Equal(NonAsciiText, await FileSystem.ReadAllTextAsync(path, Token));
    }

    [Fact]
    public async Task TextIsWrittenAsUtf8WithoutAByteOrderMark()
    {
        var path = InRoot("note.txt");

        await FileSystem.WriteAllTextAsync(path, NonAsciiText, Token);

        Assert.Equal(new UTF8Encoding(false).GetBytes(NonAsciiText), await FileSystem.ReadAllBytesAsync(path, Token));
    }

    [Fact]
    public async Task BytesWrittenAreReadBackUnchanged()
    {
        var path = InRoot("data.bin");

        await FileSystem.WriteAllBytesAsync(path, SomeBytes, Token);

        Assert.Equal(SomeBytes, await FileSystem.ReadAllBytesAsync(path, Token));
    }

    [Fact]
    public async Task ReadingAMissingFileThrowsFileNotFound()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() => FileSystem.ReadAllTextAsync(InRoot("missing.txt"), Token));
    }

    [Fact]
    public async Task ReadingInAMissingDirectoryThrowsDirectoryNotFound()
    {
        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => FileSystem.ReadAllBytesAsync(InRoot("missing", "data.bin"), Token));
    }

    [Fact]
    public async Task WritingInAMissingDirectoryThrowsDirectoryNotFound()
    {
        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => FileSystem.WriteAllTextAsync(InRoot("missing", "note.txt"), NonAsciiText, Token));
    }

    [Fact]
    public async Task WritingToADirectoryPathThrowsUnauthorizedAccess()
    {
        var path = InRoot("folder");
        FileSystem.CreateDirectory(path);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => FileSystem.WriteAllTextAsync(path, NonAsciiText, Token));
    }

    [Fact]
    public async Task AStreamFromCreateHoldsWhatWasWrittenOnceDisposed()
    {
        var path = InRoot("data.bin");

        await using (var stream = FileSystem.Create(path))
        {
            await stream.WriteAsync(SomeBytes, Token);
        }

        Assert.Equal(SomeBytes, await FileSystem.ReadAllBytesAsync(path, Token));
    }

    [Fact]
    public async Task OpenReadReturnsTheFileContent()
    {
        var path = InRoot("data.bin");
        await FileSystem.WriteAllBytesAsync(path, SomeBytes, Token);

        await using var stream = FileSystem.OpenRead(path);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy, Token);

        Assert.Equal(SomeBytes, copy.ToArray());
    }

    [Fact]
    public void OpeningAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => FileSystem.OpenRead(InRoot("missing.bin")));
    }

    [Fact]
    public async Task LengthIsTheNumberOfBytes()
    {
        var path = InRoot("data.bin");

        await FileSystem.WriteAllBytesAsync(path, SomeBytes, Token);

        Assert.Equal(SomeBytes.Length, FileSystem.GetLength(path));
    }

    [Fact]
    public async Task LastWriteTimeIsWhenTheFileWasWritten()
    {
        var path = InRoot("note.txt");
        var before = _subject.Clock.GetUtcNow();

        await FileSystem.WriteAllTextAsync(path, NonAsciiText, Token);

        var written = FileSystem.GetLastWriteTime(path);
        var after = _subject.Clock.GetUtcNow();
        Assert.Equal(TimeSpan.Zero, written.Offset);
        Assert.InRange(written, before.AddSeconds(-2), after.AddSeconds(2));
    }

    [Fact]
    public void LastWriteTimeOfAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => FileSystem.GetLastWriteTime(InRoot("missing.txt")));
    }

    [Fact]
    public void LengthOfAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => FileSystem.GetLength(InRoot("missing.txt")));
    }

    public void Dispose()
    {
        _subject.Dispose();
        GC.SuppressFinalize(this);
    }

    private string InRoot(params string[] parts) => Path.Combine([_subject.Root, .. parts]);
}

public sealed class PhysicalFileContentTests : FileContentContract<PhysicalSubject>;

public sealed class InMemoryFileContentTests : FileContentContract<InMemorySubject>;

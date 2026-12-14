using System.Collections.Immutable;
using System.Text;

namespace Meadowlark.Foundation.Platform.Tests;

// Abstract so that each implementation runs the same tests through a sealed subclass.
public abstract class FileContentContract<TSubject> : IDisposable
    where TSubject : IFileSystemSubject, new()
{
    private const string NonAsciiText = "Grüße, 世界 ✓";

    private readonly TSubject _subject = new();

    private IFileSystem FileSystem => _subject.FileSystem;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TextWrittenIsReadBackUnchanged()
    {
        var path = InRoot("note.txt");

        await FileSystem.Files.WriteTextAsync(path, NonAsciiText, Token);

        Assert.Equal(NonAsciiText, await FileSystem.Files.ReadTextAsync(path, Token));
    }

    [Fact]
    public async Task TextIsWrittenAsUtf8WithoutAByteOrderMark()
    {
        var path = InRoot("note.txt");

        await FileSystem.Files.WriteTextAsync(path, NonAsciiText, Token);

        Assert.Equal(new UTF8Encoding(false).GetBytes(NonAsciiText), FileSystem.Files.ReadBytes(path));
    }

    [Fact]
    public async Task BytesWrittenAreReadBackUnchanged()
    {
        var path = InRoot("data.bin");

        await FileSystem.Files.WriteBytesAsync(path, Samples.Bytes.AsMemory(), Token);

        Assert.Equal(Samples.Bytes, FileSystem.Files.ReadBytes(path));
    }

    [Fact]
    public async Task ReadingAMissingFileThrowsFileNotFound()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(() => FileSystem.Files.ReadTextAsync(InRoot("missing.txt"), Token));
    }

    [Fact]
    public async Task WritingInAMissingDirectoryThrowsDirectoryNotFound()
    {
        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => FileSystem.Files.WriteTextAsync(InRoot("missing", "note.txt"), NonAsciiText, Token));
    }

    [Fact]
    public async Task WritingToADirectoryPathThrowsUnauthorizedAccess()
    {
        var path = InRoot("folder");
        FileSystem.Directories.Create(path);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => FileSystem.Files.WriteTextAsync(path, NonAsciiText, Token));
    }

    [Fact]
    public void TextAndBytesWrittenSynchronouslyAreReadBackUnchanged()
    {
        FileSystem.Files.WriteText(InRoot("note.txt"), NonAsciiText);
        FileSystem.Files.WriteBytes(InRoot("data.bin"), Samples.Bytes.AsMemory());

        Assert.Equal(NonAsciiText, FileSystem.Files.ReadText(InRoot("note.txt")));
        Assert.Equal(Samples.Bytes, FileSystem.Files.ReadBytes(InRoot("data.bin")));
    }

    [Fact]
    public async Task TheLinesOfAFileAreReadWithoutTheirEndings()
    {
        var path = InRoot("lines.txt");
        FileSystem.Files.WriteText(path, "first\nsecond\r\n\nlast\n");

        Assert.Equal(Samples.Lines, FileSystem.Files.ReadLines(path));
        Assert.Equal(Samples.Lines, await FileSystem.Files.ReadLinesAsync(path, Token));
    }

    [Fact]
    public void ReadingTheLinesOfAMissingFileThrowsBeforeTheyAreEnumerated()
    {
        Assert.Throws<FileNotFoundException>(() => { _ = FileSystem.Files.ReadLines(InRoot("missing.txt")); });
    }

    [Fact]
    public void AByteOrderMarkIsNotPartOfTheText()
    {
        var path = InRoot("marked.txt");
        FileSystem.Files.WriteBytes(path, new byte[] { 0xEF, 0xBB, 0xBF, (byte)'a' });

        Assert.Equal("a", FileSystem.Files.ReadText(path));
        Assert.Equal(["a"], FileSystem.Files.ReadLines(path));
    }

    [Fact]
    public void ReadingInAMissingDirectoryThrowsDirectoryNotFound()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.Files.ReadBytes(InRoot("missing", "data.bin")));
    }

    [Fact]
    public async Task OpenWriteReplacesTheFileWithWhatWasWritten()
    {
        var path = InRoot("data.bin");
        await FileSystem.Files.WriteTextAsync(path, NonAsciiText, Token);

        await using (var stream = FileSystem.Files.OpenWrite(path))
        {
            await stream.WriteAsync(Samples.Bytes.AsMemory(), Token);
        }

        Assert.Equal(Samples.Bytes, FileSystem.Files.ReadBytes(path));
    }

    [Fact]
    public async Task WhatHasBeenFlushedCanBeReadWhileTheFileIsStillBeingWritten()
    {
        var path = InRoot("data.bin");
        await using var writing = FileSystem.Files.OpenWrite(path);
        await writing.WriteAsync(Samples.Bytes.AsMemory(), Token);
        await writing.FlushAsync(Token);

        await using var reading = FileSystem.Files.OpenRead(path);
        using var copy = new MemoryStream();
        await reading.CopyToAsync(copy, Token);

        Assert.Equal(Samples.Bytes, copy.ToArray());
    }

    [Fact]
    public async Task OpenReadReturnsTheFileContent()
    {
        var path = InRoot("data.bin");
        await FileSystem.Files.WriteBytesAsync(path, Samples.Bytes.AsMemory(), Token);

        await using var stream = FileSystem.Files.OpenRead(path);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy, Token);

        Assert.Equal(Samples.Bytes, copy.ToArray());
    }

    [Fact]
    public void OpeningAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => FileSystem.Files.OpenRead(InRoot("missing.bin")));
    }

    [Fact]
    public async Task LastWriteTimeIsWhenTheFileWasWritten()
    {
        var path = InRoot("note.txt");
        var before = _subject.Clock.GetUtcNow();

        await FileSystem.Files.WriteTextAsync(path, NonAsciiText, Token);

        var written = FileSystem.Files.LastWriteUtc(path);
        var after = _subject.Clock.GetUtcNow();
        Assert.Equal(TimeSpan.Zero, written.Offset);
        Assert.InRange(written, before.AddSeconds(-2), after.AddSeconds(2));
    }

    [Fact]
    public void LastWriteTimeOfAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => FileSystem.Files.LastWriteUtc(InRoot("missing.txt")));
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

// Static because it holds only constants, and outside the generic contract so every implementation is given the same ones.
file static class Samples
{
    public static readonly ImmutableArray<byte> Bytes = [0, 1, 2, 254, 255];

    public static readonly ImmutableArray<string> Lines = ["first", "second", "", "last"];
}

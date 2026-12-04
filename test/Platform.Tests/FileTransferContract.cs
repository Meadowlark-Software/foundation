namespace Meadowlark.Foundation.Platform.Tests;

/// <summary>What every <see cref="IFileSystem"/> does when moving and copying files.</summary>
/// <remarks>Abstract so that each implementation runs the same tests through a sealed subclass.</remarks>
public abstract class FileTransferContract<TSubject> : IDisposable
    where TSubject : IFileSystemSubject, new()
{
    private const string Original = "original";
    private const string Replacement = "replacement";

    private readonly TSubject _subject = new();

    private IFileSystem FileSystem => _subject.FileSystem;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MovingOntoAnExistingFileWithoutOverwriteThrowsIoExceptionAndKeepsBoth()
    {
        var (source, destination) = await TwoFiles();

        Assert.ThrowsAny<IOException>(() => FileSystem.MoveFile(source, destination, overwrite: false));
        Assert.Equal(Original, await FileSystem.ReadAllTextAsync(source, Token));
        Assert.Equal(Replacement, await FileSystem.ReadAllTextAsync(destination, Token));
    }

    [Fact]
    public async Task MovingWithOverwriteReplacesTheDestinationAndRemovesTheSource()
    {
        var (source, destination) = await TwoFiles();

        FileSystem.MoveFile(source, destination, overwrite: true);

        Assert.False(FileSystem.FileExists(source));
        Assert.Equal(Original, await FileSystem.ReadAllTextAsync(destination, Token));
    }

    [Fact]
    public void MovingAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(
            () => FileSystem.MoveFile(InRoot("missing.txt"), InRoot("moved.txt"), overwrite: false));
    }

    [Fact]
    public async Task CopyingLeavesTheSourceInPlace()
    {
        var source = InRoot("source.txt");
        await FileSystem.WriteAllTextAsync(source, Original, Token);

        FileSystem.CopyFile(source, InRoot("copy.txt"), overwrite: false);

        Assert.Equal(Original, await FileSystem.ReadAllTextAsync(source, Token));
        Assert.Equal(Original, await FileSystem.ReadAllTextAsync(InRoot("copy.txt"), Token));
    }

    [Fact]
    public async Task CopyingOntoAnExistingFileWithoutOverwriteThrowsIoException()
    {
        var (source, destination) = await TwoFiles();

        Assert.ThrowsAny<IOException>(() => FileSystem.CopyFile(source, destination, overwrite: false));
        Assert.Equal(Replacement, await FileSystem.ReadAllTextAsync(destination, Token));
    }

    public void Dispose()
    {
        _subject.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<(string Source, string Destination)> TwoFiles()
    {
        var source = InRoot("source.txt");
        var destination = InRoot("destination.txt");
        await FileSystem.WriteAllTextAsync(source, Original, Token);
        await FileSystem.WriteAllTextAsync(destination, Replacement, Token);
        return (source, destination);
    }

    private string InRoot(params string[] parts) => Path.Combine([_subject.Root, .. parts]);
}

public sealed class PhysicalFileTransferTests : FileTransferContract<PhysicalSubject>;

public sealed class InMemoryFileTransferTests : FileTransferContract<InMemorySubject>;

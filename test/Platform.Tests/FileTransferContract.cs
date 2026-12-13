namespace Meadowlark.Foundation.Platform.Tests;

// Abstract so that each implementation runs the same tests through a sealed subclass.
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

        Assert.ThrowsAny<IOException>(() => FileSystem.Files.Move(source, destination, overwrite: false));
        Assert.Equal(Original, await FileSystem.Files.ReadTextAsync(source, Token));
        Assert.Equal(Replacement, await FileSystem.Files.ReadTextAsync(destination, Token));
    }

    [Fact]
    public async Task MovingWithOverwriteReplacesTheDestinationAndRemovesTheSource()
    {
        var (source, destination) = await TwoFiles();

        FileSystem.Files.Move(source, destination, overwrite: true);

        Assert.False(FileSystem.Files.Exists(source));
        Assert.Equal(Original, await FileSystem.Files.ReadTextAsync(destination, Token));
    }

    [Fact]
    public void MovingAMissingFileThrowsFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(
            () => FileSystem.Files.Move(InRoot("missing.txt"), InRoot("moved.txt"), overwrite: false));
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
        await FileSystem.Files.WriteTextAsync(source, Original, Token);
        await FileSystem.Files.WriteTextAsync(destination, Replacement, Token);
        return (source, destination);
    }

    private string InRoot(params string[] parts) => Path.Combine([_subject.Root, .. parts]);
}

public sealed class PhysicalFileTransferTests : FileTransferContract<PhysicalSubject>;

public sealed class InMemoryFileTransferTests : FileTransferContract<InMemorySubject>;

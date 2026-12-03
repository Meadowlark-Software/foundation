namespace Meadowlark.Foundation.Platform.Tests;

/// <summary>What every <see cref="IFileSystem"/> does with directories, listings, moves and copies.</summary>
/// <remarks>Abstract so that each implementation runs the same tests through a sealed subclass.</remarks>
public abstract class DirectoryContract<TSubject> : IDisposable
    where TSubject : IFileSystemSubject, new()
{
    private const string Original = "original";
    private const string Replacement = "replacement";

    private readonly TSubject _subject = new();

    private IFileSystem FileSystem => _subject.FileSystem;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFileIsNotADirectoryAndADirectoryIsNotAFile()
    {
        var file = InRoot("note.txt");
        var directory = InRoot("folder");
        await FileSystem.WriteAllTextAsync(file, Original, Token);
        FileSystem.CreateDirectory(directory);

        Assert.True(FileSystem.FileExists(file));
        Assert.False(FileSystem.DirectoryExists(file));
        Assert.True(FileSystem.DirectoryExists(directory));
        Assert.False(FileSystem.FileExists(directory));
    }

    [Fact]
    public void CreatingADirectoryCreatesItsMissingParents()
    {
        var nested = InRoot("a", "b", "c");

        FileSystem.CreateDirectory(nested);

        Assert.True(FileSystem.DirectoryExists(InRoot("a", "b")));
        Assert.True(FileSystem.DirectoryExists(nested));
    }

    [Fact]
    public void CreatingAnExistingDirectoryDoesNothing()
    {
        var directory = InRoot("folder");
        FileSystem.CreateDirectory(directory);

        FileSystem.CreateDirectory(directory);

        Assert.True(FileSystem.DirectoryExists(directory));
    }

    [Fact]
    public async Task CreatingADirectoryUnderAFileThrowsIOException()
    {
        var file = InRoot("note.txt");
        await FileSystem.WriteAllTextAsync(file, Original, Token);

        Assert.ThrowsAny<IOException>(() => FileSystem.CreateDirectory(Path.Combine(file, "child")));
    }

    [Fact]
    public void DeletingAMissingFileInAnExistingDirectoryDoesNothing()
    {
        FileSystem.DeleteFile(InRoot("missing.txt"));

        Assert.False(FileSystem.FileExists(InRoot("missing.txt")));
    }

    [Fact]
    public void DeletingAFileInAMissingDirectoryThrowsDirectoryNotFound()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.DeleteFile(InRoot("missing", "note.txt")));
    }

    [Fact]
    public async Task DeletingANonEmptyDirectoryWithoutRecursionThrowsIOException()
    {
        var directory = InRoot("folder");
        FileSystem.CreateDirectory(directory);
        await FileSystem.WriteAllTextAsync(Path.Combine(directory, "note.txt"), Original, Token);

        Assert.ThrowsAny<IOException>(() => FileSystem.DeleteDirectory(directory, recursive: false));
        Assert.True(FileSystem.DirectoryExists(directory));
    }

    [Fact]
    public async Task DeletingADirectoryRecursivelyRemovesEverythingInIt()
    {
        var directory = InRoot("folder");
        FileSystem.CreateDirectory(Path.Combine(directory, "nested"));
        await FileSystem.WriteAllTextAsync(Path.Combine(directory, "nested", "note.txt"), Original, Token);

        FileSystem.DeleteDirectory(directory, recursive: true);

        Assert.False(FileSystem.DirectoryExists(directory));
        Assert.False(FileSystem.FileExists(Path.Combine(directory, "nested", "note.txt")));
    }

    [Fact]
    public void DeletingAMissingDirectoryThrowsDirectoryNotFound()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.DeleteDirectory(InRoot("missing"), recursive: true));
    }

    [Fact]
    public async Task MovingOntoAnExistingFileWithoutOverwriteThrowsIOExceptionAndKeepsBoth()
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
    public async Task CopyingOntoAnExistingFileWithoutOverwriteThrowsIOException()
    {
        var (source, destination) = await TwoFiles();

        Assert.ThrowsAny<IOException>(() => FileSystem.CopyFile(source, destination, overwrite: false));
        Assert.Equal(Replacement, await FileSystem.ReadAllTextAsync(destination, Token));
    }

    [Fact]
    public async Task FilesAreListedSortedAsFullPathsMatchingThePattern()
    {
        foreach (var name in new[] { "b.txt", "a.txt", "c.md" })
        {
            await FileSystem.WriteAllTextAsync(InRoot(name), Original, Token);
        }

        FileSystem.CreateDirectory(InRoot("d.txt.folder"));

        Assert.Equal([InRoot("a.txt"), InRoot("b.txt")], FileSystem.GetFiles(_subject.Root, "*.txt", recursive: false));
    }

    [Fact]
    public async Task ARecursiveListingIncludesNestedFiles()
    {
        FileSystem.CreateDirectory(InRoot("nested"));
        await FileSystem.WriteAllTextAsync(InRoot("top.txt"), Original, Token);
        await FileSystem.WriteAllTextAsync(InRoot("nested", "deep.txt"), Original, Token);

        Assert.Equal([InRoot("top.txt")], FileSystem.GetFiles(_subject.Root, "*", recursive: false));
        Assert.Equal(
            [InRoot("nested", "deep.txt"), InRoot("top.txt")],
            FileSystem.GetFiles(_subject.Root, "*", recursive: true));
    }

    [Fact]
    public async Task DirectoriesAreListedWithoutFiles()
    {
        FileSystem.CreateDirectory(InRoot("beta", "inner"));
        FileSystem.CreateDirectory(InRoot("alpha"));
        await FileSystem.WriteAllTextAsync(InRoot("note.txt"), Original, Token);

        Assert.Equal([InRoot("alpha"), InRoot("beta")], FileSystem.GetDirectories(_subject.Root, "*", recursive: false));
        Assert.Equal(
            [InRoot("alpha"), InRoot("beta"), InRoot("beta", "inner")],
            FileSystem.GetDirectories(_subject.Root, "*", recursive: true));
    }

    [Fact]
    public void ListingAMissingDirectoryThrowsDirectoryNotFound()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FileSystem.GetFiles(InRoot("missing"), "*", recursive: false));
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

public sealed class PhysicalDirectoryTests : DirectoryContract<PhysicalSubject>;

public sealed class InMemoryDirectoryTests : DirectoryContract<InMemorySubject>;

using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class InMemoryFileSystemTests
{
    private const string Content = "content";
    private static readonly DateTimeOffset WrittenAt = new(2026, 12, 3, 9, 30, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Root => new InMemoryFileSystemOptions().CurrentDirectory;

    [Fact]
    public async Task PathsAreCaseSensitiveByDefault()
    {
        var fileSystem = new InMemoryFileSystem(new FixedTimeProvider(WrittenAt));

        await fileSystem.Files.WriteTextAsync(Path.Combine(Root, "Note.txt"), Content, Token);

        Assert.False(fileSystem.Files.Exists(Path.Combine(Root, "note.txt")));
    }

    [Fact]
    public async Task IgnoringCaseMakesPathsThatDifferOnlyInCaseTheSame()
    {
        var fileSystem = new InMemoryFileSystem(
            new FixedTimeProvider(WrittenAt),
            new InMemoryFileSystemOptions { IgnoreCase = true });

        await fileSystem.Files.WriteTextAsync(Path.Combine(Root, "Note.txt"), Content, Token);

        Assert.Equal(Content, await fileSystem.Files.ReadTextAsync(Path.Combine(Root, "NOTE.TXT"), Token));
    }

    [Fact]
    public async Task RelativePathsResolveAgainstTheCurrentDirectory()
    {
        var current = Path.Combine(Root, "work");
        var fileSystem = new InMemoryFileSystem(
            new FixedTimeProvider(WrittenAt),
            new InMemoryFileSystemOptions { CurrentDirectory = current });
        fileSystem.Directories.Create(current);

        await fileSystem.Files.WriteTextAsync("note.txt", Content, Token);

        Assert.True(fileSystem.Files.Exists(Path.Combine(current, "note.txt")));
    }

    [Fact]
    public async Task LastWriteTimeComesFromTheInjectedClock()
    {
        var fileSystem = new InMemoryFileSystem(new FixedTimeProvider(WrittenAt));
        var path = Path.Combine(Root, "note.txt");

        await fileSystem.Files.WriteTextAsync(path, Content, Token);

        Assert.Equal(WrittenAt, fileSystem.Files.LastWriteUtc(path));
    }

    [Fact]
    public void ACurrentDirectoryThatIsNotRootedIsRejected()
    {
        var error = Assert.Throws<ArgumentException>(() => new InMemoryFileSystem(
            new FixedTimeProvider(WrittenAt),
            new InMemoryFileSystemOptions { CurrentDirectory = "relative" }));

        Assert.Contains("'relative'", error.Message, StringComparison.Ordinal);
    }
}

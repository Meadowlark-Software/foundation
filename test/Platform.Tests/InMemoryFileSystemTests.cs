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

        await fileSystem.WriteAllTextAsync(Path.Combine(Root, "Note.txt"), Content, Token);

        Assert.False(fileSystem.FileExists(Path.Combine(Root, "note.txt")));
    }

    [Fact]
    public async Task IgnoringCaseMakesPathsThatDifferOnlyInCaseTheSame()
    {
        var fileSystem = new InMemoryFileSystem(
            new FixedTimeProvider(WrittenAt),
            new InMemoryFileSystemOptions { IgnoreCase = true });

        await fileSystem.WriteAllTextAsync(Path.Combine(Root, "Note.txt"), Content, Token);

        Assert.Equal(Content, await fileSystem.ReadAllTextAsync(Path.Combine(Root, "NOTE.TXT"), Token));
    }

    [Fact]
    public async Task RelativePathsResolveAgainstTheCurrentDirectory()
    {
        var current = Path.Combine(Root, "work");
        var fileSystem = new InMemoryFileSystem(
            new FixedTimeProvider(WrittenAt),
            new InMemoryFileSystemOptions { CurrentDirectory = current });
        fileSystem.CreateDirectory(current);

        await fileSystem.WriteAllTextAsync("note.txt", Content, Token);

        Assert.True(fileSystem.FileExists(Path.Combine(current, "note.txt")));
    }

    [Fact]
    public async Task LastWriteTimeComesFromTheInjectedClock()
    {
        var fileSystem = new InMemoryFileSystem(new FixedTimeProvider(WrittenAt));
        var path = Path.Combine(Root, "note.txt");

        await fileSystem.WriteAllTextAsync(path, Content, Token);

        Assert.Equal(WrittenAt, fileSystem.GetLastWriteTime(path));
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

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class FindAncestorContainingTests : IDisposable
{
    private const string Marker = "Foundation.slnx";

    private readonly InMemorySubject _subject = new();

    public void Dispose() => _subject.Dispose();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheNearestDirectoryHoldingTheFileIsFound()
    {
        var output = Path.Combine(_subject.Root, "test", "bin", "Debug");
        _subject.FileSystem.Directories.Create(output);
        await _subject.FileSystem.Files.WriteTextAsync(Path.Combine(_subject.Root, Marker), "<Solution />", Token);

        Assert.Equal(_subject.Root, _subject.FileSystem.FindAncestorContaining(output, Marker));
    }

    [Fact]
    public async Task TheStartCountsAsADirectoryAbove()
    {
        await _subject.FileSystem.Files.WriteTextAsync(Path.Combine(_subject.Root, Marker), "<Solution />", Token);

        Assert.Equal(_subject.Root, _subject.FileSystem.FindAncestorContaining(_subject.Root, Marker));
    }

    [Fact]
    public void NoDirectoryHoldingTheFileIsNull() =>
        Assert.Null(_subject.FileSystem.FindAncestorContaining(_subject.Root, Marker));
}

using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class RepositoryRootTests
{
    private static readonly PhysicalFileSystem FileSystem = new();

    [Fact]
    public void TheRootIsTheFolderAboveTheTestThatHoldsTheCentralPackageVersions()
    {
        Assert.True(FileSystem.Files.Exists(Path.Combine(RepositoryRoot.Path, RepositoryRoot.Marker)));
        Assert.StartsWith(RepositoryRoot.Path, AppContext.BaseDirectory, StringComparison.Ordinal);
        Assert.Equal(Path.Combine(RepositoryRoot.Path, "src", "Platform"), RepositoryRoot.Combine("src", "Platform"));
    }

    [Fact]
    public void AnotherMarkerFindsTheFolderThatHoldsIt() =>
        Assert.Equal(RepositoryRoot.Path, RepositoryRoot.Containing("Foundation.slnx"));

    [Fact]
    public void AMarkerNoFolderHoldsIsAnError() =>
        Assert.Throws<InvalidOperationException>(() => RepositoryRoot.Containing("no-folder-holds-this.marker"));
}

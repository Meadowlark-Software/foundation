using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class RepositoryArchitectureTests
{
    private const string SolutionFile = "Starling.slnx";

    private static readonly PhysicalFileSystem FileSystem = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public Task ProjectReferencesFollowTheDependencyTable() => ArchitectureAssert.PassesAsync(
        new DependencyTableCheck(FileSystem, RepositoryRoot(), "AGENTS.md", []), Token);

    [Fact]
    public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
        new SolutionCheck(FileSystem, RepositoryRoot(), SolutionFile, []), Token);

    // Contracts are data shared by every layer of a slice, so they depend on nothing. A slice's contracts project is the
    // one its services project is named after, so a new slice is checked without being listed.
    [Fact]
    public Task ContractsStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(FileSystem, RepositoryRoot(), SliceContracts()), Token);

    private static string[] SliceContracts() =>
    [
        .. FileSystem.GetFiles(Path.Combine(RepositoryRoot(), "src"), "*.Services.csproj", recursive: true)
            .Select(path => Path.GetFileNameWithoutExtension(path)[..^".Services".Length]),
    ];

    internal static string RepositoryRoot() =>
        FileSystem.FindAncestorContaining(AppContext.BaseDirectory, SolutionFile)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}.");
}

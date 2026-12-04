using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Architecture.Xunit;
using Meadowlark.Foundation.Platform;

namespace Meadowlark.Starling.Architecture.Tests;

/// <summary>Holds the repository to the dependency table in AGENTS.md and to its solution.</summary>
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

    // Contracts are data shared by every layer of a slice, so they depend on nothing.
    [Fact]
    public Task ContractsStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(FileSystem, RepositoryRoot(), ["Notes"]), Token);

    internal static string RepositoryRoot() =>
        FileSystem.FindAncestorContaining(AppContext.BaseDirectory, SolutionFile)
        ?? throw new InvalidOperationException($"No directory above '{AppContext.BaseDirectory}' contains {SolutionFile}.");
}

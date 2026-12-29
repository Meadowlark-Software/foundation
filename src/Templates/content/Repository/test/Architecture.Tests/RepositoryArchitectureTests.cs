using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class RepositoryArchitectureTests
{
    private const string SolutionFile = "Starling.slnx";

    private static readonly PhysicalFileSystem FileSystem = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public Task ProjectReferencesFollowTheDependencyTable() => ArchitectureAssert.PassesAsync(
        new DependencyTableCheck(RepositoryRoot.Path, "AGENTS.md"), Token);

    [Fact]
    public Task EveryProjectIsInTheSolution() => ArchitectureAssert.PassesAsync(
        new SolutionCheck(RepositoryRoot.Path, SolutionFile), Token);

    [Fact]
    public Task NoCommittedFileHoldsASecret() => ArchitectureAssert.PassesAsync(
        new CommittedSecretsCheck(RepositoryRoot.Path), Token);

    // Contracts are data shared by every layer of a slice, so they depend on nothing. The contracts projects are found from
    // the names of the services projects, so a new slice is checked without being listed.
    [Fact]
    public Task ContractsStandAlone() => ArchitectureAssert.PassesAsync(
        new PackageFreeCheck(RepositoryRoot.Path, SliceContracts()), Token);

    private static string[] SliceContracts() =>
    [
        .. FileSystem.Directories.EnumerateFilesRecursively(Path.Combine(RepositoryRoot.Path, "src"), "*.Services.csproj")
            .Select(path => Path.GetFileNameWithoutExtension(path)[..^".Services".Length]),
    ];
}

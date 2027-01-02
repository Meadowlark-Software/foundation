using Meadowlark.Foundation.Architecture;
using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Starling.Architecture.Tests;

public sealed class RepositoryArchitectureTests
{
    private const string SolutionFile = "Starling.slnx";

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
}

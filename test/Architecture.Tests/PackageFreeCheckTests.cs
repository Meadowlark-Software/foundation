namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class PackageFreeCheckTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AProjectWithOnlyProjectReferencesPasses()
    {
        var repository = await new InMemoryRepository().WithFileAsync(
            "src/Shared/Shared.csproj", """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><ProjectReference Include="../Core/Core.csproj" /></ItemGroup></Project>""");

        var result = await RunAsync(repository);

        Assert.True(result.Passed);
        Assert.Equal(["Shared"], result.Inspected);
    }

    [Theory]
    [InlineData("""<PackageReference Include="Newtonsoft.Json" />""", "the package Newtonsoft.Json")]
    [InlineData("""<FrameworkReference Include="Microsoft.AspNetCore.App" />""", "the framework Microsoft.AspNetCore.App")]
    public async Task APackageOrFrameworkIsAViolation(string reference, string named)
    {
        var repository = await new InMemoryRepository().WithFileAsync(
            "src/Shared/Shared.csproj", $"""<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>{reference}</ItemGroup></Project>""");

        var result = await RunAsync(repository);

        Assert.Contains(named, Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProjectThatDoesNotExistIsAViolation()
    {
        var repository = await new InMemoryRepository().WithFileAsync("src/Core/Core.csproj", """<Project Sdk="Microsoft.NET.Sdk" />""");

        var result = await RunAsync(repository);

        Assert.Equal("Shared", Assert.Single(result.Violations).Subject);
    }

    private static Task<CheckResult> RunAsync(InMemoryRepository repository) =>
        new PackageFreeCheck(repository.FileSystem, repository.Root, ["Shared"]).RunAsync(Token);
}

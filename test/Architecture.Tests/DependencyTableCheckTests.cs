namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class DependencyTableCheckTests
{
    private const string Instructions = """
        # Sample

        ## Dependencies

        | Project | May reference |
        | --- | --- |
        | `Core` | No project; the `Some.Package` package |
        | `Web` | `Core` |

        ## Next section
        """;

    private const string NoTable = """
        # Sample

        Nothing about dependencies here.
        """;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReferencesTheTableAllowsPass()
    {
        var repository = await RepositoryAsync(Instructions, ("Web", ["Core"]));

        var result = await RunAsync(repository);

        Assert.True(result.Passed);
        Assert.Equal(["Core", "Web"], result.Inspected);
    }

    [Fact]
    public async Task AReferenceTheTableDoesNotAllowIsAViolation()
    {
        var repository = await RepositoryAsync(Instructions, ("Core", ["Web"]));

        var result = await RunAsync(repository);

        Assert.Equal("references Web, but the table allows no project", Assert.Single(result.Violations).Message);
    }

    [Fact]
    public async Task AProjectMissingFromTheTableIsAViolation()
    {
        var repository = await RepositoryAsync(Instructions, ("Tools", []));

        var result = await RunAsync(repository);

        Assert.Equal("Tools", Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task ARowForAProjectThatDoesNotExistIsAViolation()
    {
        var repository = await new InMemoryRepository().WithFileAsync("AGENTS.md", Instructions);
        await repository.WithFileAsync("src/Core/Core.csproj", Project([]));

        var result = await RunAsync(repository);

        Assert.Equal("Web", Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task InstructionsWithoutTheTableAreAViolation()
    {
        var repository = await RepositoryAsync(NoTable);

        var result = await RunAsync(repository);

        Assert.Contains("no table under a 'Dependencies' heading", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    private static async Task<InMemoryRepository> RepositoryAsync(string instructions, params (string Name, string[] References)[] extra)
    {
        var repository = await new InMemoryRepository().WithFileAsync("AGENTS.md", instructions);
        await repository.WithFileAsync("src/Core/Core.csproj", Project([]));
        await repository.WithFileAsync("src/Web/Web.csproj", Project(["Core"]));
        foreach (var (name, references) in extra)
        {
            await repository.WithFileAsync($"src/{name}/{name}.csproj", Project(references));
        }

        return repository;
    }

    private static string Project(string[] references) =>
        $"""<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>{string.Concat(references.Select(r => $"""<ProjectReference Include="../{r}/{r}.csproj" />"""))}</ItemGroup></Project>""";

    private static Task<CheckResult> RunAsync(InMemoryRepository repository) =>
        new DependencyTableCheck(repository.FileSystem, repository.Root, "AGENTS.md", []).RunAsync(Token);
}

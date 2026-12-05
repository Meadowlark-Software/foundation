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

    private const string PatternInstructions = """
        ## Dependencies

        | Project | May reference |
        | --- | --- |
        | `Shared` | No project |
        | `X` (contracts) | `Shared` |
        | `X.Services` | any slice's `X`, `Shared` |
        | `X.Persistence` | its own `X` and `X.Services`, `Shared` |
        | `*.Host` | `Registration*` |
        | `Registration*` | `*` |
        """;

    private static readonly (string Name, string[] References)[] SliceProjects =
    [
        ("Shared", []),
        ("Orders", ["Shared"]),
        ("Orders.Services", ["Orders", "Invoices", "Shared"]),
        ("Orders.Persistence", ["Orders", "Orders.Services", "Shared"]),
        ("Invoices", []),
        ("Invoices.Services", ["Invoices"]),
        ("Invoices.Persistence", ["Invoices.Services"]),
        ("Web.Host", ["Registration.Web"]),
        ("Registration.Web", ["Orders.Persistence", "Invoices.Persistence", "Shared"]),
    ];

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

    [Fact]
    public async Task PatternRowsCoverEveryProjectTheyMatch()
    {
        var result = await RunAsync(await PatternRepositoryAsync(PatternInstructions));

        Assert.True(result.Passed, string.Join("; ", result.Violations.Select(violation => $"{violation.Subject} {violation.Message}")));
        Assert.Equal(SliceProjects.Length, result.Inspected.Count);
    }

    [Fact]
    public async Task ItsOwnSliceMeansTheSameSliceAsTheRow()
    {
        var result = await RunAsync(await PatternRepositoryAsync(PatternInstructions, ("Invoices.Persistence", ["Orders.Services"])));

        var violation = Assert.Single(result.Violations);
        Assert.Equal("Invoices.Persistence", violation.Subject);
        Assert.Equal("references Orders.Services, but the table allows Invoices, Invoices.Services, Shared", violation.Message);
    }

    [Fact]
    public async Task TheSlicePlaceholderAloneMatchesOnlySlices()
    {
        var result = await RunAsync(await PatternRepositoryAsync(PatternInstructions, ("Tools", [])));

        var violation = Assert.Single(result.Violations);
        Assert.Equal("Tools", violation.Subject);
        Assert.Contains("is not in the dependency table", violation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowNamingAProjectExactlyWinsOverAPattern()
    {
        var instructions = PatternInstructions + "\n| `Orders.Services` | `Orders`, `Shared` |";

        var result = await RunAsync(await PatternRepositoryAsync(instructions));

        var violation = Assert.Single(result.Violations);
        Assert.Equal("Orders.Services", violation.Subject);
        Assert.Equal("references Invoices, but the table allows Orders, Shared", violation.Message);
    }

    [Fact]
    public async Task APatternThatMatchesNoProjectIsAViolation()
    {
        var instructions = PatternInstructions + "\n| `X.WebApi` | its own `X` |";

        var result = await RunAsync(await PatternRepositoryAsync(instructions));

        Assert.Equal("X.WebApi", Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task AWildcardInACellAllowsOnlyTheNamesItMatches()
    {
        var result = await RunAsync(await PatternRepositoryAsync(PatternInstructions, ("Web.Host", ["Registration.Web", "Shared"])));

        Assert.Equal("references Shared, but the table allows Registration*", Assert.Single(result.Violations).Message);
    }

    private static async Task<InMemoryRepository> PatternRepositoryAsync(string instructions, params (string Name, string[] References)[] replaced)
    {
        var repository = await new InMemoryRepository().WithFileAsync("AGENTS.md", instructions);
        foreach (var (name, references) in SliceProjects.Where(project => replaced.All(r => r.Name != project.Name)).Concat(replaced))
        {
            await repository.WithFileAsync($"src/{name}/{name}.csproj", Project(references));
        }

        return repository;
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

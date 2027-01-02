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

        Assert.True(result.Passed, string.Join("; ", result.Violations));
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

    [Fact]
    public async Task ARowMayNameSeveralProjects()
    {
        var instructions = Instructions.Replace("| `Core` | No project;", "| `Core`, `Tools` | No project;", StringComparison.Ordinal);

        var result = await RunAsync(await RepositoryAsync(instructions, ("Tools", ["Web"])));

        var violation = Assert.Single(result.Violations);
        Assert.Equal("Tools", violation.Subject);
        Assert.Equal("references Web, but the table allows no project", violation.Message);
    }

    [Theory]
    [InlineData("anything")]
    [InlineData("any slice's contracts")]
    [InlineData("the `Some.Package` package")]
    public async Task AReferencesCellNamingNoProjectMustSayNone(string cell)
    {
        var instructions = Instructions.Replace("| `Web` | `Core` |", $"| `Web` | {cell} |", StringComparison.Ordinal);

        var result = await RunAsync(await RepositoryAsync(instructions));

        var problem = Assert.Single(result.Violations, violation => violation.Message.Contains("names no project", StringComparison.Ordinal));
        Assert.Equal("Web", problem.Subject);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("None; only packages")]
    [InlineData("No project and no package")]
    public async Task AReferencesCellSayingNoneAllowsNoProject(string cell)
    {
        var instructions = Instructions.Replace("| `Core` | No project; the `Some.Package` package |", $"| `Core` | {cell} |", StringComparison.Ordinal);

        var result = await RunAsync(await RepositoryAsync(instructions));

        Assert.True(result.Passed, string.Join("; ", result.Violations));
    }

    [Theory]
    [InlineData("""<PackageReference Include="Newtonsoft.Json" />""", "the package Newtonsoft.Json")]
    [InlineData("""<FrameworkReference Include="Microsoft.AspNetCore.App" />""", "the framework Microsoft.AspNetCore.App")]
    public async Task APackageOrFrameworkInAProjectTheTableGivesNoPackageIsAViolation(string reference, string named)
    {
        var instructions = Instructions.Replace("No project; the `Some.Package` package", "No project and no package", StringComparison.Ordinal);
        var repository = await RepositoryAsync(instructions);
        await repository.WithFileAsync("src/Core/Core.csproj", ProjectWith(reference));

        var result = await RunAsync(repository);

        Assert.Equal($"src/Core/Core.csproj: references {named}, but the table allows no package", Assert.Single(result.Violations).ToString());
    }

    [Fact]
    public async Task APackageInAProjectWhoseRowDoesNotForbidPackagesPasses()
    {
        var repository = await RepositoryAsync(Instructions);
        await repository.WithFileAsync("src/Core/Core.csproj", ProjectWith("""<PackageReference Include="Another.Package" />"""));

        Assert.True((await RunAsync(repository)).Passed);
    }

    [Fact]
    public async Task APatternRowThatSaysNoPackageHoldsEverySliceAndAnyRowThatAddsToIt()
    {
        var instructions = PatternInstructions.Replace("| `X` (contracts) | `Shared` |", "| `X` (contracts) | `Shared`; no package |", StringComparison.Ordinal)
            + "\n| `Invoices` | also `Registration.Web` |";
        var repository = await PatternRepositoryAsync(instructions);
        foreach (var slice in new[] { "Orders", "Invoices" })
        {
            await repository.WithFileAsync($"src/{slice}/{slice}.csproj", ProjectWith("""<PackageReference Include="Some.Package" />"""));
        }

        var result = await RunAsync(repository);

        Assert.Equal(["Invoices", "Orders"], result.Violations.Select(violation => violation.Subject));
    }

    [Fact]
    public async Task ASliceRowAllowingAProjectItAlsoCoversIsAViolation()
    {
        var instructions = PatternInstructions.Replace(
            "| `X.Services` | any slice's `X`, `Shared` |",
            "| `X.Services` | any slice's `X`, `Shared`; `Orders.Services` also `Invoices.Services` |",
            StringComparison.Ordinal);

        var result = await RunAsync(await PatternRepositoryAsync(instructions));

        Assert.All(result.Violations, violation => Assert.Equal("X.Services", violation.Subject));
        Assert.Equal(
            ["allows Orders.Services in AGENTS.md", "allows Invoices.Services in AGENTS.md"],
            result.Violations.Select(violation => violation.Message.Split(',')[0]));
    }

    [Fact]
    public async Task AWildcardRowMayAllowAProjectItAlsoCovers()
    {
        var instructions = PatternInstructions.Replace("| `Shared` | No project |\n", string.Empty, StringComparison.Ordinal)
            + "\n| `*` (the rest) | `Shared` |";

        var result = await RunAsync(await PatternRepositoryAsync(instructions));

        Assert.True(result.Passed, string.Join("; ", result.Violations));
    }

    [Fact]
    public async Task ARowStartingWithAlsoAddsToItsPatternRow()
    {
        var instructions = PatternInstructions + "\n| `Invoices.Services` | also `Shared` |";

        var result = await RunAsync(await PatternRepositoryAsync(instructions, ("Invoices.Services", ["Invoices", "Orders", "Shared"])));

        Assert.True(result.Passed, string.Join("; ", result.Violations));
    }

    [Fact]
    public async Task ARowStartingWithAlsoStillLimitsItsProject()
    {
        var instructions = PatternInstructions + "\n| `Invoices.Persistence` | also `Orders.Services` |";

        var result = await RunAsync(await PatternRepositoryAsync(instructions, ("Invoices.Persistence", ["Invoices.Services", "Orders.Services", "Orders.Persistence"])));

        var violation = Assert.Single(result.Violations);
        Assert.Equal("references Orders.Persistence, but the table allows Invoices, Invoices.Services, Shared, Orders.Services", violation.Message);
    }

    [Fact]
    public async Task ARowStartingWithAlsoNeedsAPatternRowToAddTo()
    {
        var instructions = Instructions.Replace("| `Web` | `Core` |", "| `Web` | also `Core` |", StringComparison.Ordinal);

        var result = await RunAsync(await RepositoryAsync(instructions));

        Assert.Contains("no pattern row matches it", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APatternRowCannotStartWithAlso()
    {
        var instructions = PatternInstructions.Replace("| `*.Host` | `Registration*` |", "| `*.Host` | also `Registration*` |", StringComparison.Ordinal);

        var result = await RunAsync(await PatternRepositoryAsync(instructions));

        Assert.Contains("which only a row naming one project may do", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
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

    private static string ProjectWith(string reference) => $"""<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>{reference}</ItemGroup></Project>""";

    private static Task<CheckResult> RunAsync(InMemoryRepository repository) =>
        new DependencyTableCheck(repository.Root, "AGENTS.md", fileSystem: repository.FileSystem).RunAsync(Token);
}

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class SolutionCheckTests
{
    private const string SolutionFile = "Sample.slnx";
    private const string Core = "src/Core/Core.csproj";
    private const string Tools = "tools/Tools/Tools.csproj";
    private const string EmptyProject = """<Project Sdk="Microsoft.NET.Sdk" />""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryProjectListedPasses()
    {
        var repository = await RepositoryAsync([Core], Core);
        await repository.WithFileAsync("src/Core/bin/Debug/Copy.csproj", EmptyProject);

        var result = await RunAsync(repository, []);

        Assert.True(result.Passed);
        Assert.Equal([Core], result.Inspected);
    }

    [Fact]
    public async Task AProjectInAFolderWhoseNameStartsWithADotIsNotThisRepositorys()
    {
        var repository = await RepositoryAsync([Core], Core);
        await repository.WithFileAsync(".claude/worktrees/busy/src/Core/Core.csproj", EmptyProject);

        var result = await RunAsync(repository, []);

        Assert.True(result.Passed);
        Assert.Equal([Core], result.Inspected);
    }

    [Fact]
    public async Task ATemplatesProjectsBelongToTheRepositoriesItCreatesNotThisOne()
    {
        var repository = await RepositoryAsync([Core], Core);
        await repository.WithFileAsync("src/Templates/content/Shop/.template.config/template.json", "{}");
        await repository.WithFileAsync("src/Templates/content/Shop/src/Orders/Orders.csproj", EmptyProject);
        await repository.WithFileAsync("src/Templates/content/Notes.csproj", EmptyProject);

        var result = await RunAsync(repository, []);

        Assert.Equal("src/Templates/content/Notes.csproj", Assert.Single(result.Violations).Subject);
        Assert.Equal([Core, "src/Templates/content/Notes.csproj"], result.Inspected);
    }

    [Fact]
    public async Task AProjectTheSolutionLeavesOutIsAViolation()
    {
        var repository = await RepositoryAsync([Core], Core, Tools);

        var result = await RunAsync(repository, []);

        Assert.Equal(Tools, Assert.Single(result.Violations).Subject);
    }

    [Fact]
    public async Task AViolationNamesTheProjectOnceBeforeItsMessage()
    {
        var repository = await RepositoryAsync([Core], Core, Tools);

        var result = await RunAsync(repository, []);

        Assert.Equal($"{Tools}: is not in {SolutionFile}, so building and testing the solution skips it", Assert.Single(result.Violations).ToString());
    }

    [Fact]
    public async Task AListedProjectThatDoesNotExistIsAViolation()
    {
        var repository = await RepositoryAsync([Core, Tools], Core);

        var result = await RunAsync(repository, []);

        Assert.Contains("no such project exists", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnExceptionThatIsInTheSolutionAfterAllIsAViolation()
    {
        var repository = await RepositoryAsync([Core], Core);

        var result = await RunAsync(repository, [Core]);

        Assert.Contains("no longer breaks the rule", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    private static async Task<InMemoryRepository> RepositoryAsync(string[] listed, params string[] projects)
    {
        var entries = string.Concat(listed.Select(path => $"""<Project Path="{path}" />"""));
        var repository = await new InMemoryRepository().WithFileAsync(SolutionFile, $"<Solution><Folder Name=\"/src/\">{entries}</Folder></Solution>");
        foreach (var project in projects)
        {
            await repository.WithFileAsync(project, EmptyProject);
        }

        return repository;
    }

    private static Task<CheckResult> RunAsync(InMemoryRepository repository, string[] exceptions) =>
        new SolutionCheck(repository.FileSystem, repository.Root, SolutionFile, exceptions).RunAsync(Token);
}

using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class MigrationCheckTests
{
    // The test assembly stands in for a persistence project: Meadowlark.Foundation. + Architecture.Tests is its name.
    private const string Prefix = "Meadowlark.Foundation.";
    private const string Project = "src/Architecture.Tests/Architecture.Tests.csproj";
    private const string Suffix = ".Tests";
    private const string Csproj = """<Project Sdk="Microsoft.NET.Sdk" />""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AJobThatMigratesEveryContextPasses()
    {
        var result = await RunAsync([typeof(OrdersContext), typeof(InvoicesContext)]);

        Assert.True(result.Passed);
        Assert.Equal([typeof(InvoicesContext).FullName!, typeof(OrdersContext).FullName!], result.Inspected);
    }

    [Fact]
    public async Task AContextTheJobLeavesOutIsAViolation()
    {
        var result = await RunAsync([typeof(OrdersContext)]);

        var violation = Assert.Single(result.Violations);
        Assert.Equal(typeof(InvoicesContext).FullName, violation.Subject);
        Assert.Contains("the migration job does not migrate it", violation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AContextTheJobMigratesFromNoPersistenceProjectIsAViolation()
    {
        var result = await RunAsync([typeof(OrdersContext), typeof(InvoicesContext), typeof(string)]);

        Assert.Contains("is in no persistence project", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APersistenceProjectWhoseAssemblyDoesNotLoadIsAViolation()
    {
        var repository = await new InMemoryRepository().WithFileAsync("src/Orders.Persistence/Orders.Persistence.csproj", Csproj);

        var result = await new MigrationCheck(repository.FileSystem, repository.Root, "Nowhere.", []).RunAsync(Token);

        Assert.False(result.Passed);
        Assert.Contains("its assembly Nowhere.Orders.Persistence did not load", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    private static async Task<CheckResult> RunAsync(IReadOnlyCollection<Type> migrated)
    {
        var repository = await new InMemoryRepository().WithFileAsync(Project, Csproj);
        return await new MigrationCheck(repository.FileSystem, repository.Root, Prefix, migrated, Suffix).RunAsync(Token);
    }

    private sealed class OrdersContext : DbContext;

    private sealed class InvoicesContext : DbContext;

    private abstract class SharedContext : DbContext;
}

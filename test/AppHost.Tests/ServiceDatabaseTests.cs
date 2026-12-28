using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ServiceDatabaseTests
{
    private const string Service = "orders";
    private const string HyphenatedService = "order-lines";

    [Fact]
    public void TheResourcesAreNamedAfterTheService()
    {
        var builder = Model.CreateBuilder();

        var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);

        Assert.Equal("orders-postgres", database.Server.Resource.Name);
        Assert.Equal("orders-db", database.Database.Resource.Name);
        Assert.Equal("orders", database.Database.Resource.DatabaseName);
        Assert.Equal("orders-migrations", database.Migrations.Resource.Name);
        Assert.Equal("orders-db-app-password", database.ApplicationRolePassword.Resource.Name);
        Assert.Equal("orders_app", database.ApplicationRole);
        Assert.Subset(
            builder.Resources.Select(resource => resource.Name).ToHashSet(StringComparer.Ordinal),
            new HashSet<string>(["orders-db-app-password", "orders-postgres", "orders-db", "orders-migrations"], StringComparer.Ordinal));
    }

    [Fact]
    public void TheDefaultRoleWritesEachHyphenOfTheServiceAsAnUnderscore()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(HyphenatedService, Model.MigrationsProject);

        Assert.Equal("order_lines_app", database.ApplicationRole);
    }

    [Fact]
    public void TheRolePasswordIsAGeneratedSecretKeptBetweenRuns()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        // The default that persists the password hides the generated one that it wraps, and reading the value would
        // write it to the user secrets of whoever runs the tests.
        var password = database.ApplicationRolePassword.Resource;
        Assert.True(password.Secret);
        Assert.Equal("UserSecretsParameterDefault", password.Default?.GetType().Name);
    }

    [Fact]
    public void TheServerKeepsItsDataInAVolumeByDefault()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        Assert.Contains(
            database.Server.Resource.Annotations.OfType<ContainerMountAnnotation>(),
            mount => mount.Type == ContainerMountType.Volume && mount.Target == "/var/lib/postgresql");
    }

    [Fact]
    public void TheServerHasNoVolumeWhenTheOptionsTurnItOff()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject, new ServiceDatabaseOptions { DataVolume = false });

        Assert.DoesNotContain(database.Server.Resource.Annotations.OfType<ContainerMountAnnotation>(), mount => mount.Type == ContainerMountType.Volume);
    }

    [Fact]
    public async Task TheMigrationJobSignsInAsTheAdministratorAndIsGivenTheRole()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        var environment = await Model.EnvironmentAsync(database.Migrations.Resource);

        Assert.Equal("{orders-db.connectionString}", environment["ConnectionStrings__orders-db"]);
        Assert.Equal("orders_app", environment["Persistence__ApplicationRole__Name"]);
        Assert.Equal("{orders-db-app-password.value}", environment["Persistence__ApplicationRole__Password"]);
    }

    [Fact]
    public void TheMigrationJobWaitsForTheDatabase()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        // Aspire also adds a wait for the database's server.
        var waits = Model.Waits(database.Migrations.Resource);
        Assert.Contains(waits, wait => wait.Resource == database.Database.Resource && wait.WaitType == WaitType.WaitUntilHealthy);
        Assert.DoesNotContain(waits, wait => wait.WaitType == WaitType.WaitForCompletion);
    }

    [Fact]
    public void TheMigrationJobIsTheProjectGiven()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        Assert.EndsWith(
            Path.Combine("Persistence.Migrations.Host", "Persistence.Migrations.Host.csproj"),
            database.Migrations.Resource.Annotations.OfType<IProjectMetadata>().Single().ProjectPath,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task AServiceSignsInAsTheApplicationRoleNeverAsTheAdministrator()
    {
        var builder = Model.CreateBuilder();
        var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);

        var api = builder.AddDotnetProject("orders-api", Model.ApiProject).WithServiceDatabase(database);

        var environment = await Model.EnvironmentAsync(api.Resource);
        Assert.Equal(
            "Host={orders-postgres.bindings.tcp.host};Port={orders-postgres.bindings.tcp.port};Database=orders;Username=orders_app;Password={orders-db-app-password.value}",
            environment["ConnectionStrings__orders-db"]);
        Assert.DoesNotContain(environment.Values, value => value.Contains("orders-db.connectionString", StringComparison.Ordinal));
    }

    [Fact]
    public void AServiceStartsOnceTheDatabaseIsUpAndTheMigrationJobHasFinished()
    {
        var builder = Model.CreateBuilder();
        var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);

        var api = builder.AddDotnetProject("orders-api", Model.ApiProject).WithServiceDatabase(database);

        var waits = Model.Waits(api.Resource);
        Assert.Contains(waits, wait => wait.Resource == database.Database.Resource && wait.WaitType == WaitType.WaitUntilHealthy);
        Assert.Contains(
            waits,
            wait => wait.Resource == database.Migrations.Resource && wait.WaitType == WaitType.WaitForCompletion && wait.ExitCode == 0);
    }

    [Fact]
    public void TheOptionsNameTheRole()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject, new ServiceDatabaseOptions { ApplicationRole = "orders_api" });

        Assert.Equal("orders_api", database.ApplicationRole);
        Assert.Contains("Username=orders_api;", database.ApplicationConnectionString.ValueExpression, StringComparison.Ordinal);
    }

    [Fact]
    public void TheServerCanBeChangedThroughItsBuilder()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        database.Server.WithImageTag("17.6");

        Assert.Equal("17.6", TagOf(database.Server));
    }

    // Aspire's own tag decided the version, so an update of Aspire could move a server to a major version that cannot open
    // its volume.
    [Fact]
    public void TheServerRunsTheVersionOfPostgres18ThatThisPackageNames()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        Assert.Equal(ServiceDatabaseBuilderExtensions.PostgresTag, TagOf(database.Server));
        Assert.StartsWith("18.", TagOf(database.Server), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/Templates/content/Slice/test/Notes.Tests/PostgresServer.cs")]
    [InlineData("test/Persistence.Postgres.Tests/PostgresServer.cs")]
    public async Task TestsRunOnThePostgresVersionTheServerRuns(string fixture)
    {
        var source = await FileSystem.Files.ReadTextAsync(Path.Combine(RepositoryRoot, fixture), Token);

        Assert.Contains($"\"postgres:{ServiceDatabaseBuilderExtensions.PostgresTag}\"", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Orders")]
    [InlineData("1orders")]
    [InlineData("orders_db")]
    [InlineData("orders;db")]
    public void AServiceNameOtherThanLowercaseLettersDigitsAndHyphensIsRefused(string name)
    {
        var refusal = Assert.Throws<ArgumentException>(() => Model.CreateBuilder().AddServiceDatabase(name, Model.MigrationsProject));

        Assert.Contains($"'{name}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("expected lowercase letters, digits, and hyphens", refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("orders-app")]
    [InlineData("Orders_app")]
    [InlineData("orders;Password=x")]
    public void ARoleOtherThanLowercaseLettersDigitsAndUnderscoresIsRefused(string role)
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject, new ServiceDatabaseOptions { ApplicationRole = role }));

        Assert.Contains($"'{role}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("expected lowercase letters, digits, and underscores", refusal.Message, StringComparison.Ordinal);
    }

    private static string? TagOf(IResourceBuilder<PostgresServerResource> server) =>
        server.Resource.Annotations.OfType<ContainerImageAnnotation>().Single().Tag;
}

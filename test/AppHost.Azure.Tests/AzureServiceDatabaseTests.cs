using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.Tests;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

/// <summary>The model <c>AddAzureServiceDatabase</c> builds, and what Aspire's Container Apps publisher writes from it.</summary>
public sealed class AzureServiceDatabaseTests
{
    private const string Service = "orders";
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string MigrationsBicep = "orders-migrations/orders-migrations.bicep";
    private const string ApiBicep = $"{Api}/{Api}.bicep";
    private const string ServerBicep = "orders-postgres/orders-postgres.bicep";
    private const string ApiVaultRolesBicep = "orders-api-roles-orders-postgres-kv/orders-api-roles-orders-postgres-kv.bicep";
    private const string MigrationsVaultRolesBicep = "orders-migrations-roles-orders-postgres-kv/orders-migrations-roles-orders-postgres-kv.bicep";

    [Fact]
    public async Task RunHereItMakesWhatAddServiceDatabaseMakes()
    {
        var azure = Model.CreateBuilder();
        var database = azure.AddAzureServiceDatabase(Service, Model.MigrationsProject);
        var azureApi = azure.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);
        var local = Model.CreateBuilder();
        var localApi = local.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(local.AddServiceDatabase(Service, Model.MigrationsProject));

        Assert.NotNull(database.Local);
        Assert.Null(database.Server);
        Assert.Null(database.Vault);
        Assert.Equal(Shape(local), Shape(azure));
        Assert.Equal(await Model.EnvironmentAsync(localApi.Resource), await Model.EnvironmentAsync(azureApi.Resource));
        Assert.Equal(
            await Model.EnvironmentAsync(local.Resources.Single(resource => resource.Name == "orders-migrations")),
            await Model.EnvironmentAsync(database.Migrations.Resource));
        Assert.Same(database.Local.Database.Resource, database.Database.Resource);
    }

    [Fact]
    public void PublishedItAddsTheFlexibleServerItsVaultTheDatabaseAndTheMigrationJob()
    {
        var builder = Model.CreatePublishBuilder();

        var database = builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);

        Assert.Null(database.Local);
        Assert.NotNull(database.Server);
        Assert.NotNull(database.Vault);
        Assert.Equal("orders-postgres", database.Server.Resource.Name);
        Assert.Equal("orders-postgres-kv", database.Vault.Resource.Name);
        Assert.Equal("orders-db", database.Database.Resource.Name);
        Assert.Equal("orders", Assert.IsType<AzurePostgresFlexibleServerDatabaseResource>(database.Database.Resource).DatabaseName);
        Assert.Equal("orders-migrations", database.Migrations.Resource.Name);
        Assert.Equal("orders-db-app-password", database.ApplicationRolePassword.Resource.Name);
        Assert.True(database.ApplicationRolePassword.Resource.Secret);
        Assert.Equal("orders_app", database.ApplicationRole);
        Assert.True(database.Server.Resource.UsePasswordAuthentication);
        Assert.DoesNotContain(builder.Resources, resource => resource is PostgresServerResource);
    }

    [Fact]
    public async Task PublishedTheServerSignsInWithAPasswordKeptInItsOwnVault()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
        });

        var server = Squeezed(files[ServerBicep]);
        Assert.Contains("passwordAuth:'Enabled'", server, StringComparison.Ordinal);
        Assert.Contains("activeDirectoryAuth:'Disabled'", server, StringComparison.Ordinal);
        Assert.Contains("name:orders_postgres_kv_outputs_name", server, StringComparison.Ordinal);
        Assert.Contains("name:'connectionstrings--orders-db'", server, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheMigrationJobIsAManualContainerAppsJobThatSignsInAsTheAdministratorAndKeepsTheRole()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
        });

        var job = Squeezed(files[MigrationsBicep]);
        Assert.Contains("'Microsoft.App/jobs@", job, StringComparison.Ordinal);
        Assert.Contains("triggerType:'Manual'", job, StringComparison.Ordinal);
        Assert.Contains("name:'ConnectionStrings__orders-db'secretRef:'connectionstrings--orders-db'", job, StringComparison.Ordinal);
        Assert.Contains("keyVaultUrl:orders_postgres_kv_connectionstrings__orders_db.properties.secretUri", job, StringComparison.Ordinal);
        Assert.Contains("name:'Persistence__ApplicationRole__Name'value:'orders_app'", job, StringComparison.Ordinal);
        Assert.Contains("name:'Persistence__ApplicationRole__Password'secretRef:'persistence--applicationrole--password'", job, StringComparison.Ordinal);
        Assert.Contains("KeyVaultSecretsUser", files[MigrationsVaultRolesBicep], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedAServiceSignsInAsTheApplicationRoleOverTlsAndCannotReadTheAdministratorsVault()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var database = builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);
        });

        var api = files[ApiBicep];
        Assert.Contains(
            "value: 'Host=${orders_postgres_outputs_hostname};Port=5432;Database=orders;Username=orders_app;Password=${orders_db_app_password_value};SSL Mode=Require'",
            api,
            StringComparison.Ordinal);
        Assert.DoesNotContain("keyVaultUrl", api, StringComparison.Ordinal);
        Assert.DoesNotContain("orders_postgres_password", api, StringComparison.Ordinal);

        // Aspire takes the host in the connection string as using the server, and so writes a role file for the vault; it
        // must grant nothing.
        var roles = files[ApiVaultRolesBicep];
        Assert.Contains("existing", roles, StringComparison.Ordinal);
        Assert.DoesNotContain("roleAssignments", roles, StringComparison.Ordinal);
    }

    [Fact]
    public void PublishedAServiceStartsOnceTheDatabaseIsUpAndTheMigrationJobHasFinished()
    {
        var builder = Model.CreatePublishBuilder();
        var database = builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);

        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);

        var waits = Model.Waits(api.Resource);
        Assert.Contains(waits, wait => wait.Resource == database.Database.Resource && wait.WaitType == WaitType.WaitUntilHealthy);
        Assert.Contains(
            waits,
            wait => wait.Resource == database.Migrations.Resource && wait.WaitType == WaitType.WaitForCompletion && wait.ExitCode == 0);
    }

    [Fact]
    public async Task DeployedTheMigrationJobRunsOnceItIsProvisionedAndBeforeAnyServiceIsProvisioned()
    {
        IReadOnlyList<PipelineStep> steps = [];
        await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var database = builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);
            builder.Pipeline.AddPipelineConfiguration(context =>
            {
                steps = context.Steps.ToList();
                return Task.CompletedTask;
            });
        });

        var migrate = Assert.Single(steps, step => step.Name == "migrate-orders");
        Assert.Contains("provision-orders-migrations-containerapp", migrate.DependsOnSteps);
        Assert.Contains(WellKnownPipelineSteps.Deploy, migrate.RequiredBySteps);
        Assert.Contains("migrate-orders", Assert.Single(steps, step => step.Name == "provision-orders-api-containerapp").DependsOnSteps);
    }

    [Fact]
    public void PublishedTheOptionsNameTheRole()
    {
        var database = Model.CreatePublishBuilder()
            .AddAzureServiceDatabase(Service, Model.MigrationsProject, new ServiceDatabaseOptions { ApplicationRole = "orders_api" });

        Assert.Equal("orders_api", database.ApplicationRole);
        Assert.Contains("Username=orders_api;", database.ApplicationConnectionString.ValueExpression, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "Orders")]
    [InlineData(false, "orders;db")]
    [InlineData(true, "Orders")]
    [InlineData(true, "orders_db")]
    [InlineData(true, "")]
    public void AServiceNameOtherThanLowercaseLettersDigitsAndHyphensIsRefused(bool publishing, string name)
    {
        var builder = publishing ? Model.CreatePublishBuilder() : Model.CreateBuilder();

        var refusal = Assert.Throws<ArgumentException>(() => builder.AddAzureServiceDatabase(name, Model.MigrationsProject));

        Assert.Contains($"'{name}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("expected lowercase letters, digits and hyphens", refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("orders-app")]
    [InlineData("orders;Password=x")]
    public void PublishedARoleOtherThanLowercaseLettersDigitsAndUnderscoresIsRefused(string role)
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => Model.CreatePublishBuilder().AddAzureServiceDatabase(Service, Model.MigrationsProject, new ServiceDatabaseOptions { ApplicationRole = role }));

        Assert.Contains($"'{role}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("expected lowercase letters, digits and underscores", refusal.Message, StringComparison.Ordinal);
    }

    // Each resource by its name and type, so a resource added, left out or made differently changes it.
    private static IReadOnlyList<string> Shape(IDistributedApplicationBuilder builder) =>
        [.. builder.Resources.Select(resource => $"{resource.Name}:{resource.GetType().Name}").Order(StringComparer.Ordinal)];

    // Bicep with no whitespace, so an assertion reads across lines without depending on the indentation.
    private static string Squeezed(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
}

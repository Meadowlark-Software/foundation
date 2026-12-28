using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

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

    // A service database deployed before it used AddAzureServiceDatabase, under the names its app host gave it with
    // Aspire's own calls. Its database on the server is named for the service.
    private const string ExistingService = "quartermaster";
    private const string ExistingEnvironment = "quartermaster-env";
    private static readonly AzureServiceDatabaseNames ExistingNames = new() { Server = "postgres", Vault = "postgres-vault", Migrations = "migrations" };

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
    public async Task PublishedToComposeItMakesWhatAddServiceDatabaseMakesThere()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            var database = builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
            Assert.NotNull(database.Local);
            Assert.Null(database.Server);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);
        });

        var compose = files["docker-compose.yaml"];
        Assert.Contains("orders-postgres:", compose, StringComparison.Ordinal);
        Assert.Contains("pg_isready", compose, StringComparison.Ordinal);
        Assert.Contains("POSTGRES_DB:\"orders\"", Squeezed(compose), StringComparison.Ordinal);
        Assert.DoesNotContain(files.Keys, file => file.EndsWith(".bicep", StringComparison.Ordinal));
    }

    [Fact]
    public void PublishedWithContainerAppsBesideComposeTheDatabaseGoesToAzure()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddDockerComposeEnvironment("orders-compose");
        builder.AddAzureContainerAppEnvironment(Environment);

        Assert.NotNull(builder.AddAzureServiceDatabase(Service, Model.MigrationsProject).Server);
    }

    [Fact]
    public async Task AnEnvironmentAddedAfterTheDatabaseThatWouldMoveItStopsTheStart()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => Model.PublishAsync(builder =>
        {
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
            builder.AddDockerComposeEnvironment(Environment);
        }));

        Assert.Contains("Add the environments before AddAzureServiceDatabase.", exception.Message, StringComparison.Ordinal);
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
    public async Task PublishedTheAdministratorsConnectionStringsCheckTheServersCertificateToo()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject);
        });

        var values = files[ServerBicep].Split('\n').Where(line => line.Contains("Password=", StringComparison.Ordinal)).ToList();
        Assert.Contains(values, value => value.Contains("Database=orders", StringComparison.Ordinal));
        Assert.All(values, value => Assert.EndsWith(";SSL Mode=VerifyFull'", value.TrimEnd(), StringComparison.Ordinal));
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
            "value: 'Host=${orders_postgres_outputs_hostname};Port=5432;Database=orders;Username=orders_app;Password=${orders_db_app_password_value};SSL Mode=VerifyFull'",
            api,
            StringComparison.Ordinal);
        Assert.DoesNotContain("keyVaultUrl", api, StringComparison.Ordinal);
        Assert.DoesNotContain("orders_postgres_password", api, StringComparison.Ordinal);

        // The host in the connection string makes Aspire write a role file for the vault, which must grant nothing.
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
        Assert.Contains("expected lowercase letters, digits, and hyphens", refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("orders-app")]
    [InlineData("orders;Password=x")]
    public void PublishedARoleOtherThanLowercaseLettersDigitsAndUnderscoresIsRefused(string role)
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => Model.CreatePublishBuilder().AddAzureServiceDatabase(Service, Model.MigrationsProject, new ServiceDatabaseOptions { ApplicationRole = role }));

        Assert.Contains($"'{role}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("expected lowercase letters, digits, and underscores", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedWithAnExistingDatabasesNamesTheServerVaultDatabaseAndJobKeepTheAzureNamesTheyWereDeployedWith()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(ExistingEnvironment);
            builder.AddAzureServiceDatabase(ExistingService, Model.MigrationsProject, names: ExistingNames);
        });

        // The expected lines are what an app host that uses Aspire's AddAzurePostgresFlexibleServer, AddAzureKeyVault,
        // and PublishAsAzureContainerAppJob with these names publishes.
        Assert.Contains(
            "resourcepostgres'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01'={name:take('postgres-${uniqueString(resourceGroup().id)}',63)",
            Squeezed(files["postgres/postgres.bicep"]),
            StringComparison.Ordinal);
        Assert.Contains(
            "'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01'={name:'quartermaster'parent:postgres}",
            Squeezed(files["postgres/postgres.bicep"]),
            StringComparison.Ordinal);
        Assert.Contains(
            "resourcepostgres_vault'Microsoft.KeyVault/vaults@2024-11-01'={name:take('postgresvault-${uniqueString(resourceGroup().id)}',24)",
            Squeezed(files["postgres-vault/postgres-vault.bicep"]),
            StringComparison.Ordinal);
        Assert.Contains(
            "resourcemigrations'Microsoft.App/jobs@2025-07-01'={name:'migrations'",
            Squeezed(files["migrations/migrations.bicep"]),
            StringComparison.Ordinal);

        // The administrator's login and password must keep their saved parameters: a flexible server's login cannot
        // change, and a new password would lock out the migration job until it was set manually.
        var main = Squeezed(files["main.bicep"]);
        Assert.Contains("parampostgres_usernamestring", main, StringComparison.Ordinal);
        Assert.Contains("@secure()parampostgres_passwordstring", main, StringComparison.Ordinal);
        Assert.Contains("administratorLogin:postgres_usernameadministratorLoginPassword:postgres_password", main, StringComparison.Ordinal);
        Assert.DoesNotContain(files.Keys, file => file.StartsWith("quartermaster-postgres", StringComparison.Ordinal));
        Assert.DoesNotContain(files.Keys, file => file.StartsWith("quartermaster-migrations", StringComparison.Ordinal));
    }

    [Fact]
    public void RunHereTheNamesChangeNothing()
    {
        var named = Model.CreateBuilder();
        named.AddAzureServiceDatabase(ExistingService, Model.MigrationsProject, names: ExistingNames);
        var plain = Model.CreateBuilder();
        plain.AddServiceDatabase(ExistingService, Model.MigrationsProject);

        Assert.Equal(Shape(plain), Shape(named));
    }

    // Lists each resource by name and type, so that an added, missing, or different resource changes the result.
    private static IReadOnlyList<string> Shape(IDistributedApplicationBuilder builder) =>
        [.. builder.Resources.Select(resource => $"{resource.Name}:{resource.GetType().Name}").Order(StringComparer.Ordinal)];
}

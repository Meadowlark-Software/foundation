using Aspire.Hosting;
using Aspire.Hosting.Azure;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

/// <summary>What <c>WithKeyVaultDataProtection</c> gives a service, read from the files Aspire's Container Apps publisher writes.</summary>
public sealed class KeyVaultDataProtectionTests
{
    private const string Api = "orders-api";
    private const string Worker = "orders-worker";
    private const string Vault = "orders-vault";
    private const string Environment = "orders-env";
    private const string KeyBicep = "orders-vault-dp-key/orders-vault-dp-key.bicep";
    private const string ApiBicep = $"{Api}/{Api}.bicep";
    private const string WorkerBicep = $"{Worker}/{Worker}.bicep";
    private const string ApiRolesBicep = $"{Api}-roles-{Vault}/{Api}-roles-{Vault}.bicep";
    private const string Job = "orders-migrations";
    private const string JobBicep = $"{Job}/{Job}.bicep";
    private const string JobRolesBicep = $"{Job}-roles-{Vault}/{Job}-roles-{Vault}.bicep";
    private const string VaultBicep = $"{Vault}/{Vault}.bicep";

    // Key Vault Crypto User's role definition, which Azure fixes.
    private const string CryptoUserRole = "12338af0-0e69-4776-bea7-57ae8d297424";
    private const string SecretsUserRole = "4633458b-17de-408a-b874-0445c86b69e6";

    private const string DatabaseVault = "orders-postgres-kv";
    private const string JobDatabaseVaultRolesBicep = $"{Job}-roles-{DatabaseVault}/{Job}-roles-{DatabaseVault}.bicep";
    private const string ApiDatabaseVaultRolesBicep = $"{Api}-roles-{DatabaseVault}/{Api}-roles-{DatabaseVault}.bicep";

    [Fact]
    public async Task PublishedTheServiceIsToldToUseTheVersionlessKeyAsItsOwnIdentity()
    {
        var files = await PublishAsync();

        var api = Squeezed(files[ApiBicep]);
        Assert.Contains("name:'DataProtection__Protection'value:'AzureKeyVault'", api, StringComparison.Ordinal);
        Assert.Contains("name:'DataProtection__KeyVaultKeyId'value:orders_vault_dp_key_outputs_keyuri", api, StringComparison.Ordinal);
        Assert.Contains("name:'DataProtection__ManagedIdentityClientId'value:orders_api_identity_outputs_clientid", api, StringComparison.Ordinal);
        Assert.Contains("'${orders_api_identity_outputs_id}':{}", api, StringComparison.Ordinal);
        Assert.Contains("output keyUri string = key.properties.keyUri", files[KeyBicep], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheKeyIsAnRsaKeyThatMayOnlyWrapAndUnwrap()
    {
        var files = await PublishAsync();

        var key = Squeezed(files[KeyBicep]);
        Assert.Contains("parent:vault", key, StringComparison.Ordinal);
        Assert.Contains("name:'data-protection'", key, StringComparison.Ordinal);
        Assert.Contains("kty:'RSA'", key, StringComparison.Ordinal);
        Assert.Contains("keyOps:['wrapKey','unwrapKey']", key, StringComparison.Ordinal);
        Assert.Contains("vaultName:orders_vault.outputs.name", Squeezed(files["main.bicep"]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheServicesIdentityMayUseTheVaultsKeysOnly()
    {
        var files = await PublishAsync();

        var roles = files[ApiRolesBicep];
        Assert.Contains(CryptoUserRole, roles, StringComparison.Ordinal);
        Assert.Equal(1, Occurrences(roles, "Microsoft.Authorization/roleAssignments"));
    }

    [Fact]
    public async Task ServicesGivenTheSameVaultShareOneKey()
    {
        var files = await PublishAsync();

        Assert.Single(files.Keys, file => file.EndsWith("-dp-key.bicep", StringComparison.Ordinal));
        Assert.Contains("value:orders_vault_dp_key_outputs_keyuri", Squeezed(files[WorkerBicep]), StringComparison.Ordinal);
        Assert.Contains(CryptoUserRole, files[$"{Worker}-roles-{Vault}/{Worker}-roles-{Vault}.bicep"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedThePlatformsOwnDataProtectionIsTurnedOffForTheService()
    {
        // Container Apps would otherwise configure the app's data protection itself, beside the key the service is given.
        var files = await PublishAsync();

        Assert.Contains("autoConfigureDataProtection:false", Squeezed(files[ApiBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedAsAJobTheServiceIsGivenTheSameRoleAndSettings()
    {
        // The migration job stores the keys a year ahead, so it wraps them as the services unwrap them.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var vault = builder.AddAzureKeyVault(Vault);
            builder.AddDotnetProject(Job, Model.MigrationsProject).PublishAsAzureContainerAppJob().WithKeyVaultDataProtection(vault);
        });

        var job = Squeezed(files[JobBicep]);
        Assert.Contains("Microsoft.App/jobs", job, StringComparison.Ordinal);
        Assert.Contains("name:'DataProtection__Protection'value:'AzureKeyVault'", job, StringComparison.Ordinal);
        Assert.Contains("name:'DataProtection__KeyVaultKeyId'value:orders_vault_dp_key_outputs_keyuri", job, StringComparison.Ordinal);
        Assert.Contains("name:'DataProtection__ManagedIdentityClientId'value:orders_migrations_identity_outputs_clientid", job, StringComparison.Ordinal);
        Assert.Contains("'${orders_migrations_identity_outputs_id}':{}", job, StringComparison.Ordinal);
        Assert.DoesNotContain("autoConfigureDataProtection", job, StringComparison.Ordinal);
        Assert.Contains(CryptoUserRole, files[JobRolesBicep], StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheServiceDatabasesMigrationJobAndItsServiceShareTheKey()
    {
        // Called before the job is customized as well as after, as the job is decided only once the app starts.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var vault = builder.AddAzureKeyVault(Vault);
            var database = builder.AddAzureServiceDatabase("orders", Model.MigrationsProject);
            database.Migrations.WithKeyVaultDataProtection(vault);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database).WithKeyVaultDataProtection(vault);
        });

        var job = Squeezed(files[JobBicep]);
        Assert.Contains("name:'DataProtection__KeyVaultKeyId'value:orders_vault_dp_key_outputs_keyuri", job, StringComparison.Ordinal);
        Assert.Contains("name:'DataProtection__ManagedIdentityClientId'value:orders_migrations_identity_outputs_clientid", job, StringComparison.Ordinal);
        Assert.Contains(CryptoUserRole, files[JobRolesBicep], StringComparison.Ordinal);
        Assert.Contains("autoConfigureDataProtection:false", Squeezed(files[ApiBicep]), StringComparison.Ordinal);
        Assert.Single(files.Keys, file => file.EndsWith("-dp-key.bicep", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishedAServiceThatReadsASecretOfTheVaultKeepsItsRoleToReadIt()
    {
        // The Crypto User assignment replaced the Secrets User role Aspire gives a service that references the vault.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var vault = builder.AddAzureKeyVault(Vault);
            builder.AddDotnetProject(Api, Model.ApiProject)
                .WithEnvironment("Payments__ApiKey", vault.GetSecret("payments-api-key"))
                .WithKeyVaultDataProtection(vault);
        });

        var roles = files[ApiRolesBicep];
        Assert.Contains(SecretsUserRole, roles, StringComparison.Ordinal);
        Assert.Contains(CryptoUserRole, roles, StringComparison.Ordinal);
        Assert.Equal(2, Occurrences(roles, "Microsoft.Authorization/roleAssignments"));
    }

    [Fact]
    public async Task GivenTheServiceDatabasesVaultTheMigrationJobStillReadsTheAdministratorsConnectionString()
    {
        // The job lost its Secrets User role on the vault, so the deploy could not run the migrations.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var database = builder.AddAzureServiceDatabase("orders", Model.MigrationsProject);
            database.Migrations.WithKeyVaultDataProtection(database.Vault!);
        });

        var roles = files[JobDatabaseVaultRolesBicep];
        Assert.Contains(SecretsUserRole, roles, StringComparison.Ordinal);
        Assert.Contains(CryptoUserRole, roles, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenTheServiceDatabasesVaultAServiceStillCannotReadTheAdministratorsConnectionString()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var database = builder.AddAzureServiceDatabase("orders", Model.MigrationsProject);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database).WithKeyVaultDataProtection(database.Vault!);
        });

        var roles = files[ApiDatabaseVaultRolesBicep];
        Assert.Contains(CryptoUserRole, roles, StringComparison.Ordinal);
        Assert.DoesNotContain(SecretsUserRole, roles, StringComparison.Ordinal);
        Assert.Equal(1, Occurrences(roles, "Microsoft.Authorization/roleAssignments"));
    }

    [Fact]
    public async Task PublishedToComposeBesideContainerAppsTheServiceIsLeftAlone()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var containerApps = builder.AddAzureContainerAppEnvironment(Environment);
            var compose = builder.AddDockerComposeEnvironment("orders-compose");
            var vault = builder.AddAzureKeyVault(Vault);
            builder.AddDotnetProject(Api, Model.ApiProject).WithComputeEnvironment(containerApps).WithKeyVaultDataProtection(vault);
            builder.AddDotnetProject(Worker, Model.ApiProject).WithComputeEnvironment(compose).WithKeyVaultDataProtection(vault);
        });

        Assert.Contains("DataProtection__Protection", files[ApiBicep], StringComparison.Ordinal);
        Assert.Contains(ApiRolesBicep, files.Keys);
        Assert.DoesNotContain(files.Keys, file => file.StartsWith($"{Worker}-roles-", StringComparison.Ordinal));
        Assert.DoesNotContain("DataProtection__", files["orders-compose/docker-compose.yaml"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheVaultHasPurgeProtection()
    {
        // Purging the vault would lose the key, signing everyone out and leaving whatever the keys protected unreadable.
        var files = await PublishAsync();

        Assert.Contains("enablePurgeProtection:true", Squeezed(files[VaultBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedWithPurgeProtectionTurnedOffTheVaultIsLeftWithoutIt()
    {
        var turnedOff = new KeyVaultDataProtectionOptions { PurgeProtection = false };
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var vault = builder.AddAzureKeyVault(Vault);
            builder.AddDotnetProject(Api, Model.ApiProject).WithKeyVaultDataProtection(vault, turnedOff);
            builder.AddDotnetProject(Worker, Model.ApiProject).WithKeyVaultDataProtection(vault, turnedOff);
        });

        Assert.Contains("Microsoft.KeyVault/vaults", files[VaultBicep], StringComparison.Ordinal);
        Assert.DoesNotContain("enablePurgeProtection", files[VaultBicep], StringComparison.Ordinal);
    }

    [Fact]
    public void PublishedServicesThatDisagreeAboutTheVaultsPurgeProtectionAreRefused()
    {
        var builder = Model.CreatePublishBuilder();
        var vault = builder.AddAzureKeyVault(Vault);
        builder.AddDotnetProject(Api, Model.ApiProject).WithKeyVaultDataProtection(vault);
        var worker = builder.AddDotnetProject(Worker, Model.ApiProject);

        var refused = Assert.Throws<InvalidOperationException>(
            () => worker.WithKeyVaultDataProtection(vault, new KeyVaultDataProtectionOptions { PurgeProtection = false }));

        Assert.Contains($"'{Worker}' asks for purge protection off on the vault '{Vault}', which '{Api}' asked for on", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedAVaultThatAlreadyExistsIsLeftAsItIs()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var vault = builder.AddAzureKeyVault(Vault).PublishAsExisting("orders-existing-vault", null);
            builder.AddDotnetProject(Api, Model.ApiProject).WithKeyVaultDataProtection(vault);
        });

        Assert.Contains("existing", files[VaultBicep], StringComparison.Ordinal);
        Assert.DoesNotContain("enablePurgeProtection", files[VaultBicep], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunHereNothingChanges()
    {
        var builder = Model.CreateBuilder();
        var vault = builder.AddAzureKeyVault(Vault);

        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithKeyVaultDataProtection(vault);

        var environment = await Model.EnvironmentAsync(api.Resource);
        Assert.DoesNotContain(environment.Keys, key => key.StartsWith("DataProtection__", StringComparison.Ordinal));
        Assert.DoesNotContain(builder.Resources, resource => resource is AzureBicepResource && resource.Name.EndsWith("-dp-key", StringComparison.Ordinal));
        Assert.Empty(api.Resource.Annotations.OfType<RoleAssignmentAnnotation>());
    }

    private static Task<IReadOnlyDictionary<string, string>> PublishAsync() => Model.PublishAsync(builder =>
    {
        builder.AddAzureContainerAppEnvironment(Environment);
        var vault = builder.AddAzureKeyVault(Vault);
        builder.AddDotnetProject(Api, Model.ApiProject).WithKeyVaultDataProtection(vault);
        builder.AddDotnetProject(Worker, Model.ApiProject).WithKeyVaultDataProtection(vault);
    });

    // Bicep with no whitespace, so an assertion reads across lines without depending on the indentation.
    private static string Squeezed(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    private static int Occurrences(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;
}

using Aspire.Hosting;
using Azure.Provisioning.PostgreSql;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

/// <summary>What <c>WithLowestCost</c> makes of a flexible server, read from the Bicep Aspire writes.</summary>
public sealed class PostgresLowestCostTests
{
    private const string Service = "orders";
    private const string Environment = "orders-env";
    private const string ServerBicep = "orders-postgres/orders-postgres.bicep";
    private const int FortnightOfBackups = 14;

    [Fact]
    public async Task PublishedTheServerIsTheSmallestBurstableWithoutHighAvailabilityOrGeoRedundantBackups()
    {
        // Aspire's defaults are the same today, so the server starts as a costlier one to show each setting is made.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject).Server?
                .ConfigureInfrastructure(infrastructure =>
                {
                    foreach (var server in infrastructure.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>())
                    {
                        server.Sku = new PostgreSqlFlexibleServerSku { Name = "Standard_D2ds_v5", Tier = PostgreSqlFlexibleServerSkuTier.GeneralPurpose };
                        server.Storage.StorageSizeInGB = 128;
                        server.Backup.BackupRetentionDays = 35;
                        server.Backup.GeoRedundantBackup = PostgreSqlFlexibleServerGeoRedundantBackupEnum.Enabled;
                        server.HighAvailability.Mode = PostgreSqlFlexibleServerHighAvailabilityMode.ZoneRedundant;
                    }
                })
                .WithLowestCost();
        });

        var server = Squeezed(files[ServerBicep]);
        Assert.Contains("sku:{name:'Standard_B1ms'tier:'Burstable'}", server, StringComparison.Ordinal);
        Assert.Contains("storageSizeGB:32", server, StringComparison.Ordinal);
        Assert.Contains("backupRetentionDays:7", server, StringComparison.Ordinal);
        Assert.Contains("geoRedundantBackup:'Disabled'", server, StringComparison.Ordinal);
        Assert.Contains("highAvailability:{mode:'Disabled'}", server, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheBackupsAreKeptForTheDaysGiven()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject).Server?.WithLowestCost(FortnightOfBackups);
        });

        Assert.Contains("backupRetentionDays:14", Squeezed(files[ServerBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheServersOtherSettingsAreKept()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject).Server?
                .ConfigureInfrastructure(infrastructure =>
                {
                    foreach (var server in infrastructure.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>())
                    {
                        server.Storage.AutoGrow = StorageAutoGrow.Enabled;
                    }
                })
                .WithLowestCost();
        });

        var bicep = Squeezed(files[ServerBicep]);
        Assert.Contains("autoGrow:'Enabled'", bicep, StringComparison.Ordinal);
        Assert.Contains("storageSizeGB:32", bicep, StringComparison.Ordinal);
        Assert.Contains("version:'", bicep, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASettingMadeAfterItWins()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject).Server?
                .WithLowestCost()
                .ConfigureInfrastructure(infrastructure =>
                {
                    foreach (var server in infrastructure.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>())
                    {
                        server.Storage.StorageSizeInGB = 64;
                    }
                });
        });

        Assert.Contains("storageSizeGB:64", Squeezed(files[ServerBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AServerThatAlreadyExistsIsLeftAsItIs()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddAzureServiceDatabase(Service, Model.MigrationsProject).Server?
                .PublishAsExisting("orders-existing-postgres", null)
                .WithLowestCost();
        });

        var server = Squeezed(files[ServerBicep]);
        Assert.Contains("existing", server, StringComparison.Ordinal);
        Assert.DoesNotContain("Standard_B1ms", server, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(36)]
    public void BackupDaysAzureWouldRefuseAreRefused(int backupRetentionInDays)
    {
        var server = Model.CreatePublishBuilder().AddAzurePostgresFlexibleServer("orders-postgres");

        Assert.Throws<ArgumentOutOfRangeException>(() => server.WithLowestCost(backupRetentionInDays));
    }

    private static string Squeezed(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
}

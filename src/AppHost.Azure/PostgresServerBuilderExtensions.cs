using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Azure.Provisioning.PostgreSql;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides extension methods that size an Azure Database for PostgreSQL flexible server.</summary>
public static class PostgresServerBuilderExtensions
{
    /// <summary>The minimum number of days Azure keeps backups, which is also the default.</summary>
    public const int MinBackupRetentionInDays = 7;

    /// <summary>The maximum number of days Azure keeps backups.</summary>
    internal const int MaxBackupRetentionInDays = 35;

    internal const string SkuName = "Standard_B1ms";
    internal const int StorageSizeInGb = 32;

    /// <summary>
    /// Configures the flexible server, when the app host publishes, as the lowest-cost configuration Azure offers: the
    /// Burstable tier's <c>Standard_B1ms</c> (one vCore, 2 GiB of memory), 32 GB of storage, locally redundant backups,
    /// and no high availability.
    /// </summary>
    /// <param name="server">The flexible server.</param>
    /// <param name="backupRetentionInDays">
    /// The number of days, from 7 to 35, that backups are kept, which is how far back a point-in-time restore can go. The
    /// default is 7.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="backupRetentionInDays"/> is not from 7 to 35.</exception>
    /// <remarks>
    /// <para>
    /// Other settings, such as the version or storage auto-grow, are unchanged. A server published with
    /// <c>PublishAsExisting</c> is left unchanged. For the server <c>AddAzureServiceDatabase</c> adds, call
    /// <c>database.Server?.WithLowestCost()</c>.
    /// </para>
    /// <para>
    /// This suits a small database that is seldom busy: a Burstable server earns credits while idle and runs slowly once
    /// they are spent. Without high availability, the server is down while Azure patches or replaces it; without
    /// geo-redundant backups, losing the region loses the data.
    /// </para>
    /// <para>
    /// A <c>ConfigureInfrastructure</c> call after this one can change any of these settings. Azure never shrinks storage,
    /// so a deployed server with more than 32 GB fails to deploy until its storage is set to its current size.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<AzurePostgresFlexibleServerResource> WithLowestCost(
        this IResourceBuilder<AzurePostgresFlexibleServerResource> server, int backupRetentionInDays = MinBackupRetentionInDays)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(backupRetentionInDays, MinBackupRetentionInDays);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(backupRetentionInDays, MaxBackupRetentionInDays);

        return server.ConfigureInfrastructure(infrastructure =>
        {
            foreach (var flexibleServer in infrastructure.GetProvisionableResources().OfType<PostgreSqlFlexibleServer>())
            {
                if (flexibleServer.IsExistingResource)
                {
                    continue;
                }

                flexibleServer.Sku = new PostgreSqlFlexibleServerSku { Name = SkuName, Tier = PostgreSqlFlexibleServerSkuTier.Burstable };
                flexibleServer.Storage.StorageSizeInGB = StorageSizeInGb;
                flexibleServer.Backup.BackupRetentionDays = backupRetentionInDays;
                flexibleServer.Backup.GeoRedundantBackup = PostgreSqlFlexibleServerGeoRedundantBackupEnum.Disabled;
                flexibleServer.HighAvailability.Mode = PostgreSqlFlexibleServerHighAvailabilityMode.Disabled;
            }
        });
    }
}

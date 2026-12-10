using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Azure.Provisioning.PostgreSql;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>The size of an Azure Database for PostgreSQL flexible server.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PostgresServerBuilderExtensions
{
    /// <summary>The fewest days of backups Azure keeps, and the default.</summary>
    public const int MinBackupRetentionInDays = 7;

    /// <summary>The most days of backups Azure keeps.</summary>
    internal const int MaxBackupRetentionInDays = 35;

    internal const string SkuName = "Standard_B1ms";
    internal const int StorageSizeInGb = 32;

    /// <summary>
    /// Published, makes the flexible server the cheapest Azure offers: the Burstable tier's <c>Standard_B1ms</c>, one
    /// vCore and 2 GiB of memory; 32 GB of storage; backups kept for <paramref name="backupRetentionInDays"/> days in the
    /// server's region only; and no high availability. Its other settings, such as its version or storage's auto-grow,
    /// are left as they are. A server that already exists, published with <c>PublishAsExisting</c>, is left alone.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For an app whose database is small and seldom busy: a Burstable server earns credits while idle and spends them
    /// under load, and runs slowly once they are spent. Without high availability the server is down while Azure
    /// patches or replaces it, and without geo-redundant backups a loss of the region loses the data since the last
    /// backup copied elsewhere, if any.
    /// </para>
    /// <para>
    /// Aspire 17 makes a flexible server with these settings and 7 days of backups when told nothing, but does not
    /// promise to keep doing so: this keeps the server's cost from changing with an upgrade of Aspire.
    /// </para>
    /// <para>
    /// A <c>ConfigureInfrastructure</c> called after this sees its settings and may change any of them. Azure grows
    /// storage but never shrinks it, so a deployed server with more than 32 GB fails to deploy until its storage is set
    /// to what it has.
    /// </para>
    /// <para>For the server <c>AddAzureServiceDatabase</c> makes, call <c>database.Server?.WithLowestCost()</c>.</para>
    /// </remarks>
    /// <param name="server">The flexible server.</param>
    /// <param name="backupRetentionInDays">Days of backups, the window a point-in-time restore can go back to, from 7 to 35.</param>
    /// <returns><paramref name="server"/>, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="backupRetentionInDays"/> is not from 7 to 35.</exception>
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

using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.DataProtection.Azure;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Host.Persistence.DependencyInjection;

// Static because extension methods must be.
public static class HostPersistenceHostApplicationBuilderExtensions
{
    // Keys and sessions live in the database, where the migration job stores the keys: a restart or a deploy keeps
    // everyone signed in, every process of the API reads the cookies any of them wrote, and signing out, or ending every
    // session of a person, ends it in every browser that holds a copy. One process at a time removes the lapsed sessions.
    public static IHostApplicationBuilder AddHostPersistence(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.AddPostgresDataProtection<HostContext>(Protection(builder));
        builder.AddPostgresSessions<HostContext>();
        builder.AddPostgresJobLock(connectionStringName);
        return builder;
    }

    // Only the migration host calls this. After migrating, the job stores the data protection keys the API reads, a year
    // ahead and encrypted as the API decrypts them: the API may only read them, so whoever writes as it cannot add a key
    // they know and forge sessions with it.
    public static IHostApplicationBuilder AddHostMigration(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.AddPostgresMigration<HostContext>();
        builder.AddPostgresDataProtectionKeys<HostContext>(Protection(builder));
        return builder;
    }

    // The API and the migration job protect the keys alike, as the DataProtection section says: with a certificate, or a
    // key in Azure Key Vault, each refusing to start outside development until it says how. Only the API protects
    // anything with them, under its own name unless the section names another.
    private static SharedDataProtection Protection(IHostApplicationBuilder builder) =>
        AzureKeyVaultProtection.FromConfiguration(builder);

    private static void AddContext(IHostApplicationBuilder builder, string connectionStringName) =>
        builder.AddPostgresContext<HostContext>(new PostgresContext { ConnectionStringName = connectionStringName });
}

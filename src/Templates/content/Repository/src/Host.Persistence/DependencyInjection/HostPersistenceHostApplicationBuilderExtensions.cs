using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.DataProtection.Azure;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Host.Persistence.DependencyInjection;

// Static because extension methods must be.
public static class HostPersistenceHostApplicationBuilderExtensions
{
    // Keys and sessions are in the database, so a restart or a deployment keeps everyone signed in, every process of the
    // API reads the cookies any of them wrote, and signing out ends the person's sessions in every browser. The job lock lets
    // one process at a time remove expired sessions.
    public static IHostApplicationBuilder AddHostPersistence(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.AddPostgresDataProtection<HostContext>(Protection(builder));
        builder.AddPostgresSessions<HostContext>();
        builder.AddPostgresJobLock(connectionStringName);
        return builder;
    }

    // Only the migration host calls this. After migrating, the job stores the data protection keys a year ahead, encrypted
    // as the API decrypts them. The API can only read them, so an attacker who can write as the API cannot add a known key
    // and forge sessions with it.
    public static IHostApplicationBuilder AddHostMigration(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.AddPostgresMigration<HostContext>();
        builder.AddPostgresDataProtectionKeys<HostContext>(Protection(builder));
        return builder;
    }

    // The API and the migration job must encrypt the keys the same way, which the DataProtection section sets: with a
    // certificate or a key in Azure Key Vault. Outside development, each refuses to start until it is set. Only the API
    // protects values with the keys, under its own application name unless the section sets another.
    private static SharedDataProtection Protection(IHostApplicationBuilder builder) =>
        AzureKeyVaultProtection.FromConfiguration(builder);

    private static void AddContext(IHostApplicationBuilder builder, string connectionStringName) =>
        builder.AddPostgresContext<HostContext>(new PostgresContext { ConnectionStringName = connectionStringName });
}

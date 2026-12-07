using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Host.Persistence.DependencyInjection;

// Static because extension methods must be.
public static class HostPersistenceHostApplicationBuilderExtensions
{
    // Reads ASP.NET's data protection keys, which the migration job stores, from the database, encrypted as
    // DataProtection:Protection says, so a restart or a deploy keeps everyone signed in, and every process of the API reads
    // the cookies any of them wrote. Keeps each
    // session there too, so signing out, or ending every session of a person, ends it in every browser that holds a copy;
    // one process at a time removes the lapsed ones.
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

    // The API and the migration job protect the keys alike, as the DataProtection section says, each refusing to start
    // outside development until it says how; only the API protects anything with them, under its own name unless the
    // section names another.
    private static SharedDataProtection Protection(IHostApplicationBuilder builder) =>
        SharedDataProtection.FromConfiguration(builder, KeyProtection.Ways);

    private static void AddContext(IHostApplicationBuilder builder, string connectionStringName) =>
        builder.AddPostgresContext<HostContext>(new PostgresContext { ConnectionStringName = connectionStringName });
}

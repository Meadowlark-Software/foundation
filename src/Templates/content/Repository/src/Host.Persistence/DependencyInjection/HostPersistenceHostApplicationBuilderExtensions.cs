using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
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
        AddSessions(builder, connectionStringName);
        return builder;
    }

    // Only the build that writes the OpenAPI document calls this, in place of AddHostPersistence. It registers the same
    // services, so the endpoints are described alike, but that build has no database and must reach none: the keys are
    // kept in memory, and the job that removes lapsed sessions is off.
    public static IHostApplicationBuilder AddHostPersistenceForApiDocument(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.Services.AddDataProtection();
        builder.Services.AddSingleton<MemoryXmlRepository>();
        builder.Services.AddOptions<KeyManagementOptions>()
            .Configure<MemoryXmlRepository>((options, repository) => options.XmlRepository = repository);
        builder.Configuration[$"Jobs:{SessionHostApplicationBuilderExtensions.SweeperJobName}:Enabled"] = "false";
        AddSessions(builder, connectionStringName);
        return builder;
    }

    // Only the migration host calls this. After migrating, the job stores the data protection keys the API reads, a year
    // ahead and encrypted as the API decrypts them: the API may only read them, so whoever writes as it cannot add a key
    // they know and forge sessions with it.
    public static IHostApplicationBuilder AddHostMigration(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.Services.AddPostgresMigration<HostContext>();
        builder.AddPostgresDataProtectionKeys<HostContext>(Protection(builder));
        return builder;
    }

    // The API and the migration job protect the keys alike; only the API protects anything with them, under its own name.
    private static SharedDataProtection Protection(IHostApplicationBuilder builder) =>
        new() { Protect = KeyProtection.For(builder) };

    private static void AddContext(IHostApplicationBuilder builder, string connectionStringName) =>
        builder.AddPostgresContext<HostContext>(new PostgresContext
        {
            ConnectionStringName = connectionStringName,
            HistorySchema = HostContext.Schema,
            SnakeCaseNames = true,
        });

    private static void AddSessions(IHostApplicationBuilder builder, string connectionStringName)
    {
        builder.AddPostgresSessions<HostContext>();
        builder.AddPostgresJobLock(connectionStringName);
    }
}

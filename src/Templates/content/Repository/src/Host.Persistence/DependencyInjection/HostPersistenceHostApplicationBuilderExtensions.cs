using Meadowlark.Foundation.Persistence.Postgres;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Starling.Host.Persistence.DependencyInjection;

// Static because extension methods must be.
public static class HostPersistenceHostApplicationBuilderExtensions
{
    // Keeps ASP.NET's data protection keys in the database, encrypted as DataProtection:Protection says, so a restart or a
    // deploy keeps everyone signed in, and every process of the API reads the cookies any of them wrote. Keeps each
    // session there too, so signing out, or ending every session of a person, ends it in every browser that holds a copy;
    // one process at a time removes the lapsed ones.
    public static IHostApplicationBuilder AddHostPersistence(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.AddPostgresDataProtection<HostContext>(KeyProtection.For(builder));
        builder.AddPostgresSessions<HostContext>();
        builder.AddPostgresJobLock(connectionStringName);
        return builder;
    }

    // Only the migration host calls this.
    public static IHostApplicationBuilder AddHostMigration(this IHostApplicationBuilder builder, string connectionStringName)
    {
        AddContext(builder, connectionStringName);
        builder.Services.AddPostgresMigration<HostContext>();
        return builder;
    }

    private static void AddContext(IHostApplicationBuilder builder, string connectionStringName) =>
        builder.AddPostgresContext<HostContext>(new PostgresContext
        {
            ConnectionStringName = connectionStringName,
            HistorySchema = HostContext.Schema,
            SnakeCaseNames = true,
        });
}

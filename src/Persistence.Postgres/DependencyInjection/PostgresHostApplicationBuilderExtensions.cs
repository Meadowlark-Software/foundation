using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Jobs.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register Postgres contexts, the services that use them, and the migration job.</summary>
public static class PostgresHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TContext"/> on Postgres, with its options as a singleton, and registers
    /// <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/>.
    /// </summary>
    /// <typeparam name="TContext">The context to register.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="context">The context's Postgres settings.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PostgresContext.ConnectionStringName"/> is empty, or the connection string is not set. No connection
    /// string is needed under <c>dotnet ef</c> or while <see cref="ApiDocumentBuild"/> is running.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Unless <see cref="PostgresContext.ReadinessCheck"/> is <see langword="false"/>, it adds a readiness check of the
    /// database, named <c>postgres-</c> followed by the connection string's name, once per database. It connects as the
    /// service does and has five seconds to answer. <c>/health/ready</c> runs it and <c>/health/live</c> does not, so a
    /// database outage takes processes out of rotation without restarting them.
    /// </para>
    /// <para>
    /// While <see cref="ApiDocumentBuild"/> is running, the context is registered without a connection string or
    /// readiness check, so it cannot connect.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddPostgresContext<TContext>(this IHostApplicationBuilder builder, PostgresContext context)
        where TContext : DbContext
    {
        builder.Services.AddPostgresContext<TContext>(builder.Configuration, context);
        return builder;
    }

    /// <summary>
    /// Registers <typeparamref name="TContext"/> as <see cref="AddPostgresContext{TContext}(IHostApplicationBuilder, PostgresContext)"/>
    /// does, reading its connection string from <paramref name="configuration"/>.
    /// </summary>
    /// <typeparam name="TContext">The context to register.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration to read the connection string from.</param>
    /// <param name="context">The context's Postgres settings.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PostgresContext.ConnectionStringName"/> is empty, or the connection string is not set. No connection
    /// string is needed under <c>dotnet ef</c> or while <see cref="ApiDocumentBuild"/> is running.
    /// </exception>
    public static IServiceCollection AddPostgresContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        PostgresContext context)
        where TContext : DbContext =>
        services.AddPostgresContext<TContext>(configuration, context, ApiDocumentBuild.IsRunning);

    internal static IServiceCollection AddPostgresContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        PostgresContext context,
        bool writingApiDocument)
        where TContext : DbContext
    {
        var check = new SettingsCheck(typeof(TContext).Name);
        context.Check(check);
        SettingsCheck.ThrowIfAny(check);

        // The build that writes the API's document reads only the model. It must not connect, even when the developer's
        // settings name a database.
        var connectionString = writingApiDocument ? null : configuration.GetConnectionString(context.ConnectionStringName);
        if (string.IsNullOrEmpty(connectionString) && !EF.IsDesignTime && !writingApiDocument)
        {
            throw NoConnectionString(context.ConnectionStringName, typeof(TContext).Name);
        }

        services.AddPostgresServices();
        services.AddDbContext<TContext>(
            options =>
            {
                if (string.IsNullOrEmpty(connectionString))
                {
                    options.UseNpgsql(npgsql => Configure(npgsql, context));
                }
                else
                {
                    options.UseNpgsql(connectionString, npgsql => Configure(npgsql, context));
                }

                if (context.SnakeCaseNames)
                {
                    options.UseSnakeCaseNamingConvention();
                }

                options.ReplaceService<IHistoryRepository, ContextSchemaHistoryRepository>();
            },
            optionsLifetime: ServiceLifetime.Singleton);

        if (context.ReadinessCheck && !string.IsNullOrEmpty(connectionString))
        {
            AddReadinessCheck(services, context.ConnectionStringName, connectionString);
        }

        return services;
    }

    /// <summary>Adds <typeparamref name="TContext"/>, registered with <c>AddPostgresContext</c>, to the migration job.</summary>
    /// <typeparam name="TContext">The context to migrate.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    /// <remarks>Contexts are migrated in the order they are added.</remarks>
    public static IHostApplicationBuilder AddPostgresMigration<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext =>
        builder.AddPostgresMigration<TContext>(new PostgresMigration());

    /// <summary>
    /// Adds <typeparamref name="TContext"/>, registered with <c>AddPostgresContext</c>, to the migration job with the
    /// given settings, such as fewer rights for the application role on some tables.
    /// </summary>
    /// <typeparam name="TContext">The context to migrate.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="migration">The migration settings.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A <see cref="TableRights"/> of <paramref name="migration"/> is not a combination of its named rights.
    /// </exception>
    /// <remarks>Contexts are migrated in the order they are added.</remarks>
    public static IHostApplicationBuilder AddPostgresMigration<TContext>(this IHostApplicationBuilder builder, PostgresMigration migration)
        where TContext : DbContext
    {
        builder.Services.AddPostgresMigration<TContext>(migration);
        return builder;
    }

    /// <summary>
    /// Adds <typeparamref name="TContext"/> to the migration job as
    /// <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/> does.
    /// </summary>
    /// <typeparam name="TContext">The context to migrate.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    public static IServiceCollection AddPostgresMigration<TContext>(this IServiceCollection services)
        where TContext : DbContext =>
        services.AddPostgresMigration<TContext>(new PostgresMigration());

    /// <summary>
    /// Adds <typeparamref name="TContext"/> to the migration job with the given settings, as
    /// <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder, PostgresMigration)"/> does.
    /// </summary>
    /// <typeparam name="TContext">The context to migrate.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="migration">The migration settings.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A <see cref="TableRights"/> of <paramref name="migration"/> is not a combination of its named rights.
    /// </exception>
    public static IServiceCollection AddPostgresMigration<TContext>(this IServiceCollection services, PostgresMigration migration)
        where TContext : DbContext
    {
        if (services.MigratedContexts().Contains(typeof(TContext)))
        {
            throw new InvalidOperationException($"{typeof(TContext).Name} is already added to the migration job.");
        }

        ThrowIfNotRights(migration.ApplicationRoleRights, nameof(PostgresMigration.ApplicationRoleRights), nameof(migration));
        foreach (var (type, rights) in migration.ApplicationRoleRightsByEntity)
        {
            ThrowIfNotRights(rights, $"{nameof(PostgresMigration.ApplicationRoleRightsByEntity)}[{type.Name}]", nameof(migration));
        }

        services.AddSingleton(new ContextMigrationSettings<TContext>(migration));
        services.AddScoped<IContextMigration, ContextMigration<TContext>>();
        return services;
    }

    /// <summary>
    /// Gets the contexts added with <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/>, in the order the
    /// migration job migrates them.
    /// </summary>
    /// <param name="services">The service collection to read.</param>
    /// <returns>The context types, in migration order.</returns>
    /// <remarks>It reads the registrations without building a container, so a test can check that no context was left out.</remarks>
    public static IReadOnlyList<Type> MigratedContexts(this IServiceCollection services) =>
    [
        .. services
            .Where(descriptor => descriptor.ServiceType == typeof(IContextMigration))
            .Select(descriptor => descriptor.ImplementationType)
            .OfType<Type>()
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ContextMigration<>))
            .Select(type => type.GenericTypeArguments[0]),
    ];

    /// <summary>
    /// Gets the contexts the migration job migrates whose model differs from their migrations' snapshot, in migration
    /// order, without connecting to the database.
    /// </summary>
    /// <param name="services">The migration host's services, such as <c>builder.Build().Services</c>.</param>
    /// <returns>The context types with pending model changes.</returns>
    /// <exception cref="InvalidOperationException">
    /// A context's <see cref="PostgresContext.MigrationsAssembly"/> cannot be loaded because the calling project does not
    /// reference it.
    /// </exception>
    /// <remarks>
    /// Assert in a test that the result is empty, so a registration change that needs a migration fails the test instead
    /// of the deploy.
    /// </remarks>
    public static IReadOnlyList<Type> ContextsWithPendingModelChanges(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        return
        [
            .. scope.ServiceProvider.GetServices<IContextMigration>()
                .Where(HasPendingModelChanges)
                .Select(migration => migration.Context),
        ];
    }

    private static bool HasPendingModelChanges(IContextMigration migration)
    {
        try
        {
            return migration.Database.HasPendingModelChanges();
        }
        catch (Exception exception) when (exception is FileNotFoundException or FileLoadException)
        {
            var assembly = RelationalOptionsExtension.Extract(migration.Database.GetService<IDbContextOptions>()).MigrationsAssembly
                ?? migration.Context.Assembly.GetName().Name;
            throw new InvalidOperationException(
                $"{migration.Name}'s migrations are in {assembly}, which could not be loaded. Reference the project that builds " +
                $"{assembly} from the project that calls ContextsWithPendingModelChanges.",
                exception);
        }
    }

    /// <summary>
    /// Makes this host the migration host, which migrates the contexts added with
    /// <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/>, updates the application role from the
    /// <c>Persistence:ApplicationRole</c> section, and stops.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// Only one of <c>Persistence:ApplicationRole:Name</c> and <c>Password</c> is set, the section has another key, or the
    /// password has a character that is not printable ASCII.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The job migrates the contexts in the order they are added, then adds development data, then stores data
    /// protection keys, then updates the application role. If it fails, the process exits with a nonzero code. It fails
    /// if no context is added, or if a context's history table records none of its migrations but tables its model maps
    /// already exist. In that case, set <see cref="PostgresContext.HistorySchema"/> and
    /// <see cref="PostgresContext.HistoryTable"/> to the table that holds the history.
    /// </para>
    /// <para>
    /// The job connects as the database owner. When <c>Persistence:ApplicationRole:Name</c> and <c>Password</c> are
    /// set, it creates that role or resets its password, and grants it use of each migrated schema, the rights of
    /// <see cref="PostgresMigration"/> on its tables, and use of its sequences. The role can only read the migrations
    /// history and <c>data_protection_keys</c> tables. Services connect as that role. Only the password's SCRAM-SHA-256
    /// hash reaches the server, so its statement log cannot hold the password. With neither setting, as in tests, the
    /// job logs a warning and changes no role.
    /// </para>
    /// <para>
    /// After migrating, the job fails without changing the role if the role already has more rights than that: if it is,
    /// or is a member of, the role the job connects as; owns, or is a member of the owner of, a migrated schema or an
    /// object in one; is a member of a predefined role such as <c>pg_read_all_data</c>, <c>pg_write_all_data</c>, or
    /// <c>pg_monitor</c>; or has <c>SUPERUSER</c>, <c>CREATEROLE</c>, <c>CREATEDB</c>, <c>BYPASSRLS</c>, or
    /// <c>REPLICATION</c>. Last, it signs in as the role, with the same host, database, and SSL settings, and fails if it
    /// cannot, such as when the role lacks <c>CONNECT</c> or the server's authentication rules reject it.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddPostgresMigrationJob(this IHostApplicationBuilder builder)
    {
        var role = SettingsReader.Read<ApplicationRoleSettings>(builder.Configuration, ApplicationRoleSettings.SectionName);

        builder.Services.AddSingleton(role);
        builder.Services.TryAddScoped<IApplicationRole, PostgresApplicationRole>();
        builder.Services.AddRunOnceJob<PostgresMigrationJob>();
        return builder;
    }

    /// <summary>
    /// Runs each scheduled job in one process at a time, through a Postgres advisory lock, in place of the lock that grants
    /// every job to every process. It also calls <c>AddJobsServices</c>.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="connectionStringName">The name of the connection string, read from <c>ConnectionStrings:&lt;name&gt;</c>.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The connection string is not set.</exception>
    /// <remarks>
    /// Every process of the service must name the same database. Advisory locks need no privileges, so the application
    /// role can hold them. Each lock is held on its own unpooled connection with keepalives, so it is freed when the
    /// process stops, dies, or is cut off, and another process takes the job over at its next try. While
    /// <see cref="ApiDocumentBuild"/> is running, it only calls <c>AddJobsServices</c> and needs no connection string.
    /// </remarks>
    public static IHostApplicationBuilder AddPostgresJobLock(this IHostApplicationBuilder builder, string connectionStringName) =>
        builder.AddPostgresJobLock(connectionStringName, ApiDocumentBuild.IsRunning);

    internal static IHostApplicationBuilder AddPostgresJobLock(this IHostApplicationBuilder builder, string connectionStringName, bool writingApiDocument)
    {
        if (writingApiDocument)
        {
            builder.Services.AddJobsServices();
            return builder;
        }

        var connectionString = builder.Configuration.GetConnectionString(connectionStringName);
        if (string.IsNullOrEmpty(connectionString))
        {
            throw NoConnectionString(connectionStringName, "the job lock");
        }

        builder.Services.AddJobsServices();
        builder.Services.AddSingleton(new JobLockConnection(connectionString));
        builder.Services.Replace(ServiceDescriptor.Singleton<IJobLock, PostgresJobLock>());
        return builder;
    }

    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as singletons, and
    /// <see cref="TimeProvider.System"/> as the clock, unless they are already registered.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    public static IHostApplicationBuilder AddPostgresServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddPostgresServices();
        return builder;
    }

    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as singletons, the retry with
    /// <see cref="CollisionRetrySettings"/>' defaults, and <see cref="TimeProvider.System"/> as the clock, unless they are
    /// already registered.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    public static IServiceCollection AddPostgresServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new CollisionRetrySettings());
        services.TryAddSingleton<ICollisionRetry, BackoffCollisionRetry>();
        services.TryAddSingleton<ISerializableWork, RetryingSerializableWork>();
        return services;
    }

    private static void ThrowIfNotRights(TableRights rights, string name, string parameter)
    {
        if ((rights & ~TableRights.All) != 0)
        {
            throw new ArgumentOutOfRangeException(
                parameter,
                rights,
                $"PostgresMigration.{name} is {(int)rights}, which is not None or a combination of Select, Insert, Update, and Delete.");
        }
    }

    private static InvalidOperationException NoConnectionString(string name, string user) =>
        new($"No connection string named '{name}' is set for {user}. Set ConnectionStrings:{name}.");

    private static void Configure(NpgsqlDbContextOptionsBuilder npgsql, PostgresContext context)
    {
        if (context.MigrationsAssembly is not null)
        {
            npgsql.MigrationsAssembly(context.MigrationsAssembly);
        }

        if (context.HistorySchema is not null || context.HistoryTable is not null)
        {
            npgsql.MigrationsHistoryTable(context.HistoryTable ?? "__EFMigrationsHistory", context.HistorySchema);
        }
    }

    private static void AddReadinessCheck(IServiceCollection services, string connectionStringName, string connectionString)
    {
        var name = PostgresReadinessCheck.NamePrefix + connectionStringName;
        services.AddHealthChecks();
        services.Configure<HealthCheckServiceOptions>(options =>
        {
            if (options.Registrations.All(registration => registration.Name != name))
            {
                options.Registrations.Add(new HealthCheckRegistration(
                    name,
                    _ => new PostgresReadinessCheck(connectionString),
                    HealthStatus.Unhealthy,
                    tags: [],
                    PostgresReadinessCheck.Timeout));
            }
        });
    }
}

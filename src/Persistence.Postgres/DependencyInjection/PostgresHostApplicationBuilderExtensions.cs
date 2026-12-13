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

/// <summary>Registers Postgres contexts, the services that use them, and the migration job.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PostgresHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TContext"/> on Postgres as <paramref name="context"/> says, with its options as a
    /// singleton, and <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/>. Unless
    /// <see cref="PostgresContext.ReadinessCheck"/> is off, adds a readiness check of its database, named <c>postgres-</c>
    /// and the connection string's name, once for contexts that share one, which the health server's <c>/health/ready</c>
    /// runs. In the build that writes an API's OpenAPI document, which <see cref="ApiDocumentBuild"/> tells, the context
    /// is registered with no connection string, even when one is set, and with no readiness check, so it cannot connect.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PostgresContext.ConnectionStringName"/> is empty, or the connection string is not set. Under <c>dotnet ef</c>, which builds the model without connecting, and in the
    /// build that writes the API's document, none is needed.
    /// </exception>
    public static IHostApplicationBuilder AddPostgresContext<TContext>(this IHostApplicationBuilder builder, PostgresContext context)
        where TContext : DbContext
    {
        builder.Services.AddPostgresContext<TContext>(builder.Configuration, context);
        return builder;
    }

    /// <summary>
    /// Registers <typeparamref name="TContext"/> as <see cref="AddPostgresContext{TContext}(IHostApplicationBuilder, PostgresContext)"/>
    /// does, reading its connection string from <paramref name="configuration"/>, for code that registers on an
    /// <see cref="IServiceCollection"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PostgresContext.ConnectionStringName"/> is empty, or the connection string is not set. Under <c>dotnet ef</c>, which builds the model without connecting, and in the
    /// build that writes the API's document, none is needed.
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

        // The build that writes the API's document reads only the model, and must not connect even where the developer's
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

    /// <summary>
    /// Has the migration job migrate <typeparamref name="TContext"/>, registered with <c>AddPostgresContext</c>.
    /// Contexts are migrated in the order they are added.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    public static IHostApplicationBuilder AddPostgresMigration<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext =>
        builder.AddPostgresMigration<TContext>(new PostgresMigration());

    /// <summary>
    /// Has the migration job migrate <typeparamref name="TContext"/>, registered with <c>AddPostgresContext</c>, as
    /// <paramref name="migration"/> says, such as with fewer rights for the application role on some of its tables.
    /// Contexts are migrated in the order they are added.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A <see cref="TableRights"/> of <paramref name="migration"/> is not a combination of its named rights.</exception>
    public static IHostApplicationBuilder AddPostgresMigration<TContext>(this IHostApplicationBuilder builder, PostgresMigration migration)
        where TContext : DbContext
    {
        builder.Services.AddPostgresMigration<TContext>(migration);
        return builder;
    }

    /// <summary>
    /// Has the migration job migrate <typeparamref name="TContext"/>, as
    /// <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/> does, for code that registers on an
    /// <see cref="IServiceCollection"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    public static IServiceCollection AddPostgresMigration<TContext>(this IServiceCollection services)
        where TContext : DbContext =>
        services.AddPostgresMigration<TContext>(new PostgresMigration());

    /// <summary>
    /// Has the migration job migrate <typeparamref name="TContext"/> as <paramref name="migration"/> says, as
    /// <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder, PostgresMigration)"/> does, for code that
    /// registers on an <see cref="IServiceCollection"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A <see cref="TableRights"/> of <paramref name="migration"/> is not a combination of its named rights.</exception>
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
    /// The contexts added with <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/>, in the order the migration job migrates them,
    /// read from the registrations without building a container, so a test can check that none was left out.
    /// </summary>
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
    /// The contexts the migration job migrates whose model differs from their migrations' snapshot, in the order the job
    /// migrates them, each built as the job builds it. A test of the migration host's registrations asserts there are
    /// none, so a change to how a context is registered, such as a package's new default naming, fails a test rather than
    /// the deploy, whose migration job refuses a model with no migration for it. Nothing connects to the database.
    /// </summary>
    /// <param name="services">The migration host's services, such as <c>builder.Build().Services</c>.</param>
    /// <exception cref="InvalidOperationException">
    /// A context's migrations assembly, <see cref="PostgresContext.MigrationsAssembly"/>, cannot be loaded: the project
    /// calling this does not reference it.
    /// </exception>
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
                $"{migration.Name}'s migrations are in {assembly}, which cannot be loaded here; the project that checks the " +
                $"migration host's contexts references the project {assembly} is built from, as the migration host does.",
                exception);
        }
    }

    /// <summary>
    /// Makes this host the migration host: it migrates the contexts added with <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/>,
    /// keeps the application role from the <c>Persistence:ApplicationRole</c> section in step, and stops.
    /// </summary>
    /// <exception cref="InvalidOperationException">The application role's settings are not valid.</exception>
    public static IHostApplicationBuilder AddPostgresMigrationJob(this IHostApplicationBuilder builder)
    {
        var role = SettingsReader.Read<ApplicationRoleSettings>(builder.Configuration, ApplicationRoleSettings.SectionName);

        builder.Services.AddSingleton(role);
        builder.Services.TryAddScoped<IApplicationRole, PostgresApplicationRole>();
        builder.Services.AddRunOnceJob<PostgresMigrationJob>();
        return builder;
    }

    /// <summary>
    /// Runs each scheduled job in one process at a time, through a Postgres advisory lock taken on the database that
    /// the connection string <c>ConnectionStrings:{connectionStringName}</c> names, in place of the lock that grants every
    /// job to every process. Calls <c>AddJobsServices</c>. In the build that writes an API's OpenAPI document, which
    /// <see cref="ApiDocumentBuild"/> tells and in which no job runs, it only calls <c>AddJobsServices</c> and needs no
    /// connection string.
    /// </summary>
    /// <remarks>Every process of the service must name the same database. Advisory locks need no privileges.</remarks>
    /// <exception cref="InvalidOperationException">The connection string is not set.</exception>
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
    /// <see cref="TimeProvider.System"/> as the clock, unless the container already has registrations for them.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddPostgresServices();
        return builder;
    }

    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as singletons, the retry with
    /// <see cref="CollisionRetrySettings"/>' defaults, and <see cref="TimeProvider.System"/> as the clock, unless the
    /// container already has registrations for them.
    /// </summary>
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
                $"PostgresMigration.{name} is {(int)rights}; expected a combination of Select, Insert, Update and Delete, or None.");
        }
    }

    private static InvalidOperationException NoConnectionString(string name, string user) =>
        new($"No connection string named {name} is set for {user}; expected ConnectionStrings:{name}.");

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

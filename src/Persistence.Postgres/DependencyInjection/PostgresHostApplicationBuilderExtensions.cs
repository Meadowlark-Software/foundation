using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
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
    /// runs.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The connection string is not set. Under <c>dotnet ef</c>, which builds the model without connecting, none is needed.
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
    /// The connection string is not set. Under <c>dotnet ef</c>, which builds the model without connecting, none is needed.
    /// </exception>
    public static IServiceCollection AddPostgresContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        PostgresContext context)
        where TContext : DbContext
    {
        var connectionString = configuration.GetConnectionString(context.ConnectionStringName);
        if (string.IsNullOrEmpty(connectionString) && !EF.IsDesignTime)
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
        where TContext : DbContext
    {
        builder.Services.AddPostgresMigration<TContext>();
        return builder;
    }

    /// <summary>
    /// Has the migration job migrate <typeparamref name="TContext"/>, as
    /// <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/> does, for code that registers on an
    /// <see cref="IServiceCollection"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context is already added.</exception>
    public static IServiceCollection AddPostgresMigration<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        if (services.MigratedContexts().Contains(typeof(TContext)))
        {
            throw new InvalidOperationException($"{typeof(TContext).Name} is already added to the migration job.");
        }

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
    /// Makes this host the migration host: it migrates the contexts added with <see cref="AddPostgresMigration{TContext}(IHostApplicationBuilder)"/>,
    /// keeps the application role from the <c>Persistence:ApplicationRole</c> section in step, and stops.
    /// </summary>
    /// <exception cref="InvalidOperationException">The application role's settings are not valid.</exception>
    public static IHostApplicationBuilder AddPostgresMigrationJob(this IHostApplicationBuilder builder)
    {
        var role = builder.Configuration.GetSection(ApplicationRoleSettings.SectionName).Get<ApplicationRoleSettings>() ?? new();
        role.ThrowIfInvalid();

        builder.Services.AddSingleton(role);
        builder.Services.TryAddScoped<IApplicationRole, PostgresApplicationRole>();
        builder.Services.AddRunOnceJob<PostgresMigrationJob>();
        return builder;
    }

    /// <summary>
    /// Runs each scheduled job in one process at a time, through a Postgres advisory lock taken on the database that
    /// the connection string <c>ConnectionStrings:{connectionStringName}</c> names, in place of the lock that grants every
    /// job to every process. Calls <c>AddHostingServices</c>.
    /// </summary>
    /// <remarks>Every process of the service must name the same database. Advisory locks need no privileges.</remarks>
    /// <exception cref="InvalidOperationException">The connection string is not set.</exception>
    public static IHostApplicationBuilder AddPostgresJobLock(this IHostApplicationBuilder builder, string connectionStringName)
    {
        var connectionString = builder.Configuration.GetConnectionString(connectionStringName);
        if (string.IsNullOrEmpty(connectionString))
        {
            throw NoConnectionString(connectionStringName, "the job lock");
        }

        builder.Services.AddHostingServices();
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
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as singletons, and
    /// <see cref="TimeProvider.System"/> as the clock, unless the container already has registrations for them.
    /// </summary>
    public static IServiceCollection AddPostgresServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ICollisionRetry, BackoffCollisionRetry>();
        services.TryAddSingleton<ISerializableWork, RetryingSerializableWork>();
        return services;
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

    /// <summary>
    /// Reads ASP.NET's data protection keys, which protect session cookies and anything else a service protects, from the
    /// keys table of <typeparamref name="TContext"/>, registered with <c>AddPostgresContext</c>, under the host's
    /// application name, unencrypted. See
    /// <see cref="AddPostgresDataProtection{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresDataProtection<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext =>
        builder.AddPostgresDataProtection<TContext>(new SharedDataProtection());

    /// <summary>
    /// Reads ASP.NET's data protection keys from the keys table of <typeparamref name="TContext"/>, registered with
    /// <c>AddPostgresContext</c>, under <see cref="SharedDataProtection.ApplicationName"/>, decrypting them as
    /// <see cref="SharedDataProtection.Protect"/> says, so every process given the same reads what any of them protected.
    /// The service makes no keys: the migration job stores them, with
    /// <see cref="AddPostgresDataProtectionKeys{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>, and the
    /// application role may only read them, so whoever writes as the service cannot add a key they know and forge
    /// sessions with it. The context's model must call <see cref="DataProtectionModelBuilderExtensions.HasDataProtectionKeys"/>;
    /// the host fails to start, with an <see cref="OptionsValidationException"/> naming it, when it does not.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresDataProtection<TContext>(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection)
        where TContext : DbContext
    {
        AddKeysTable<TContext>(builder);
        return builder.AddSharedDataProtection(protection, KeysTable<TContext>);
    }

    /// <summary>
    /// Has the migration job store unencrypted data protection keys. See
    /// <see cref="AddPostgresDataProtectionKeys{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresDataProtectionKeys<TContext>(this IHostApplicationBuilder builder)
        where TContext : DbContext =>
        builder.AddPostgresDataProtectionKeys<TContext>(new SharedDataProtection());

    /// <summary>
    /// Has the migration job store the data protection keys the services read with
    /// <see cref="AddPostgresDataProtection{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>, in the keys table of
    /// <typeparamref name="TContext"/>, after migrating it: enough for a year ahead, each key taking over two days before
    /// the one before it expires, encrypted as <see cref="SharedDataProtection.Protect"/> says, so the keys go on rotating
    /// between deploys. A service whose keys have all expired cannot protect anything new, so the job must run at least
    /// once a year. Call <c>AddPostgresMigrationJob</c> too, and give it the services' <paramref name="protection"/>.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresDataProtectionKeys<TContext>(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection)
        where TContext : DbContext
    {
        AddKeysTable<TContext>(builder);
        return builder.AddDataProtectionKeyStock(protection, KeysTable<TContext>);
    }

    /// <summary>
    /// Stores the keys as <see cref="AddPostgresDataProtectionKeys{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>
    /// does, after first copying into the table every key and revocation of <paramref name="importFrom"/>, the store the
    /// keys were kept in before, such as ASP.NET's Redis store, that it does not hold yet, as they are, so what the old
    /// keys protected stays readable. Drop the copy once every process reads the table.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresDataProtectionKeys<TContext>(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection,
        Func<IServiceProvider, IXmlRepository> importFrom)
        where TContext : DbContext
    {
        AddKeysTable<TContext>(builder);
        return builder.AddDataProtectionKeyStock(protection, KeysTable<TContext>, importFrom);
    }

    private static ContextXmlRepository<TContext> KeysTable<TContext>(IServiceProvider services)
        where TContext : DbContext =>
        services.GetRequiredService<ContextXmlRepository<TContext>>();

    private static void AddKeysTable<TContext>(IHostApplicationBuilder builder)
        where TContext : DbContext
    {
        builder.Services.TryAddSingleton<ContextXmlRepository<TContext>>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<KeyManagementOptions>, ContextKeysValidation<TContext>>());
        builder.Services.AddOptions<KeyManagementOptions>().ValidateOnStart();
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

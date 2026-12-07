using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

/// <summary>Keeps ASP.NET's data protection keys in a Postgres context's keys table.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PostgresDataProtectionHostApplicationBuilderExtensions
{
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
    /// the host fails to start, with an <see cref="OptionsValidationException"/> naming it, when it does not. In the build
    /// that writes an API's OpenAPI document, which <see cref="ApiDocumentBuild"/> tells, the keys are made and kept in
    /// memory instead, for that process only, and <see cref="SharedDataProtection.Protect"/> is not called, so the build
    /// reaches neither the table nor whatever encrypts the keys.
    /// </summary>
    public static IHostApplicationBuilder AddPostgresDataProtection<TContext>(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection)
        where TContext : DbContext =>
        builder.AddPostgresDataProtection<TContext>(protection, ApiDocumentBuild.IsRunning);

    internal static IHostApplicationBuilder AddPostgresDataProtection<TContext>(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection,
        bool writingApiDocument)
        where TContext : DbContext
    {
        if (writingApiDocument)
        {
            builder.Services.AddDataProtection().SetApplicationName(protection.ApplicationName ?? builder.Environment.ApplicationName);
            builder.Services.TryAddSingleton<MemoryXmlRepository>();
            builder.Services.AddOptions<KeyManagementOptions>()
                .Configure<MemoryXmlRepository>((options, repository) => options.XmlRepository = repository);
            return builder;
        }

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
}

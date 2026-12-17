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

// Static because extension methods must be.

/// <summary>Provides extension methods that store ASP.NET's data protection keys in a Postgres context's keys table.</summary>
public static class PostgresDataProtectionHostApplicationBuilderExtensions
{
    /// <summary>
    /// Configures ASP.NET data protection to read its keys from <typeparamref name="TContext"/>'s keys table, under
    /// <see cref="SharedDataProtection.ApplicationName"/>, decrypted as <see cref="SharedDataProtection.Protect"/> says.
    /// </summary>
    /// <typeparam name="TContext">The context, registered with <c>AddPostgresContext</c>, that holds the keys.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="protection">The data protection settings every process shares.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <remarks>
    /// <para>
    /// The service creates no keys: the migration job stores them with
    /// <see cref="AddPostgresDataProtectionKeys{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>, and the
    /// application role can only read them, so someone who can write as the service cannot add a known key and forge
    /// sessions. The context's model must call <see cref="DataProtectionModelBuilderExtensions.HasDataProtectionKeys"/>,
    /// or the host fails to start with an <see cref="OptionsValidationException"/>.
    /// </para>
    /// <para>
    /// While <see cref="ApiDocumentBuild"/> is running, keys are created and kept in memory instead, and
    /// <see cref="SharedDataProtection.Protect"/> is not called, so the build reaches neither the table nor the key
    /// encryption.
    /// </para>
    /// </remarks>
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
    /// Configures the migration job to store, in <typeparamref name="TContext"/>'s keys table, the data protection keys
    /// the services read with <see cref="AddPostgresDataProtection{TContext}(IHostApplicationBuilder, SharedDataProtection)"/>.
    /// </summary>
    /// <typeparam name="TContext">The context that holds the keys.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="protection">The services' data protection settings.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <remarks>
    /// After migrating, the job stores keys for a year ahead, each taking over two days before the previous one expires,
    /// encrypted as <see cref="SharedDataProtection.Protect"/> says. A service whose keys have all expired cannot protect
    /// anything new, so the job must run at least once a year. Call <c>AddPostgresMigrationJob</c> too.
    /// </remarks>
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
    /// does, after copying in every key and revocation from a previous store that the table does not hold yet.
    /// </summary>
    /// <typeparam name="TContext">The context that holds the keys.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="protection">The services' data protection settings.</param>
    /// <param name="importFrom">A factory for the store the keys were kept in before, such as ASP.NET's Redis store.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <remarks>
    /// Keys are copied unchanged, so data the old keys protected stays readable. Remove the import once every process
    /// reads the table.
    /// </remarks>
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

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection.DependencyInjection;

// Static because extension methods must be.

/// <summary>
/// Provides extension methods that register data protection whose keys one process stores and every other process
/// only reads, from a store another package supplies, such as a Postgres table.
/// </summary>
public static class DataProtectionHostApplicationBuilderExtensions
{
    // ASP.NET's own, internal, so named.
    private const string DataProtectionStartup = "Microsoft.AspNetCore.DataProtection.Internal.DataProtectionHostedService";

    /// <summary>
    /// Registers data protection that reads its keys from a shared store and creates none.
    /// </summary>
    /// <param name="builder">The host builder to register with.</param>
    /// <param name="protection">The application name and key encryption shared with the other processes.</param>
    /// <param name="keys">A factory for the store to read the keys from.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <remarks>
    /// The process registered with
    /// <see cref="AddDataProtectionKeyStock(IHostApplicationBuilder, SharedDataProtection, Func{IServiceProvider, IXmlRepository})"/>
    /// stores the keys. Give this process read-only access to the store, so it cannot add a key it knows and forge
    /// values with it; encrypting the keys does not prevent that, because ASP.NET accepts an unencrypted key even when
    /// it encrypts its own. A process with no unexpired key cannot protect anything until the stock is filled, though
    /// it can still read what older keys protected.
    /// </remarks>
    public static IHostApplicationBuilder AddSharedDataProtection(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection,
        Func<IServiceProvider, IXmlRepository> keys)
    {
        AddKeys(builder, protection, keys);
        return builder;
    }

    /// <summary>
    /// Registers <see cref="IDataProtectionKeyStock"/>, which stores the keys that processes registered with
    /// <see cref="AddSharedDataProtection"/> read.
    /// </summary>
    /// <param name="builder">The host builder to register with.</param>
    /// <param name="protection">The application name and key encryption shared with the other processes.</param>
    /// <param name="keys">A factory for the store to write the keys to.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <remarks>
    /// The stock stores a year of keys ahead, each activated two days before the previous one expires. Something, such as
    /// the Postgres migration job, must call <see cref="IDataProtectionKeyStock.Fill"/> at least once a year. This process
    /// does not read the keys on start, because the store may not be ready yet.
    /// </remarks>
    public static IHostApplicationBuilder AddDataProtectionKeyStock(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection,
        Func<IServiceProvider, IXmlRepository> keys)
    {
        AddKeys(builder, protection, keys);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<IDataProtectionKeyStock, YearAheadKeyStock>();

        // ASP.NET reads the keys as the host starts, which may be before the store is ready, such as before a migration
        // makes its table, and logs the failure; this process protects nothing, so it has no use for them read early.
        foreach (var startup in builder.Services
            .Where(descriptor => descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType?.FullName == DataProtectionStartup)
            .ToList())
        {
            builder.Services.Remove(startup);
        }

        return builder;
    }

    /// <summary>
    /// Registers <see cref="IDataProtectionKeyStock"/> as
    /// <see cref="AddDataProtectionKeyStock(IHostApplicationBuilder, SharedDataProtection, Func{IServiceProvider, IXmlRepository})"/>
    /// does, and first copies the keys and revocations from a previous store.
    /// </summary>
    /// <param name="builder">The host builder to register with.</param>
    /// <param name="protection">The application name and key encryption shared with the other processes.</param>
    /// <param name="keys">A factory for the store to write the keys to.</param>
    /// <param name="importFrom">A factory for the store the keys were kept in before.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <remarks>
    /// Elements are copied unchanged, encrypted or not, and only if <paramref name="keys"/> does not hold them yet, so
    /// values the old keys protected, such as stored tokens, stay readable. Remove the import once every process reads the
    /// new store.
    /// </remarks>
    public static IHostApplicationBuilder AddDataProtectionKeyStock(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection,
        Func<IServiceProvider, IXmlRepository> keys,
        Func<IServiceProvider, IXmlRepository> importFrom)
    {
        builder.AddDataProtectionKeyStock(protection, keys);
        builder.Services.AddSingleton(services => new KeyImport(importFrom(services)));
        return builder;
    }

    private static void AddKeys(IHostApplicationBuilder builder, SharedDataProtection protection, Func<IServiceProvider, IXmlRepository> keys)
    {
        var dataProtection = builder.Services.AddDataProtection()
            .SetApplicationName(protection.ApplicationName ?? builder.Environment.ApplicationName);
        builder.Services.AddOptions<KeyManagementOptions>().Configure<IServiceProvider>((options, services) =>
        {
            options.XmlRepository = keys(services);
            options.AutoGenerateKeys = false;
        });
        protection.Protect?.Invoke(dataProtection);
    }
}

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection.DependencyInjection;

/// <summary>
/// Data protection whose keys one process stores and every other process only reads, from a store another package
/// supplies, such as a Postgres table.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class DataProtectionHostApplicationBuilderExtensions
{
    // ASP.NET's own, internal, so named.
    private const string DataProtectionStartup = "Microsoft.AspNetCore.DataProtection.Internal.DataProtectionHostedService";

    /// <summary>
    /// Reads the data protection keys from <paramref name="keys"/>, under <see cref="SharedDataProtection.ApplicationName"/>,
    /// decrypting them as <see cref="SharedDataProtection.Protect"/> says, and makes none: the process given
    /// <see cref="AddDataProtectionKeyStock(IHostApplicationBuilder, SharedDataProtection, Func{IServiceProvider, IXmlRepository})"/>
    /// stores them. A process that cannot add a key cannot add one it knows and forge with it; the store must let it only
    /// read. A process with no key that has not expired cannot protect anything until the stock is filled.
    /// </summary>
    public static IHostApplicationBuilder AddSharedDataProtection(
        this IHostApplicationBuilder builder,
        SharedDataProtection protection,
        Func<IServiceProvider, IXmlRepository> keys)
    {
        AddKeys(builder, protection, keys);
        return builder;
    }

    /// <summary>
    /// Makes this process the one that stores the keys the others read with
    /// <see cref="AddSharedDataProtection"/>: <see cref="IDataProtectionKeyStock"/> stores, in <paramref name="keys"/>,
    /// enough for a year ahead, each taking over two days before the one before it expires, encrypted as
    /// <see cref="SharedDataProtection.Protect"/> says. Something must run it, such as the Postgres migration job, at least
    /// once a year.
    /// </summary>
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
    /// Stores the keys as <see cref="AddDataProtectionKeyStock(IHostApplicationBuilder, SharedDataProtection, Func{IServiceProvider, IXmlRepository})"/>
    /// does, after first copying into <paramref name="keys"/> every key and revocation of <paramref name="importFrom"/>,
    /// the store they were kept in before, that it does not hold yet. They are copied as they are, encrypted or not, so
    /// what the old keys protected, such as stored tokens, stays readable. Drop the copy once every process reads the new
    /// store.
    /// </summary>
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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Platform.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the platform services.</summary>
public static class PlatformServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="PhysicalFileSystem"/>, <see cref="ProcessEnvironment"/>, and <see cref="ProcessConsole"/> as
    /// singletons for <see cref="IFileSystem"/>, <see cref="IEnvironment"/>, and <see cref="IConsole"/>, unless they are
    /// already registered.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>
    /// <see cref="IFileSystem.Files"/> and <see cref="IFileSystem.Directories"/> are not registered; inject
    /// <see cref="IFileSystem"/>.
    /// </remarks>
    public static IServiceCollection AddPlatformServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IFileSystem, PhysicalFileSystem>();
        services.TryAddSingleton<IEnvironment, ProcessEnvironment>();
        services.TryAddSingleton<IConsole, ProcessConsole>();
        return services;
    }
}

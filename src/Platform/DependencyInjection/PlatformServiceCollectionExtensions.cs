using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Platform.DependencyInjection;

/// <summary>Registers the platform seams.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PlatformServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="PhysicalFileSystem"/> as <see cref="IFileSystem"/>, <see cref="ProcessEnvironment"/> as
    /// <see cref="IEnvironment"/> and <see cref="ProcessConsole"/> as <see cref="IConsole"/>, as singletons, unless the
    /// container already has registrations for them.
    /// </summary>
    public static IServiceCollection AddPlatformServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IFileSystem, PhysicalFileSystem>();
        services.TryAddSingleton<IEnvironment, ProcessEnvironment>();
        services.TryAddSingleton<IConsole, ProcessConsole>();
        return services;
    }
}

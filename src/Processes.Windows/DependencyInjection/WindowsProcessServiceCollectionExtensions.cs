using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Processes.Windows.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the Windows process services.</summary>
public static class WindowsProcessServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IProcessManager"/> for Windows processes.</summary>
    /// <param name="services">The service collection to add the services to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>Requires Platform's <c>IEnvironment</c>.</remarks>
    public static IServiceCollection AddWindowsProcessServices(this IServiceCollection services)
    {
        services.AddSingleton<IProcessManager, WindowsProcessManager>();

        return services;
    }
}

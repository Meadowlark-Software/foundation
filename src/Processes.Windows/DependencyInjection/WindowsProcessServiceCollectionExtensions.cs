using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Processes.Windows.DependencyInjection;

/// <summary>Registers the reader of Windows processes.</summary>
public static class WindowsProcessServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IProcessManager"/>. Needs Platform's <c>IEnvironment</c>.</summary>
    /// <param name="services">The services to add to.</param>
    public static IServiceCollection AddWindowsProcessServices(this IServiceCollection services)
    {
        services.AddSingleton<IProcessManager, WindowsProcessManager>();

        return services;
    }
}

using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Processes.Windows.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the Windows process services.</summary>
public static class WindowsProcessServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IProcessManager"/> for Windows processes.</summary>
    /// <param name="services">The service collection to add the services to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Requires Platform's <c>IEnvironment</c>. The manager opens a 64-bit process with read access only, and enables
    /// <c>SeDebugPrivilege</c> only when Windows denies that access. It refuses a 32-bit target, and a name that several
    /// processes share unless only one of them has a main window.
    /// </para>
    /// <para>
    /// Nothing these services do writes into a process; only a patched input session from
    /// <c>AddWindowsInputServices</c> does.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddWindowsProcessServices(this IServiceCollection services)
    {
        services.AddSingleton<IProcessManager, WindowsProcessManager>();

        return services;
    }
}

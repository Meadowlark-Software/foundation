using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.AppHost.Azure.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the services the app host's deploy steps resolve.</summary>
internal static class AppHostAzureServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IContainerAppJobRunner"/> and <see cref="IContainerAppRevisions"/>, which the deploy steps
    /// resolve. Aspire's Azure hosting registers the credential.
    /// </summary>
    public static IServiceCollection AddAppHostAzureServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient<IResourceManagerClient, HttpResourceManagerClient>();
        services.TryAddTransient<IContainerAppJobRunner, ArmContainerAppJobRunner>();
        services.TryAddTransient<IContainerAppRevisions, ArmContainerAppRevisions>();
        return services;
    }
}

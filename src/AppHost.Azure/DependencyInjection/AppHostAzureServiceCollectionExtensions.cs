using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.AppHost.Azure.DependencyInjection;

/// <summary>What the app host's deploy steps resolve.</summary>
/// <remarks>Static because extension methods must be.</remarks>
internal static class AppHostAzureServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IContainerAppJobRunner"/>, which the migration job's deploy step resolves; Aspire's Azure
    /// hosting registers the credential it deploys with.
    /// </summary>
    public static IServiceCollection AddAppHostAzureServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient<IContainerAppJobRunner, ArmContainerAppJobRunner>();
        return services;
    }
}

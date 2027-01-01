using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.AppHost.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the services the app host's pipeline steps resolve.</summary>
internal static class AppHostServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISitePacker"/>, which the pack step resolves. Aspire registers the container runtime.</summary>
    public static IServiceCollection AddAppHostServices(this IServiceCollection services)
    {
        services.TryAddTransient<IImageSaver, CommandLineImageSaver>();
        services.TryAddTransient<ISitePacker, TarGzSitePacker>();
        return services;
    }
}

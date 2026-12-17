using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the Postgres services with custom collision retry settings.</summary>
public static class CollisionRetryHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as
    /// <see cref="PostgresHostApplicationBuilderExtensions.AddPostgresServices(IServiceCollection)"/> does, with the given
    /// collision retry settings.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="retry">The collision retry settings.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">A value of <paramref name="retry"/> is out of range.</exception>
    /// <remarks>The settings apply whether it is called before or after the features that register the services.</remarks>
    public static IHostApplicationBuilder AddPostgresServices(this IHostApplicationBuilder builder, CollisionRetrySettings retry)
    {
        builder.Services.AddPostgresServices(retry);
        return builder;
    }

    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as
    /// <see cref="PostgresHostApplicationBuilderExtensions.AddPostgresServices(IServiceCollection)"/> does, with the given
    /// collision retry settings.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="retry">The collision retry settings.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">A value of <paramref name="retry"/> is out of range.</exception>
    /// <remarks>The settings apply whether it is called before or after the features that register the services.</remarks>
    public static IServiceCollection AddPostgresServices(this IServiceCollection services, CollisionRetrySettings retry)
    {
        var check = new SettingsCheck("CollisionRetry");
        retry.Check(check);
        SettingsCheck.ThrowIfAny(check);
        services.Replace(ServiceDescriptor.Singleton(retry));
        return services.AddPostgresServices();
    }
}

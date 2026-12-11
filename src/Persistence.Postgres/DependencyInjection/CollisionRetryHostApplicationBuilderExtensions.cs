using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

/// <summary>Registers the Postgres services with a collision retry of the app's own.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class CollisionRetryHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as
    /// <see cref="PostgresHostApplicationBuilderExtensions.AddPostgresServices(IServiceCollection)"/> does, with the collision retry as <paramref name="retry"/>
    /// says, whether it is called before or after the features that register them.
    /// </summary>
    /// <exception cref="InvalidOperationException">A value of <paramref name="retry"/> is out of range.</exception>
    public static IHostApplicationBuilder AddPostgresServices(this IHostApplicationBuilder builder, CollisionRetrySettings retry)
    {
        builder.Services.AddPostgresServices(retry);
        return builder;
    }

    /// <summary>
    /// Registers <see cref="ISerializableWork"/> and <see cref="ICollisionRetry"/> as
    /// <see cref="PostgresHostApplicationBuilderExtensions.AddPostgresServices(IServiceCollection)"/> does, with the collision retry as <paramref name="retry"/>
    /// says, whether it is called before or after the features that register them.
    /// </summary>
    /// <exception cref="InvalidOperationException">A value of <paramref name="retry"/> is out of range.</exception>
    public static IServiceCollection AddPostgresServices(this IServiceCollection services, CollisionRetrySettings retry)
    {
        var check = new SettingsCheck("CollisionRetry");
        retry.Check(check);
        SettingsCheck.ThrowIfAny(check);
        services.Replace(ServiceDescriptor.Singleton(retry));
        return services.AddPostgresServices();
    }
}

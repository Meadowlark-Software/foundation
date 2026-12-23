using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Platform.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that let one registered instance serve several service types.</summary>
/// <remarks>
/// Registering the implementation again for a second service type would create a second instance. The registration check
/// in <c>Meadowlark.Foundation.Architecture</c> accepts a forward as a registration by type.
/// </remarks>
public static class ServiceForwardingExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TService"/> to resolve the instance registered for
    /// <typeparamref name="TImplementation"/>, with the same lifetime.
    /// </summary>
    /// <typeparam name="TService">The service type to register.</typeparam>
    /// <typeparam name="TImplementation">The implementation type, already registered by its own type.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TImplementation"/> is not registered by its own type, or is registered more than once.
    /// </exception>
    public static IServiceCollection Forward<TService, TImplementation>(this IServiceCollection services)
        where TService : class
        where TImplementation : class, TService
    {
        var targets = services
            .Where(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(TImplementation))
            .ToList();
        if (targets.Count != 1)
        {
            throw new InvalidOperationException(
                $"'{typeof(TImplementation).FullName}' must be registered exactly once by its own type before '{typeof(TService).FullName}' is forwarded to it; found {targets.Count} registrations.");
        }

        services.Add(new ServiceDescriptor(typeof(TService), Resolve<TImplementation>, targets[0].Lifetime));
        return services;
    }

    /// <summary>Determines whether a service descriptor was added by <see cref="Forward{TService, TImplementation}"/>.</summary>
    /// <param name="descriptor">The descriptor to check.</param>
    /// <returns><see langword="true"/> if <paramref name="descriptor"/> is a forward; otherwise, <see langword="false"/>.</returns>
    public static bool IsForward(this ServiceDescriptor descriptor) =>
        !descriptor.IsKeyedService && descriptor.ImplementationFactory?.Method.DeclaringType == typeof(ServiceForwardingExtensions);

    private static TImplementation Resolve<TImplementation>(IServiceProvider provider)
        where TImplementation : notnull =>
        provider.GetRequiredService<TImplementation>();
}

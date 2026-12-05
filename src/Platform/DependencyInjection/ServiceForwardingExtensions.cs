using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Platform.DependencyInjection;

/// <summary>Registers a service that hands out an instance already registered under its own type.</summary>
/// <remarks>
/// Static because extension methods must be. Registering the implementation type again for a second interface would
/// make a second instance; forwarding resolves the first, so one instance serves both. The registration check in
/// <c>Meadowlark.Foundation.Architecture</c> accepts a forward as a registration by type, since its factory only
/// resolves another registration.
/// </remarks>
public static class ServiceForwardingExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TService"/> as the instance registered for <typeparamref name="TImplementation"/>,
    /// with the same lifetime.
    /// </summary>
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
                $"Forwarding {typeof(TService).FullName} needs {typeof(TImplementation).FullName} registered once by its own type first; found {targets.Count} registrations.");
        }

        services.Add(new ServiceDescriptor(typeof(TService), Resolve<TImplementation>, targets[0].Lifetime));
        return services;
    }

    /// <summary>Whether <paramref name="descriptor"/> was registered by <see cref="Forward{TService, TImplementation}"/>.</summary>
    public static bool IsForward(this ServiceDescriptor descriptor) =>
        !descriptor.IsKeyedService && descriptor.ImplementationFactory?.Method.DeclaringType == typeof(ServiceForwardingExtensions);

    private static TImplementation Resolve<TImplementation>(IServiceProvider provider)
        where TImplementation : notnull =>
        provider.GetRequiredService<TImplementation>();
}

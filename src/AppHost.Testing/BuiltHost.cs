using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>Represents a host an entry point built, before it ran.</summary>
/// <param name="Host">The host.</param>
/// <param name="Services">The registrations its container was built from.</param>
internal sealed record BuiltHost(IHost Host, IServiceCollection Services)
{
    /// <summary>
    /// Gets a message for each registered service the container could not make: one whose dependency is not registered, or
    /// a singleton that depends on a scoped service.
    /// </summary>
    /// <remarks>
    /// A second container is built from the registrations and makes no service, so the host's own keeps the options the
    /// host gave it.
    /// </remarks>
    public IReadOnlyList<string> UnmakeableServices()
    {
        try
        {
            using var provider = Services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            return [];
        }
        catch (AggregateException exception)
        {
            // The inner message names the service and what it lacks; the outer one repeats it after the registration.
            return [.. exception.InnerExceptions.Select(problem => problem.InnerException?.Message ?? problem.Message).Distinct(StringComparer.Ordinal)];
        }
    }
}

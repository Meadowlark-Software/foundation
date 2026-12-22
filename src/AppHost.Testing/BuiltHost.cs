using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing;

/// <summary>Represents a host that an entry point built and has not run.</summary>
/// <param name="Host">The host.</param>
/// <param name="Services">The registrations its container was built from.</param>
internal sealed record BuiltHost(IHost Host, IServiceCollection Services)
{
    /// <summary>
    /// Gets a message for each registered service the container cannot create, because a dependency is not registered
    /// or a singleton depends on a scoped service.
    /// </summary>
    /// <remarks>
    /// Checks a second container built from the same registrations, without creating any service, so the host's own
    /// container is unchanged.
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

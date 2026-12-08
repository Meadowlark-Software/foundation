using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Meadowlark.Foundation.ServiceDefaults.DependencyInjection;

/// <summary>Chooses which health checks the readiness probe runs.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class HealthChecksBuilderExtensions
{
    /// <summary>
    /// Tags the checks with these names <see cref="HealthEndpoints.NotForReadinessTag"/>, so
    /// <see cref="HealthEndpoints.ReadyPath"/> leaves them out, whichever package registered them and whenever. The
    /// process fails to start, listing the names there are, when a name matches no check.
    /// </summary>
    /// <remarks>
    /// It tags after every other registration has run, so it reaches a check that a client integration, such as
    /// Aspire.Npgsql, adds after this is called. A name that matches nothing fails rather than being ignored, because a
    /// check renamed by an upgrade would otherwise return to readiness unnoticed.
    /// </remarks>
    public static IHealthChecksBuilder ExcludeFromReadiness(this IHealthChecksBuilder checks, params string[] names)
    {
        checks.Services.PostConfigure<HealthCheckServiceOptions>(options =>
        {
            foreach (var name in names)
            {
                var registration = options.Registrations.FirstOrDefault(check => string.Equals(check.Name, name, StringComparison.Ordinal))
                    ?? throw new InvalidOperationException(
                        $"ExcludeFromReadiness names the health check '{name}', but no check has that name; the checks are {string.Join(", ", options.Registrations.Select(check => $"'{check.Name}'"))}.");
                registration.Tags.Add(HealthEndpoints.NotForReadinessTag);
            }
        });
        return checks;
    }
}
